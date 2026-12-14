using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using MySqlConnector;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Snapshot.Reading;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Testing;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.Describer;

// The whole "describe" command in process, as Cli.Run runs it, with the family's describer for the engine against the
// container: one project in the run's folder whose settings file names the database "app" for its .sql files, and a
// connection for "app" on the command line to the container's database "fixtures", the one the describer's fixtures
// were recorded on.  The tool's own tests run the same command with a describer of their own.
[Collection(UsesFamily.Name)]
public sealed class DescribeCommandTests : IDisposable
{
    private const string Database = "app";

    // The event of the driver's own log, as the describer's log names it.
    private static readonly string DriverEvent = FamilyDatabases.EngineName + ".driver";

    // The password of the account of the log test, which the server holds and the run's output and log must not.
    private const string AccountPassword = Secrets.Marker;

    private static readonly IReadOnlyList<FixtureCase> Cases = FixtureCases.InFolder(FamilyDatabases.Fixtures.Folder);

    // The aliases by which MySqlConnector reads a password, and the two of a certificate's.
    public static TheoryData<string> PasswordKeys => ["Password", "pwd", "CertificatePassword", "Certificate Password"];

    private readonly FamilyDatabases _server;
    private readonly CliRun _run = new();
    private readonly TestProject _project;

    public DescribeCommandTests(FamilyDatabases server)
    {
        _server = server;
        _run.Describers.Add(new MySqlFamilyDescriber(FamilyDatabases.Dialect));
        _project = Plans
            .OfDialect(_run.Folder, SqlDialectName.Canonical(FamilyDatabases.Dialect), directory: "")
            .AnsweredBy(_run.Processes);
        _project.Settings["database"] = Database;
        // The default output, the repository, has no describer for a dialect of the family to ask.
        _project.Settings["output"] = "Methods";
        // The engines of the family are held until they launch, as the project's own build holds them.
        _project.Unreleased = true;
    }

    public void Dispose() => _run.Dispose();

    private Task<CliResult> DescribeWithAsync(string connection, params string[] args) =>
        _run.RunAsync(["describe", "--connection", Database + "=" + connection, .. args]);

    // An entry as two runs that describe the same query give it: where its name stands in the text, the versions of
    // the tool and of the server, and the name of the database are left out.
    private static SidecarEntry Comparable(SidecarEntry entry) =>
        entry with
        {
            NameSpan = default,
            ToolVersion = "*",
            ServerVersion = "*",
            Database = "*",
        };

    [Fact]
    public async Task Describe_FixtureQueries_WritesTheFixturesEntries()
    {
        var files = Cases.ToDictionary(
            static found => found,
            found => _project.AddSql(found.Name + ".sql", found.Query)
        );

        var result = await DescribeWithAsync(_server.ConnectionString);

        result.ExitCode.ShouldBe(0, result.Error);
        result.Out.ShouldBe($"app ({FamilyDatabases.EngineName}): {Cases.Count} described, 0 skipped, 0 failed\n");
        foreach (var (fixture, path) in files)
        {
            var written = SidecarFiles.Read(path).Queries.ShouldHaveSingleItem(fixture.ToString());
            var expected = SidecarReader
                .Read(fixture.Expected, unreleased: true)
                .Sidecar.ShouldNotBeNull(fixture.ToString())
                .Queries.ShouldHaveSingleItem(fixture.ToString());
            Comparable(written).ShouldBe(Comparable(expected), fixture.ToString());
        }
    }

    // The account, its password, the host and the port are the test's own: the log holds the driver's events, each of a
    // category of MySqlConnector, and none of the words of the connection.
    [Fact]
    public async Task Describe_WithLog_HoldsDriverEventsAndNoConnectionWord()
    {
        var user = NewUser();
        await _server.ExecuteAsync($"CREATE USER '{user}'@'%' IDENTIFIED BY '{AccountPassword}'");
        try
        {
            await _server.ExecuteAsync($"GRANT SELECT ON {FamilyDatabases.Database}.* TO '{user}'@'%'");
            _ = _project.AddSql("one.sql", "-- name: One\nSELECT 1 AS one;\n");
            var connection = new MySqlConnectionStringBuilder(_server.ConnectionString)
            {
                UserID = user,
                Password = AccountPassword,
            };
            var log = _run.Folder.PathOf("run.log");

            var result = await DescribeWithAsync(connection.ConnectionString, "--log", log);

            result.ExitCode.ShouldBe(0, result.Error);
            LogReader
                .Events(log, DriverEvent)
                .ShouldContain(logged =>
                    logged.GetProperty("category").GetString()!.StartsWith("MySqlConnector.", StringComparison.Ordinal)
                );
            await ShouldNotHoldAsync(result, log, user, AccountPassword, connection.Server, PortOf(connection));
        }
        finally
        {
            await _server.ExecuteAsync($"DROP USER IF EXISTS '{user}'@'%'");
        }
    }

    // A wrong password under each key by which MySqlConnector reads one, with a certificate's password beside the
    // wrong one where the key is a certificate's: the server refuses the login, and nothing the run printed or logged
    // holds the password, the user, the host or the port.  The user is the test's own, and no account of it exists.
    [Theory]
    [MemberData(nameof(PasswordKeys))]
    public async Task Describe_WrongPasswordUnderAKeyWithLog_IsSqlsrc224AndNothingPrintedOrLoggedHoldsTheValue(
        string key
    )
    {
        var secret = NewSecret();
        var user = NewUser();
        var builder = new MySqlConnectionStringBuilder(_server.ConnectionString) { UserID = user };
        var (connection, secrets) = WithKey(builder, key, secret);
        _ = _project.AddSql("one.sql", "-- name: One\nSELECT 1 AS one;\n");
        var log = _run.Folder.PathOf("run.log");

        var result = await DescribeWithAsync(connection, "--log", log);

        result.ExitCode.ShouldBe(1);
        result.Error.ShouldContain("error SQLSRC224: ");
        result.Error.ShouldContain("    server: Error 1045 (28000): " + ConnectionErrors.LoginRefused);
        ServerLinesOf(LogReader.Read(log), "SQLSRC224")
            .ShouldBe(["Error 1045 (28000): " + ConnectionErrors.LoginRefused]);
        await ShouldNotHoldAsync(result, log, [.. secrets, user, builder.Server, PortOf(builder)]);
    }

    // The same under a port that refuses at once.
    [Theory]
    [MemberData(nameof(PasswordKeys))]
    public async Task Describe_RefusedPortUnderAKeyWithLog_IsSqlsrc224AndNothingPrintedOrLoggedHoldsTheValue(string key)
    {
        var secret = NewSecret();
        var user = NewUser();
        var builder = new MySqlConnectionStringBuilder(_server.ConnectionString) { UserID = user, Port = 1 };
        var (connection, secrets) = WithKey(builder, key, secret);
        _ = _project.AddSql("one.sql", "-- name: One\nSELECT 1 AS one;\n");
        var log = _run.Folder.PathOf("run.log");

        var result = await DescribeWithAsync(connection, "--log", log);

        result.ExitCode.ShouldBe(1);
        result.Error.ShouldContain("error SQLSRC224: ");
        result.Error.ShouldContain("    server: Error 1042: " + ConnectionErrors.UnreachablePrefix);
        ServerLinesOf(LogReader.Read(log), "SQLSRC224").ShouldBe(["Error 1042: " + ConnectionErrors.UnreachablePrefix]);
        await ShouldNotHoldAsync(result, log, [.. secrets, user, builder.Server]);
    }

    // The connection as its text, with the key as the test writes it and the secret as its value: MySqlConnector's
    // builder writes every alias as its own key, so the key is appended to a string that has no password of its own.
    // A certificate's password has no certificate to open, and the password the value needs beside it is a wrong one.
    // It also gives the secrets the text holds.
    private static (string Connection, string[] Secrets) WithKey(
        MySqlConnectionStringBuilder builder,
        string key,
        string secret
    )
    {
        _ = builder.Remove("Password");
        if (key is "Password" or "pwd")
        {
            return ($"{builder.ConnectionString};{key}={secret}", [secret]);
        }

        var wrong = NewSecret();
        return ($"{builder.ConnectionString};Password={wrong};{key}={secret}", [secret, wrong]);
    }

    private static string PortOf(MySqlConnectionStringBuilder builder) =>
        builder.Port.ToString(CultureInfo.InvariantCulture);

    private static string NewUser() => $"sqlsrc_cmd_{Guid.NewGuid():N}"[..32];

    private static string NewSecret() => "sqlsrc_secret_" + Guid.NewGuid().ToString("N");

    // The texts of the "server" lines of the one diagnostic of the log with the id.
    private static IReadOnlyList<string?> ServerLinesOf(IReadOnlyList<JsonElement> events, string id) =>
        [
            .. events
                .Where(logged =>
                    LogReader.EventOf(logged) == "diagnostic" && logged.GetProperty("id").GetString() == id
                )
                .ShouldHaveSingleItem()
                .GetProperty("lines")
                .EnumerateArray()
                .Where(static line => line.GetProperty("label").GetString() == "server")
                .Select(static line => line.GetProperty("text").GetString()),
        ];

    // Neither what the run printed nor its log holds any of the words.
    private static async Task ShouldNotHoldAsync(CliResult result, string log, params string?[] words)
    {
        var text = await File.ReadAllTextAsync(log, TestContext.Current.CancellationToken);
        foreach (var word in words.OfType<string>())
        {
            text.ShouldNotContain(word);
            result.Out.ShouldNotContain(word);
            result.Error.ShouldNotContain(word);
        }
    }
}
