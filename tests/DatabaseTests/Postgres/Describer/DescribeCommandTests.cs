using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using Shouldly;
using SqlSource.DatabaseTests.TestHarness;
using SqlSource.Snapshot;
using SqlSource.Snapshot.Reading;
using SqlSource.Testing;
using SqlSource.Tool.Describing.Postgres;
using SqlSource.Tool.Testing;
using SqlSource.Tool.Testing.Fixtures;
using SqlSource.Tool.Watching;
using Xunit;

namespace SqlSource.DatabaseTests.Postgres.Describer;

// The whole "describe" command in process, as Cli.Run runs it, with the PostgreSQL describer against the container:
// one postgres project in the run's folder whose settings file names the database "app" for its .sql files, and a
// connection for "app" on the command line to the container's database "fixtures", the one the describer's fixtures
// were recorded on.  The tool's own tests run the same command with a describer of their own.
[Collection(UsesPostgres.Name)]
public sealed class DescribeCommandTests : IDisposable
{
    private const string Database = "app";

    // The event of the driver's own log, as the describer's log names it.
    private const string DriverEvent = "postgres.driver";

    // The application of the log test, a word that nothing else of a run writes, as the role and the database of
    // ScratchSchema are.
    private const string LogApplication = "sqlsrc_quokka";

    // Not the password that CreateLogRoleAndDatabaseAsync gives the role.
    private const string WrongPassword = "sqlsrc_not_the_password";

    // The cases of the describer's fixtures that a describer with no settings of the planner describes.  A case
    // with an explain-settings.txt turns join methods off, which a run of the command cannot.
    private static readonly IReadOnlyList<FixtureCase> Cases =
    [
        .. FixtureCases
            .InFolder(DescriberFixtures.Postgres.Folder)
            .Where(static found => !File.Exists(Path.Combine(found.Folder, FixtureCase.ExplainSettingsFile))),
    ];

    private readonly PostgresDatabases _postgres;
    private readonly CliRun _run = new();
    private readonly FixtureProjects _fixtures = new();
    private readonly TestProject _project;

    public DescribeCommandTests(PostgresDatabases postgres)
    {
        _postgres = postgres;
        _run.Describers.Add(new PostgresDescriber());
        _project = Plans.Postgres(_run.Folder, directory: "").AnsweredBy(_run.Processes);
        _project.Settings["database"] = Database;
    }

    public void Dispose()
    {
        _run.Dispose();
        _fixtures.Dispose();
    }

    // Each case's query as a file of its own, by the case's name.
    private Dictionary<FixtureCase, string> AddCases() =>
        Cases.ToDictionary(static found => found, found => _project.AddSql(found.Name + ".sql", found.Query));

    private Task<CliResult> DescribeAsync(params string[] args) => DescribeWithAsync(_postgres.ConnectionString, args);

    private Task<CliResult> DescribeWithAsync(string connection, params string[] args) =>
        _run.RunAsync(["describe", "--connection", Database + "=" + connection, .. args]);

    // "describe" over the copy of a fixture project on the real host, which takes no --connection: the run's
    // connections can come from the environment and the .env file alone.
    private static async Task<CliResult> DescribeWithoutConnectionAsync(string project)
    {
        using var run = CliRun.Real(Path.GetDirectoryName(project)!);
        run.ReleasedDescribers = true;
        return await run.RunAsync("describe", project);
    }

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
        var files = AddCases();

        var result = await DescribeAsync();

        result.ExitCode.ShouldBe(0, result.Error);
        result.Out.ShouldBe($"app (postgres): {Cases.Count} described, 0 skipped, 0 failed\n");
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

    // The real watcher and the real clock over the run's folder: a .sql file that is saved with another column is
    // described again, and its sidecar says so.  The folder is under the temporary folder, where a test's host watches.
    [Fact]
    public async Task Watch_SqlFileChanged_RewritesItsSidecar()
    {
        _run.Time = TimeProvider.System;
        var path = _project.AddSql("one.sql", "-- name: One\nSELECT 1 AS one;\n");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var running = _run.Start(
            stop.Token,
            "describe",
            "--watch",
            "--connection",
            Database + "=" + _postgres.ConnectionString
        );
        try
        {
            await Eventually.TrueAsync(
                () => running.Output.Contains(WatchSession.WatchingMarker, StringComparison.Ordinal),
                "The watch did not finish its first pass.  It wrote: " + running.Output + running.Errors
            );
            SidecarFiles
                .Read(path)
                .Queries.ShouldHaveSingleItem()
                .Columns.ShouldNotBeNull()
                .Select(static column => column.Name)
                .ShouldBe(["one"]);

            await File.WriteAllTextAsync(
                path,
                "-- name: One\nSELECT 1 AS one, 2 AS two;\n",
                TestContext.Current.CancellationToken
            );

            await Eventually.TrueAsync(
                () => SidecarColumns(path).SequenceEqual(["one", "two"]),
                "The watch did not rewrite the sidecar.  It wrote: " + running.Output + running.Errors
            );
        }
        finally
        {
            await stop.CancelAsync();
        }

        var result = await Eventually.WithinAsync(running.Ended, "The watch did not end when it was stopped.");
        result.ExitCode.ShouldBe(0, result.Error);
    }

    // The names of the columns of the sidecar's one entry, or none while the sidecar is being replaced.
    private static string[] SidecarColumns(string sql)
    {
        try
        {
            return [.. SidecarFiles.Read(sql).Queries.Single().Columns?.Select(static column => column.Name) ?? []];
        }
        catch (IOException)
        {
            return [];
        }
    }

    // The copy of the fixture Single names the database "billing", and the connection is in the .env file beside it
    // alone, in double quotes with the backslash and the quote escaped, which a connection string may hold.
    [Fact]
    public async Task Describe_ConnectionInADotEnvFileAlone_WritesItsSidecar()
    {
        var project = _fixtures.Copy("Single");
        // Single has no type that claims its queries.
        _ = _fixtures.WriteFile("Single/Queries/Queries.cs", Plans.Type);
        var connection = _postgres
            .ConnectionString.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
        _ = _fixtures.WriteFile("Single/.env", $"SQLSOURCE_CONNECTION_BILLING=\"{connection}\"\n");

        var result = await DescribeWithoutConnectionAsync(project);

        result.ExitCode.ShouldBe(0, result.Error);
        result.Out.ShouldBe("billing (postgres): 1 described, 0 skipped, 0 failed\n");
        var entry = SidecarFiles.Read(_fixtures.PathOf("Single/Queries/Users.sql")).Queries.ShouldHaveSingleItem();
        entry.Name.ShouldBe("GetUser");
        entry.Engine.ShouldBe(SidecarValues.Engine.Postgres);
    }

    [Fact]
    public async Task Describe_Again_SkipsEveryQueryAndWritesNoFile()
    {
        var sidecars = AddCases().Values.Select(SidecarFormat.PathFor).ToArray();
        (await DescribeAsync()).ExitCode.ShouldBe(0);
        foreach (var sidecar in sidecars)
        {
            File.SetLastWriteTimeUtc(sidecar, SidecarFiles.Old);
        }

        var result = await DescribeAsync();

        result.ExitCode.ShouldBe(0, result.Error);
        result.Out.ShouldBe($"app (postgres): 0 described, {Cases.Count} skipped, 0 failed\n");
        foreach (var sidecar in sidecars)
        {
            File.GetLastWriteTimeUtc(sidecar).ShouldBe(SidecarFiles.Old, sidecar);
        }
    }

    [Fact]
    public async Task Check_AfterDescribe_IsTheSame()
    {
        _ = AddCases();
        (await DescribeAsync()).ExitCode.ShouldBe(0);

        var result = await DescribeAsync("--check");

        result.ExitCode.ShouldBe(0, result.Error);
        result.Out.ShouldBe($"app (postgres): {Cases.Count} same, 0 differ, 0 failed\n");
    }

    // The table is the test's own: the fixture cases describe the schema as schema.sql has it.
    [Fact]
    public async Task Check_ColumnAddedAfterDescribe_DiffersUntilDescribedWithForce()
    {
        await _postgres.ExecuteAsync("CREATE TABLE command_widgets (id integer PRIMARY KEY, name text NOT NULL)");
        try
        {
            var widgets = _project.AddSql("widgets.sql", "-- name: GetWidgets\nSELECT * FROM command_widgets;\n");
            var described = await DescribeAsync();
            described.ExitCode.ShouldBe(0, described.Error);
            await _postgres.ExecuteAsync("ALTER TABLE command_widgets ADD COLUMN note text");

            var check = await DescribeAsync("--check");

            check.ExitCode.ShouldBe(2);
            check.Error.ShouldContain("error SQLSRC219: ");
            check.Error.ShouldContain("'GetWidgets'");

            var forced = await DescribeAsync("--force");

            forced.ExitCode.ShouldBe(0, forced.Error);
            var columns = SidecarFiles.Read(widgets).Queries.ShouldHaveSingleItem().Columns.ShouldNotBeNull();
            columns.Select(static column => column.Name).ShouldBe(["id", "name", "note"]);
        }
        finally
        {
            await _postgres.ExecuteAsync("DROP TABLE IF EXISTS command_widgets");
        }
    }

    // The query, its hash and its column's type stay the same, but a column type that names the old schema would no
    // longer apply, so the origin is what differs.  The query reads a column of two, so that it matches no table,
    // whose schema would differ first.
    [Fact]
    public async Task Check_TableMovedToAnotherSchemaOnTheSearchPath_DiffersInTheOrigin()
    {
        await _postgres.ExecuteAsync(
            "CREATE SCHEMA command_old; CREATE SCHEMA command_new; "
                + "CREATE TABLE command_old.command_moved (id integer PRIMARY KEY, note text)"
        );
        try
        {
            var connection = new NpgsqlConnectionStringBuilder(_postgres.ConnectionString)
            {
                SearchPath = "command_old,command_new",
            }.ConnectionString;
            _ = _project.AddSql("moved.sql", "-- name: GetMoved\nSELECT id FROM command_moved;\n");
            var described = await DescribeWithAsync(connection);
            described.ExitCode.ShouldBe(0, described.Error);
            await _postgres.ExecuteAsync("ALTER TABLE command_old.command_moved SET SCHEMA command_new");

            var check = await DescribeWithAsync(connection, "--check");

            check.ExitCode.ShouldBe(2, check.Error);
            check.Error.ShouldContain(
                "'GetMoved': columns[0].origin.schema is \"command_old\", and the database says \"command_new\""
            );
        }
        finally
        {
            await _postgres.ExecuteAsync(
                "DROP SCHEMA IF EXISTS command_old CASCADE; DROP SCHEMA IF EXISTS command_new CASCADE"
            );
        }
    }

    [Fact]
    public async Task Describe_RejectedQueryBesideAnAcceptedOne_IsSqlsrc225AndSqlsrc217()
    {
        var users = _project.AddSql(
            "users.sql",
            "-- name: Broken\nSELECT no_such_column FROM users;\n\n-- name: Fine\nSELECT id FROM users;\n"
        );

        var result = await DescribeAsync();

        result.ExitCode.ShouldBe(1);
        // At the name of the query, on its first line.
        result.Error.ShouldContain($"{users}(1,10): error SQLSRC225: ");
        result.Error.ShouldContain($"{users} : error SQLSRC217: ");
        File.Exists(SidecarFormat.PathFor(users)).ShouldBeFalse();
    }

    // The host is the container's own, which a name of the test's would not reach; the role, the database and the
    // application are the test's.
    [Fact]
    public async Task Describe_WithLog_HoldsDriverEventsAndNoConnectionWord()
    {
        await CreateLogRoleAndDatabaseAsync();
        _ = _project.AddSql("one.sql", "-- name: One\nSELECT 1 AS one;\n");
        var connection = new NpgsqlConnectionStringBuilder(_postgres.ConnectionString)
        {
            Username = ScratchSchema.LogRoleName,
            Password = Secrets.Marker,
            Database = ScratchSchema.LogDatabaseName,
            ApplicationName = LogApplication,
        };
        var log = _run.Folder.PathOf("run.log");

        var result = await DescribeWithAsync(connection.ConnectionString, "--log", log);

        result.ExitCode.ShouldBe(0, result.Error);
        LogReader
            .Read(log)
            .ShouldContain(logged =>
                LogReader.EventOf(logged) == DriverEvent
                && logged.GetProperty("category").GetString() == "Npgsql.Command"
            );
        var text = await File.ReadAllTextAsync(log, TestContext.Current.CancellationToken);
        foreach (
            var word in new[]
            {
                ScratchSchema.LogRoleName,
                ScratchSchema.LogDatabaseName,
                LogApplication,
                connection.Host!,
                Secrets.Marker,
            }
        )
        {
            text.ShouldNotContain(word);
        }

        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
    }

    // A connection string can turn Npgsql's parameter logging on, and the describer turns it off: the driver's events
    // hold the text of each command and none of its parameters.
    [Fact]
    public async Task Describe_LogParametersWithLog_DriverEventsHoldNoParameter()
    {
        _ = _project.AddSql("one.sql", "-- name: One\nSELECT 1 AS one;\n");
        var connection = new NpgsqlConnectionStringBuilder(_postgres.ConnectionString) { LogParameters = true };
        var log = _run.Folder.PathOf("run.log");

        var result = await DescribeWithAsync(connection.ConnectionString, "--log", log);

        result.ExitCode.ShouldBe(0, result.Error);
        var messages = LogReader
            .Events(log, DriverEvent)
            .Select(static logged => logged.GetProperty("message").GetString() ?? string.Empty)
            .ToList();
        messages.ShouldContain(static message => message.StartsWith("Executing command: ", StringComparison.Ordinal));
        messages.ShouldAllBe(static message => !message.Contains("Parameters:", StringComparison.Ordinal));
    }

    // The port 1 of the container's host refuses at once.  The diagnostic holds the describer's own text, which says
    // what failed and names neither the host nor the user, and so does the rest of the log: the driver's own events
    // say nothing of it.
    [Fact]
    public async Task Describe_ConnectionRefusedWithLog_IsSqlsrc224AndNothingPrintedOrLoggedHoldsTheHostOrTheUser()
    {
        _ = _project.AddSql("one.sql", "-- name: One\nSELECT 1 AS one;\n");
        var host = new NpgsqlConnectionStringBuilder(_postgres.ConnectionString).Host.ShouldNotBeNull();
        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = 1,
            Username = ScratchSchema.LogRoleName,
        };
        var log = _run.Folder.PathOf("run.log");

        var result = await DescribeWithAsync(connection.ConnectionString, "--log", log);

        result.ExitCode.ShouldBe(1);
        result.Error.ShouldContain("error SQLSRC224: ");
        result.Error.ShouldContain("    server: Npgsql could not reach the server: ConnectionRefused");
        ServerLinesOf(LogReader.Read(log), "SQLSRC224")
            .ShouldBe(["Npgsql could not reach the server: ConnectionRefused"]);
        await ShouldNotHoldAsync(result, log, host, ScratchSchema.LogRoleName);
    }

    // The commonest real failure: the server rejects the role's password.  The diagnostic holds the SQLSTATE and the
    // describer's own text, and names neither the role, the host nor the database, nor does the rest of the log.
    [Fact]
    public async Task Describe_WrongPasswordWithLog_IsSqlsrc224AndNothingPrintedOrLoggedHoldsTheUserOrTheHost()
    {
        await CreateLogRoleAndDatabaseAsync();
        _ = _project.AddSql("one.sql", "-- name: One\nSELECT 1 AS one;\n");
        var connection = new NpgsqlConnectionStringBuilder(_postgres.ConnectionString)
        {
            Username = ScratchSchema.LogRoleName,
            Password = WrongPassword,
            Database = ScratchSchema.LogDatabaseName,
        };
        var log = _run.Folder.PathOf("run.log");

        var result = await DescribeWithAsync(connection.ConnectionString, "--log", log);

        result.ExitCode.ShouldBe(1);
        result.Error.ShouldContain("error SQLSRC224: ");
        result.Error.ShouldContain("    server: 28P01: the server refused the password");
        ServerLinesOf(LogReader.Read(log), "SQLSRC224").ShouldBe(["28P01: the server refused the password"]);
        await ShouldNotHoldAsync(
            result,
            log,
            connection.Host!,
            ScratchSchema.LogRoleName,
            ScratchSchema.LogDatabaseName
        );
    }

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
    private static async Task ShouldNotHoldAsync(CliResult result, string log, params string[] words)
    {
        var text = await File.ReadAllTextAsync(log, TestContext.Current.CancellationToken);
        foreach (var word in words)
        {
            text.ShouldNotContain(word);
            result.Out.ShouldNotContain(word);
            result.Error.ShouldNotContain(word);
        }
    }

    // The role's text asks the catalog itself; CREATE DATABASE cannot run in a DO block, so the catalog is asked here.
    private async Task CreateLogRoleAndDatabaseAsync()
    {
        await _postgres.ExecuteAsync(ScratchSchema.LogRole);
        if (
            await _postgres.ScalarAsync(
                $"SELECT count(*) FROM pg_catalog.pg_database WHERE datname = '{ScratchSchema.LogDatabaseName}'"
            )
            is 0L
        )
        {
            await _postgres.ExecuteAsync(ScratchSchema.LogDatabase);
        }
    }
}
