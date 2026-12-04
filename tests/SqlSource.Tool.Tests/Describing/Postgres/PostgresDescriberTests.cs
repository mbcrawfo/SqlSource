using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading.Tasks;
using Npgsql;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Testing;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.Postgres;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.Postgres;

// The describer of PostgreSQL where no server is needed: its dialect, its decisions, the secrets of a connection
// string, the password Npgsql would take from the environment or a password file among them, its rewrite, the settings
// it is made with, and what "open" answered, the session's server or the failure, a connection string the driver
// cannot read included.
public sealed class PostgresDescriberTests
{
    [Fact]
    public void Dialect_OfTheDescriber_IsPostgreSql() =>
        new PostgresDescriber().Dialect.ShouldBe(SqlDialect.PostgreSql);

    // What replay prints without --verbose: the walk's decisions and the table match.
    [Fact]
    public void DecisionEvents_OfTheDescriber_AreTheWalksAndTheTableMatch() =>
        new PostgresDescriber().DecisionEvents.ShouldBe(["walk.node", "walk.column", "table-match"]);

    [Fact]
    public void SecretsOf_ConnectionWithBothPasswords_IsBoth() =>
        new PostgresDescriber()
            .SecretsOf("Host=h;Password=pw;SSL Password=kp", static _ => null)
            .ShouldBe(["pw", "kp"], ignoreOrder: true);

    // A string the driver cannot read has no parts it knows, and opening it fails in its own place.
    [Fact]
    public void SecretsOf_ConnectionTheDriverCannotRead_IsNone() =>
        new PostgresDescriber().SecretsOf("Nonsense=1", static _ => null).ShouldBeEmpty();

    // A keyword the builder knows with a value it cannot read: the builder throws, whatever else the string holds.
    [Fact]
    public void SecretsOf_ConnectionWithAValueTheDriverCannotRead_IsNone() =>
        new PostgresDescriber().SecretsOf("Password=pw;Port=abc", static _ => null).ShouldBeEmpty();

    // Npgsql takes the password of the environment when the string has none.
    [Fact]
    public void SecretsOf_NoPasswordAndPgPasswordSet_IsPgPassword() =>
        new PostgresDescriber().SecretsOf("Host=h", Environments.Of(("PGPASSWORD", "envpass1"))).ShouldBe(["envpass1"]);

    [Fact]
    public void SecretsOf_PasswordInTheStringAndPgPasswordSet_IsTheStringsAlone() =>
        new PostgresDescriber()
            .SecretsOf("Host=h;Password=pw", Environments.Of(("PGPASSWORD", "envpass1")))
            .ShouldBe(["pw"]);

    [Fact]
    public void SecretsOf_NoPasswordAndAPasswordFile_IsItsPasswords()
    {
        using var folder = new TempFolder();
        var file = folder.WriteFile("pgpass", "# c\nh:5432:db:u:filepass1\n*:*:*:*:filepass2\n");

        new PostgresDescriber()
            .SecretsOf("Host=h", Environments.Of(("PGPASSFILE", file)))
            .ShouldBe(["filepass1", "filepass2"]);
    }

    // PGPASSWORD is before the file in Npgsql, so a file is not read when it is set.
    [Fact]
    public void SecretsOf_PgPasswordAndAPasswordFile_IsPgPassword()
    {
        using var folder = new TempFolder();
        var file = folder.WriteFile("pgpass", "h:5432:db:u:filepass1\n");

        new PostgresDescriber()
            .SecretsOf("Host=h", Environments.Of(("PGPASSWORD", "envpass1"), ("PGPASSFILE", file)))
            .ShouldBe(["envpass1"]);
    }

    [Fact]
    public void SecretsOf_PasswordInTheStringAndAPasswordFile_IsTheStringsAlone()
    {
        using var folder = new TempFolder();
        var file = folder.WriteFile("pgpass", "h:5432:db:u:filepass1\n");

        new PostgresDescriber().SecretsOf("Host=h;Password=pw", Environments.Of(("PGPASSFILE", file))).ShouldBe(["pw"]);
    }

    [Fact]
    public void SecretsOf_PassfileInTheString_WinsOverPgPassFile()
    {
        using var folder = new TempFolder();
        var own = folder.WriteFile("own", "h:5432:db:u:ownpass1\n");
        var other = folder.WriteFile("other", "h:5432:db:u:otherpass1\n");

        new PostgresDescriber()
            .SecretsOf($"Host=h;Passfile={own}", Environments.Of(("PGPASSFILE", other)))
            .ShouldBe(["ownpass1"]);
    }

    // Npgsql reads the default file of the system it runs on, and not the other's.
    [Fact]
    public void SecretsOf_DefaultPasswordFiles_AreTheSystemsAlone()
    {
        using var folder = new TempFolder();
        _ = folder.WriteFile(".pgpass", "h:5432:db:u:homepass1\n");
        _ = folder.WriteFile(Path.Combine("postgresql", "pgpass.conf"), "h:5432:db:u:apppass1\n");

        new PostgresDescriber()
            .SecretsOf("Host=h", Environments.Of(("HOME", folder.Path), ("APPDATA", folder.Path)))
            .ShouldBe([OperatingSystem.IsWindows() ? "apppass1" : "homepass1"]);
    }

    // The entry Npgsql would use is found from the string's host, port, database and user, and PGUSER for a string
    // without one.
    [Theory]
    [InlineData("Host=pg1;Port=6000;Database=db;Username=u", null, "match")]
    [InlineData("Host=pg1:6000;Database=db;Username=u", null, "match")]
    [InlineData("Host=pg1;Port=6000;Database=db", "u", "match")]
    [InlineData("Host=pg1;Port=6000;Username=u", null, "other-db")]
    [InlineData("Host=pg1;Port=6000;Database=db", null, "other-user|match|fallback")]
    [InlineData("Host=pg1;Port=6000;Database=db", "", "other-user|match|fallback")]
    [InlineData("Host=pg1;Port=6000;Database=db;Username=", null, "other-user|match|fallback")]
    [InlineData("Host=pg2;Port=6000;Database=db;Username=u", null, "fallback")]
    public void SecretsOf_PasswordFile_IsTheEntriesThatMayMatchUpToTheFirstSure(
        string connection,
        string? pgUser,
        string expected
    )
    {
        using var folder = new TempFolder();
        var file = folder.WriteFile(
            "pgpass",
            "pg1:5432:db:u:other-port\npg1:6000:billing:u:other-db\npg1:6000:db:bob:other-user\npg1:6000:db:u:match\n"
                + "*:*:*:*:fallback\n"
        );

        var environment = pgUser is null
            ? Environments.Of(("PGPASSFILE", file))
            : Environments.Of(("PGPASSFILE", file), ("PGUSER", pgUser));

        new PostgresDescriber().SecretsOf(connection, environment).ShouldBe(expected.Split('|'));
    }

    [Fact]
    public void SecretsOf_PasswordFileMissingOrAFolder_IsNoneAndDoesNotThrow()
    {
        using var folder = new TempFolder();
        var describer = new PostgresDescriber();

        describer
            .SecretsOf("Host=h", Environments.Of(("PGPASSFILE", Path.Combine(folder.Path, "none"))))
            .ShouldBeEmpty();
        describer.SecretsOf("Host=h", Environments.Of(("PGPASSFILE", folder.Path))).ShouldBeEmpty();
        describer.SecretsOf("Host=h", Environments.Of(("PGPASSFILE", "bad\0name"))).ShouldBeEmpty();
    }

    // A pipe can be read once, and the driver reads the password file after the tool: the tool leaves it unread.
    [Fact]
    public async Task SecretsOf_PasswordFileThatIsAPipe_IsNoneAndLeavesItUnread()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A pipe has no path of /dev/fd on Windows.");
        using var server = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.None);
        using var client = new AnonymousPipeClientStream(PipeDirection.In, server.ClientSafePipeHandle);
        byte[] line = [.. "*:*:*:*:pipepass1\n"u8];
        var token = TestContext.Current.CancellationToken;
        await server.WriteAsync(line, token);
        await server.FlushAsync(token);
        var path = "/dev/fd/" + server.GetClientHandleAsString();

        // A read of the pipe would wait for its writer to close it.
        var secrets = await Eventually.WithinAsync(
            Task.Run(() => new PostgresDescriber().SecretsOf("Host=h", Environments.Of(("PGPASSFILE", path)))),
            "the pipe was read"
        );

        secrets.ShouldBeEmpty();

        var read = new byte[line.Length];
        await client.ReadExactlyAsync(read, token);
        read.ShouldBe(line);
    }

    // A named pipe with no writer would block whoever opens it, so it is not opened.
    [Fact]
    public async Task SecretsOf_PasswordFileThatIsANamedPipe_IsNoneAndIsNotOpened()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "mkfifo is a command of Unix.");
        Programs.SkipUnlessOnPath("mkfifo");
        using var folder = new TempFolder();
        var path = folder.PathOf("pgpass");
        var made = await Programs.RunAsync(new ProcessStartInfo("mkfifo", [path]), Eventually.Patience);
        made.ExitCode.ShouldBe(0, made.Error);

        var secrets = await Eventually.WithinAsync(
            Task.Run(() => new PostgresDescriber().SecretsOf("Host=h", Environments.Of(("PGPASSFILE", path)))),
            "the named pipe was opened"
        );

        secrets.ShouldBeEmpty();
    }

    // SSL Password is no Password: Npgsql still takes PGPASSWORD for a string that has only an SSL Password, so both
    // are secrets.
    [Fact]
    public void SecretsOf_SslPasswordOnlyAndPgPasswordSet_IsBoth() =>
        new PostgresDescriber()
            .SecretsOf("Host=h;SSL Password=kp", Environments.Of(("PGPASSWORD", "envpass1")))
            .ShouldBe(["kp", "envpass1"], ignoreOrder: true);

    [Fact]
    public void RewriteOf_ConnectionString_IsTheBuildersText() =>
        new PostgresDescriber()
            .RewriteOf("host=h;password=pw")
            .ShouldBe(new NpgsqlConnectionStringBuilder("host=h;password=pw").ConnectionString);

    [Theory]
    [InlineData("Nonsense=1")]
    [InlineData("Password=pw;Port=abc")]
    public void RewriteOf_ConnectionTheDriverCannotRead_IsNull(string connection) =>
        new PostgresDescriber().RewriteOf(connection).ShouldBeNull();

    // The list is closed: nothing else reaches a SET LOCAL, and a describer that would send it is never made.
    [Theory]
    [InlineData("work_mem=1")]
    [InlineData("enable_hashjoin=off; DROP TABLE users")]
    public void Constructor_SettingOutsideTheList_Throws(string setting) =>
        Should.Throw<ArgumentException>(() => new PostgresDescriber(["enable_nestloop=off", setting]));

    // The connection of a script is the word "replay", which no driver could open: nothing of Npgsql runs.
    [Fact]
    public async Task OpenAsync_ReplayedOpen_GivesTheServerOfTheAnswerAndTouchesNoConnection()
    {
        var exchange = new PostgresScript().Open().Play();

        await using var session = await PostgresScript.SessionAsync(exchange);

        session.Server.ShouldBe(
            new ServerInfo(
                "18.4",
                "Npgsql",
                "10.0.3",
                new EquatableArray<ServerSetting>([
                    new ServerSetting("search_path", "\"$user\", public"),
                    new ServerSetting("plan_cache_mode", "auto"),
                    new ServerSetting("standard_conforming_strings", "on"),
                ])
            )
        );
        exchange.Unused.ShouldBeEmpty();
    }

    [Fact]
    public async Task OpenAsync_ReplayedError_IsSqlsrc224ForTheDatabase()
    {
        var error = new PostgresServerError("3D000", ConnectionErrors.NoSuchDatabase, null, null, null);
        var exchange = new PostgresScript()
            .Answer("open", PostgresOpenRequest.Instance, new PostgresOpenAnswer(null, null, null, error))
            .Play();

        var opened = await PostgresScript.OpenAsync(exchange);

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC224");
        failure.Arguments.ShouldBe([PostgresScript.Database]);
        failure.ServerLines.ShouldBe(["3D000: the server has no such database"]);
    }

    // A user causes each of these, so none is an exception, and the driver's own text, whose inner exception
    // quotes the value, is not passed on.
    [Theory]
    [InlineData("Host=127.0.0.1;Port=" + Secrets.Marker)]
    [InlineData("Host=127.0.0.1;Bogus=" + Secrets.Marker)]
    [InlineData(Secrets.Marker)]
    [InlineData("Password=" + Secrets.Marker)]
    public async Task OpenAsync_ConnectionStringNpgsqlCannotRead_IsSqlsrc224WithoutTheDriversText(string connection)
    {
        var opened = await PostgresScript.OpenAsync(LiveExchange.Instance, connection: connection);

        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC224");
        failure.ServerLines.ShouldBe([ConnectionErrors.UnreadableConnectionString]);
        failure
            .Arguments.Concat(failure.ServerLines)
            .ShouldAllBe(text => !text.Contains(Secrets.Marker, StringComparison.Ordinal));
    }

    // The describer refuses Multiplexing=true before it connects, so the port that nothing listens on is never tried.
    [Fact]
    public async Task OpenAsync_Multiplexing_IsSqlsrc236WithTheRefusalAsItsLine()
    {
        var opened = await PostgresScript.OpenAsync(
            LiveExchange.Instance,
            connection: "Host=127.0.0.1;Port=1;Multiplexing=true"
        );

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC236");
        failure.ServerLines.ShouldBe(["Multiplexing=true does not keep one session"]);
    }
}
