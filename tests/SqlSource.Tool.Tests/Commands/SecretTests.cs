using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Capture;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.Postgres;
using SqlSource.Tool.Describing.SqlServer;
using SqlSource.Tool.Testing;
using SqlSource.Tool.Testing.Bundles;
using Xunit;

namespace SqlSource.Tool.Tests.Commands;

// No value of a connection is ever printed: not by an error of the run, not for a command line that is
// wrong, and not when a describer breaks its own rule.
public sealed class SecretTests : IDisposable
{
    private readonly DescribeScene _scene = new();
    private readonly string _users;

    public SecretTests()
    {
        _scene.Run.Environment.Clear();
        _users = _scene.Project.AddSql("Users.sql", "-- name: Bad\nSELECT 1;\n\n-- name: Good\nSELECT 2;\n");
    }

    public void Dispose() => _scene.Dispose();

    // A project with every error a describe run reports of its databases and sidecars but SQLSRC215, when "postgres"
    // has a connection:
    // a failure of the describer and SQLSRC217 in Users.sql, SQLSRC213 for "reports", SQLSRC214 for the two "app"
    // databases, SQLSRC216 for "mssql", SQLSRC218 for a sidecar that cannot be written, and SQLSRC221.
    private void AddEveryError()
    {
        _scene.Describer.Failures["Bad"] = FakeDescriber.Failure(
            "Bad",
            DescribeStep.Explain,
            "check the SQL",
            "could not explain"
        );
        _ = _scene.Project.AddSql("Reports.sql", "-- name: Report\n-- database: reports\nSELECT 3;\n");
        _ = _scene.Project.AddSql(
            "Shared.sql",
            "-- name: One\n-- database: app-v2\nSELECT 4;\n\n-- name: Two\n-- database: app_v2\nSELECT 5;\n"
        );
        _ = _scene.Project.AddSql("Other.sql", "-- dialect: mssql\n-- name: Other\nSELECT 6;\n");
        var locked = _scene.Project.AddSql("Locked.sql", "-- name: Locked\nSELECT 7;\n");
        _ = Directory.CreateDirectory(SidecarFormat.PathFor(locked));
        var newer = _scene.Project.AddSql("Newer.sql", "-- name: Newer\nSELECT 8;\n");
        File.WriteAllText(SidecarFormat.PathFor(newer), SidecarFiles.Newer);
    }

    private static string[] ServerLinesOf(CliResult result) =>
        [.. result.Error.Split('\n').Where(static line => line.StartsWith("    server: ", StringComparison.Ordinal))];

    private static void ShouldHold(CliResult result, string ids)
    {
        result.ExitCode.ShouldBe(1);
        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
        foreach (var id in ids.Split(','))
        {
            result.Error.ShouldContain($"error SQLSRC{id}: ");
        }
    }

    [Theory]
    [InlineData("--connection", "postgres=" + Secrets.ConnectionWithMarker)]
    [InlineData("--connection=postgres=" + Secrets.ConnectionWithMarker)]
    [InlineData("--connection:postgres=" + Secrets.ConnectionWithMarker)]
    public async Task Run_ValueOnTheCommandLineAndEveryError_IsNeverPrinted(params string[] args)
    {
        AddEveryError();

        var result = await _scene.DescribeAsync(args);

        ShouldHold(result, "213,214,216,217,218,221,999");
        _scene.Describer.Opened.ShouldAllBe(request => request.Connection == Secrets.ConnectionWithMarker);
    }

    // The same run with a log: the file holds every error, and the marker word nowhere.
    [Fact]
    public async Task Run_ValueOnTheCommandLineAndEveryErrorWithLog_IsNeverLogged()
    {
        AddEveryError();

        var result = await _scene.DescribeAsync(
            "--connection",
            "postgres=" + Secrets.ConnectionWithMarker,
            "--log",
            "run.log"
        );

        ShouldHold(result, "213,214,216,217,218,221,999");
        var log = await File.ReadAllTextAsync(
            _scene.Run.Folder.PathOf("run.log"),
            TestContext.Current.CancellationToken
        );
        log.ShouldNotContain(Secrets.Marker);
        foreach (var id in new[] { "213", "214", "216", "217", "218", "221", "999" })
        {
            log.ShouldContain($"\"id\":\"SQLSRC{id}\"");
        }
    }

    // The describer of PostgreSQL itself, given a connection that nothing answers: the port 1 of this machine
    // refuses at once, with the driver's message naming the host and the port.  The describer's own text is printed,
    // at no step, and neither the value, the host nor the user is anywhere: not printed, not in the log, not in the
    // capture.
    [Fact]
    public async Task Run_PostgresDescriberThatCannotOpen_PrintsSqlsrc224AndNothingOfTheValue()
    {
        _scene.Run.Describers.Clear();
        _scene.Run.Describers.Add(new PostgresDescriber());
        _scene.Run.Environment["SQLSOURCE_CONNECTION_POSTGRES"] =
            "Host=127.0.0.1;Port=1;Timeout=5;Username=sqlsrc_unreached;Password=" + Secrets.Marker;

        var result = await _scene.DescribeAsync("--log", "run.log");

        ShouldHold(result, "224");
        result.Error.ShouldContain("error SQLSRC224: The database 'postgres' could not be opened\n");
        ServerLinesOf(result).ShouldBe(["    server: Npgsql could not reach the server: ConnectionRefused"]);
        result.Error.ShouldNotContain("    step: ");
        // The run prints each part of the value as "***", so without one the failure held none, its help included.
        result.Error.ShouldNotContain("***");
        result.Out.ShouldNotContain("127.0.0.1");
        result.Out.ShouldNotContain("sqlsrc_unreached");
        result.Error.ShouldNotContain("127.0.0.1");
        result.Error.ShouldNotContain("sqlsrc_unreached");
        var log = await File.ReadAllTextAsync(
            _scene.Run.Folder.PathOf("run.log"),
            TestContext.Current.CancellationToken
        );
        log.ShouldNotContain(Secrets.Marker);
        log.ShouldNotContain("127.0.0.1");
        log.ShouldNotContain("sqlsrc_unreached");
        log.ShouldContain("\"id\":\"SQLSRC224\"");
        CaptureJson.Write(_scene.Run.Capture).ShouldNotContain(Secrets.Marker);
        CaptureJson.Write(_scene.Run.Capture).ShouldNotContain("127.0.0.1");
        CaptureJson.Write(_scene.Run.Capture).ShouldNotContain("sqlsrc_unreached");
    }

    // The describer of SQL Server itself, as PostgreSQL's above: an mssql query, and a value whose port 1 refuses at
    // once.  The describer's own text is printed, at no step, and neither the value nor the host is anywhere.
    // SqlClient's events are forwarded for the session's life, and a connection that is refused runs no command, so it
    // writes none.  SqlClient tries a refused port again until the connect timeout ends.  On Windows it then reports
    // WAIT_TIMEOUT, 258, which is the text of a connection that timed out.  On Linux it gives the socket's error as
    // Success, which names no reason, and the error the number 0, so the line is the fixed text alone; a machine too
    // busy to end the last try in time gives 258 there too.  On macOS it does either from one run to the next.
    [Fact]
    public async Task Run_SqlServerDescriberThatCannotOpen_PrintsSqlsrc224AndNothingOfTheValue()
    {
        _ = _scene.Project.AddSql("Other.sql", "-- dialect: mssql\n-- name: Other\nSELECT 6;\n");
        _scene.Run.Describers.Clear();
        _scene.Run.Describers.Add(new SqlServerDescriber());
        _scene.Run.Environment["SQLSOURCE_CONNECTION_MSSQL"] =
            "Data Source=127.0.0.1,1;Connect Timeout=1;Encrypt=False;Password=" + Secrets.Marker;

        var result = await _scene.DescribeAsync("--database", "mssql", "--log", "run.log");

        ShouldHold(result, "224");
        result.Error.ShouldContain("error SQLSRC224: The database 'mssql' could not be opened\n");
        const string TimedOut = "^    server: Msg 258, Level 20, State 0: the connection to the server timed out$";
        const string Refused = "^    server: SqlClient could not reach the server$";
        const string RefusedOnMacOS = "^    server: (.*: )?SqlClient could not reach the server(: ConnectionRefused)?$";
        var expected = $"{TimedOut}|{Refused}";
        if (OperatingSystem.IsWindows())
        {
            expected = TimedOut;
        }
        else if (OperatingSystem.IsMacOS())
        {
            expected = $"{TimedOut}|{RefusedOnMacOS}";
        }

        ServerLinesOf(result).ShouldHaveSingleItem().ShouldMatch(expected);
        result.Error.ShouldNotContain("    step: ");
        // The run prints each part of the value as "***", so without one the failure held none, its help included.
        result.Error.ShouldNotContain("***");
        result.Out.ShouldNotContain("127.0.0.1");
        result.Error.ShouldNotContain("127.0.0.1");
        var log = await File.ReadAllTextAsync(
            _scene.Run.Folder.PathOf("run.log"),
            TestContext.Current.CancellationToken
        );
        log.ShouldNotContain(Secrets.Marker);
        log.ShouldNotContain("127.0.0.1");
        log.ShouldContain("\"id\":\"SQLSRC224\"");
        log.ShouldNotContain("\"event\":\"mssql.driver\"");
        CaptureJson.Write(_scene.Run.Capture).ShouldNotContain(Secrets.Marker);
        CaptureJson.Write(_scene.Run.Capture).ShouldNotContain("127.0.0.1");
    }

    [Fact]
    public async Task Run_ValueOnTheCommandLineAndEveryErrorWithVerbose_IsNeverSaid()
    {
        AddEveryError();

        var result = await _scene.DescribeAsync(
            "--connection",
            "postgres=" + Secrets.ConnectionWithMarker,
            "--verbose"
        );

        ShouldHold(result, "213,214,216,217,218,221,999");
        result.Out.ShouldContain("sqlsource: database 'postgres' (postgres): connection from --connection\n");
    }

    [Fact]
    public async Task Run_ValueInTheVariableOfTheNameAndEveryError_IsNeverPrinted()
    {
        AddEveryError();
        _scene.Run.Environment["SQLSOURCE_CONNECTION_POSTGRES"] = Secrets.ConnectionWithMarker;
        _scene.Run.Environment["SQLSOURCE_CONNECTION_APP_V2"] = Secrets.ConnectionWithMarker;

        var result = await _scene.DescribeAsync();

        ShouldHold(result, "213,214,216,217,218,221,999");
    }

    [Fact]
    public async Task Run_ValueInTheDotEnvFileAndEveryError_IsNeverPrinted()
    {
        AddEveryError();
        _ = _scene.WriteDotEnv(
            $"SQLSOURCE_CONNECTION_POSTGRES={Secrets.ConnectionWithMarker}\n"
                + $"SQLSOURCE_CONNECTION_APP_V2={Secrets.ConnectionWithMarker}\n"
        );

        var result = await _scene.DescribeAsync("--log", "run.log");

        ShouldHold(result, "213,214,216,217,218,221,999");
        _scene.Describer.Opened.ShouldAllBe(request => request.Connection == Secrets.ConnectionWithMarker);
        (await ReadLogAsync()).ShouldNotContain(Secrets.Marker);
    }

    [Fact]
    public async Task Run_ValueInTheDotEnvFileAndEveryErrorWithVerbose_IsNeverSaid()
    {
        AddEveryError();
        var path = _scene.WriteDotEnv($"SQLSOURCE_CONNECTION_POSTGRES={Secrets.ConnectionWithMarker}\n");

        var result = await _scene.DescribeAsync("--verbose");

        ShouldHold(result, "213,214,216,217,218,221,999");
        result.Out.ShouldContain(
            $"sqlsource: database 'postgres' (postgres): connection from SQLSOURCE_CONNECTION_POSTGRES in {path}\n"
        );
    }

    // A line of the tool's that cannot be read is named by its key and why, and never by any part of its value,
    // whichever part of the line is wrong.
    [Fact]
    public async Task Run_MalformedDotEnvLineThatHoldsTheValue_PrintsNothingOfIt()
    {
        _ = _scene.WriteDotEnv(
            $"SQLSOURCE_CONNECTION_POSTGRES=\"{Secrets.ConnectionWithMarker}\n"
                + $"SQLSOURCE_CONNECTION_BILLING=\"{Secrets.ConnectionWithMarker}\" {Secrets.Marker}\n"
                + $"SQLSOURCE_CONNECTION_REPORTS=\"Host=db;\\q{Secrets.Marker}\"\n"
                + $"SQLSOURCE_CONNECTION-{Secrets.Marker}=Host=db\n"
        );

        var result = await _scene.DescribeAsync("--verbose", "--log", "run.log");

        ShouldHold(result, "286,213");
        (await ReadLogAsync()).ShouldNotContain(Secrets.Marker);
        _scene.Describer.Opened.ShouldBeEmpty();
    }

    private Task<string> ReadLogAsync() =>
        File.ReadAllTextAsync(_scene.Run.Folder.PathOf("run.log"), TestContext.Current.CancellationToken);

    // With several databases the variable with no name is used for none, which is SQLSRC215.
    [Fact]
    public async Task Run_ValueInTheVariableWithNoNameAndEveryError_IsNeverPrinted()
    {
        AddEveryError();
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = Secrets.ConnectionWithMarker;

        var result = await _scene.DescribeAsync();

        ShouldHold(result, "214,215,216,221");
        _scene.Describer.Opened.ShouldBeEmpty();
    }

    [Fact]
    public async Task Run_ValueInTheVariableWithNoNameAndOneDatabase_IsUsedAndNeverPrinted()
    {
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = Secrets.ConnectionWithMarker;
        _scene.Describer.Failures["Bad"] = FakeDescriber.Failure("Bad");

        var result = await _scene.DescribeAsync();

        ShouldHold(result, "217,999");
        _scene.Describer.Opened.ShouldHaveSingleItem().Connection.ShouldBe(Secrets.ConnectionWithMarker);
    }

    // A capture is a file that a user attaches to a report: nothing of a connection is in what a run recorded.
    [Fact]
    public async Task Run_ThroughACapturingExchange_LeavesNothingOfTheValueInTheCapture()
    {
        var result = await _scene.DescribeAsync("--connection", "postgres=" + Secrets.ConnectionWithMarker);

        result.ExitCode.ShouldBe(0);
        _scene.Describer.Opened.ShouldHaveSingleItem().Connection.ShouldBe(Secrets.ConnectionWithMarker);
        _scene.Run.Capture.Calls.Select(call => call.Method).ShouldBe(["open", "describe", "describe"]);
        CaptureJson.Write(_scene.Run.Capture).ShouldNotContain(Secrets.Marker);
    }

    // The value was typed where "name=value" stands.  Its first keyword is taken for a name, which could be the start
    // of a secret, so the help says only that the option was misread, and where.
    [Fact]
    public async Task Run_ConnectionStringGivenWithoutAName_SaysItWasMisreadAndPrintsNothingOfIt()
    {
        var result = await _scene.DescribeAsync("--connection", Secrets.ConnectionWithMarker);

        ShouldHold(result, "213");
        result.Error.ShouldContain(
            "    help: pass --connection postgres=<connection string>, or set SQLSOURCE_CONNECTION_POSTGRES in the "
                + $"environment or in {_scene.DotEnvPath}.  "
                + "The value of --connection at position 3 names no database of this run"
                + ".  The run reads that file alone: --env-file, or SqlSourceEnvFile in a build, names another\n"
        );
        result.Error.ShouldNotContain("Host");
        result.Error.ShouldNotContain("Password");
    }

    // Its first keyword is close to a database of the run, as a misspelt name is, and is printed: nothing after the
    // first "=" is.
    [Fact]
    public async Task Run_ConnectionStringWithoutANameCloseToADatabase_PrintsOnlyItsFirstWord()
    {
        _ = _scene.Project.AddSql("Hosts.sql", "-- name: Hosts\n-- database: hosts\nSELECT 9;\n");

        var result = await _scene.DescribeAsync("--connection", Secrets.ConnectionWithMarker);

        ShouldHold(result, "213");
        result.Error.ShouldContain(
            "    help: pass --connection hosts=<connection string>, or set SQLSOURCE_CONNECTION_HOSTS in the "
                + $"environment or in {_scene.DotEnvPath}.  "
                + "--connection was given for Host, which is no database of this run"
                + ".  The run reads that file alone: --env-file, or SqlSourceEnvFile in a build, names another\n"
        );
        result.Error.ShouldNotContain("Password");
    }

    // The positions are those of the values on the command line, and the names close to a database come first.
    [Fact]
    public async Task Run_ConnectionsGivenForNamesThatAreNoDatabase_AreNamedOrCountedByTheirPositions()
    {
        var result = await _scene.DescribeAsync(
            "--connection",
            "Host=a;Password=" + Secrets.Marker,
            "--connection",
            "postgress=b",
            "--connection",
            "Server=c;Password=" + Secrets.Marker
        );

        ShouldHold(result, "213");
        result.Error.ShouldContain(
            "    help: pass --connection postgres=<connection string>, or set SQLSOURCE_CONNECTION_POSTGRES in the "
                + $"environment or in {_scene.DotEnvPath}.  "
                + "--connection was given for postgress, which is no database of this run.  "
                + "The values of --connection at positions 3 and 7 name no databases of this run"
                + ".  The run reads that file alone: --env-file, or SqlSourceEnvFile in a build, names another\n"
        );
        result.Error.ShouldNotContain("Host");
        result.Error.ShouldNotContain("Server");
    }

    [Theory]
    [InlineData("--connection", Secrets.Marker)]
    [InlineData("--connection=" + Secrets.Marker)]
    [InlineData("--connection:" + Secrets.Marker)]
    [InlineData("--connection", "postgres=a", "--connection", "POSTGRES=" + Secrets.Marker)]
    public async Task Run_ConnectionThatIsWrong_IsAWrongCommandLineThatDoesNotRepeatIt(params string[] args)
    {
        var result = await _scene.DescribeAsync(args);

        result.ExitCode.ShouldBe(1);
        result.Out.ShouldBeEmpty();
        result.Error.ShouldStartWith("sqlsource: ");
        result.Error.ShouldNotContain(Secrets.Marker);
        _scene.Run.Processes.Requests.ShouldBeEmpty();
    }

    // A connection string that the shell split at a space: the rest stands where the path of the unit stands.
    [Fact]
    public async Task Run_ConnectionStringSplitByTheShell_IsAWrongCommandLineThatDoesNotRepeatIt()
    {
        var result = await _scene.DescribeAsync(
            "--connection",
            "postgres=Server=x;User",
            "Id=sa;Password=" + Secrets.Marker
        );

        result.ShouldBe(
            new CliResult(
                1,
                "",
                "sqlsource: the argument at position 4 looks like a part of a connection string; put the value of "
                    + "'--connection' in quotes\n"
            )
        );
        _scene.Run.Processes.Requests.ShouldBeEmpty();
    }

    // The part that is left ends in ".sql", which would make it a file filter that SQLSRC212 prints in full.
    [Fact]
    public async Task Run_ConnectionStringSplitByTheShellWithAPartThatEndsInSql_IsAWrongCommandLineThatDoesNotRepeatIt()
    {
        var result = await _scene.DescribeAsync(
            "--connection",
            "postgres=Server=x;User",
            "Id=sa;Password=" + Secrets.Marker + ".sql"
        );

        result.ShouldBe(
            new CliResult(
                1,
                "",
                "sqlsource: the argument at position 4 looks like a part of a connection string; put the value of "
                    + "'--connection' in quotes\n"
            )
        );
        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
        _scene.Run.Processes.Requests.ShouldBeEmpty();
    }

    // Where a path stands: the unit, a .sql file, and the value of --project.  The error says where, and nothing else,
    // and the log holds the mark in the token's position and nothing of the token.
    [Theory]
    [InlineData("203", new[] { Secrets.ConnectionWithMarker })]
    [InlineData("212", new[] { Secrets.ConnectionWithMarker + ".sql" })]
    [InlineData("207", new[] { "--project", Secrets.ConnectionWithMarker })]
    public async Task Run_ConnectionStringWherePathsStand_IsNeverPrinted(string id, string[] args)
    {
        var result = await _scene.DescribeAsync([.. args, "--log", "run.log"]);

        ShouldHold(result, id);
        result.Error.ShouldContain("The path at position ");
        var logPath = _scene.Run.Folder.PathOf("run.log");
        var log = await File.ReadAllTextAsync(logPath, TestContext.Current.CancellationToken);
        log.ShouldNotContain(Secrets.Marker);
        log.ShouldContain("\"run.start\"");
        LogReader
            .Read(logPath)[0]
            .GetProperty("arguments")
            .EnumerateArray()
            .Select(static item => item.GetString())
            .ShouldBe([
                "describe",
                .. args.Select(static arg => arg.Contains(Secrets.Marker, StringComparison.Ordinal) ? "***" : arg),
                "--log",
                "run.log",
            ]);
    }

    // A password typed alone where a path stands holds neither "=" nor ";".  The error names its position, and the
    // log holds nothing of it; Run_PasswordWhereAPathStandsWithLog_IsTheMarkInTheLog checks that the log holds the mark
    // in its place.
    [Theory]
    [InlineData("203", "The path at position 2", new[] { Secrets.Marker })]
    [InlineData("207", "The path at position 3", new[] { "--project", Secrets.Marker })]
    [InlineData("206", "The project manifest at position 3", new[] { "--manifest", Secrets.Marker })]
    [InlineData("213", "the path at position 3", new[] { "--env-file", Secrets.Marker })]
    public async Task Run_PasswordWherePathsStand_IsNeverPrinted(string id, string named, string[] args)
    {
        var result = await _scene.DescribeAsync([.. args, "--log", "run.log"]);

        ShouldHold(result, id);
        result.Error.ShouldContain(named);
        var log = await File.ReadAllTextAsync(
            _scene.Run.Folder.PathOf("run.log"),
            TestContext.Current.CancellationToken
        );
        log.ShouldNotContain(Secrets.Marker);
        log.ShouldContain("\"run.start\"");
    }

    // The password is the value of --log itself, so there is no log to read.
    [Fact]
    public async Task Run_PasswordWhereTheLogPathStands_IsNeverPrinted()
    {
        var result = await _scene.DescribeAsync("--log", Secrets.Marker + "/run");

        ShouldHold(result, "218");
        result.Error.ShouldContain("The path at position 3");
    }

    // A manifest the system will not read, as one whose name is too long for it: its words quote the path, so the
    // error leaves them out.
    [Fact]
    public async Task Run_ManifestThatReadsAsNoPathAndCannotBeRead_IsSqlsrc206ByItsPositionWithoutTheSystemsWords()
    {
        _scene.Run.ReadTextFile = path =>
            Path.GetFileName(path) == Secrets.Marker
                ? throw new IOException($"The path '{path}' is too long")
                : Hosts.ReadUnderTheTemporaryFolder(path);

        var result = await _scene.DescribeAsync("--manifest", Secrets.Marker);

        ShouldHold(result, "206");
        result.Error.ShouldStartWith(
            "sqlsource : error SQLSRC206: The project manifest at position 3 cannot be read: "
                + "the system would not read it\n"
        );
    }

    [Fact]
    public async Task Run_PasswordWhereAPathStandsWithLog_IsTheMarkInTheLog()
    {
        var result = await _scene.DescribeAsync(Secrets.Marker, "--log", "run.log");

        ShouldHold(result, "203");
        var log = LogReader.Read(_scene.Run.Folder.PathOf("run.log"));
        log[0]
            .GetProperty("arguments")
            .EnumerateArray()
            .Select(static item => item.GetString())
            .ShouldBe(["describe", "***", "--log", "run.log"]);
        (
            await File.ReadAllTextAsync(_scene.Run.Folder.PathOf("run.log"), TestContext.Current.CancellationToken)
        ).ShouldNotContain(Secrets.Marker);
    }

    // A mistyped path from a folder that exists is still of use to the person who typed it.
    [Fact]
    public async Task Run_MistypedPathFromAFolderThatExists_IsNamedInFull()
    {
        var result = await _scene.DescribeAsync("./Typo/App");

        result.ExitCode.ShouldBe(1);
        result.Error.ShouldContain($"'{_scene.Run.Folder.PathOf("Typo/App")}'");
    }

    // Where a path of diagnose stands, the file of --query and the bundle of --scrub, and the name of --query, under
    // --log and SQLSOURCE_LOG.  Nothing of the value is printed, and run.start holds the mark in its place.
    [Theory]
    [InlineData("212", false, "--query", Secrets.ConnectionWithMarker + ".sql:Q", "--out", "r.zip")]
    [InlineData("212", true, "--query", Secrets.ConnectionWithMarker + ".sql:Q", "--out", "r.zip")]
    [InlineData("212", true, "--query=a.sql:" + Secrets.ConnectionWithMarker, "--out", "r.zip")]
    [InlineData("288", true, "--scrub", Secrets.ConnectionWithMarker, "--out", "r.zip")]
    [InlineData("288", true, "--out", "r.zip", "--scrub:" + Secrets.ConnectionWithMarker)]
    public async Task Diagnose_ConnectionStringWherePathsStand_IsNeverPrintedOrLogged(
        string id,
        bool fromVariable,
        params string[] args
    )
    {
        if (fromVariable)
        {
            _scene.Run.Environment["SQLSOURCE_LOG"] = "run.log";
        }

        string[] logOption = fromVariable ? [] : ["--log", "run.log"];
        var result = await _scene.Run.RunAsync(["diagnose", .. args, .. logOption]);

        ShouldHold(result, id);
        var log = await File.ReadAllTextAsync(
            _scene.Run.Folder.PathOf("run.log"),
            TestContext.Current.CancellationToken
        );
        log.ShouldNotContain(Secrets.Marker);
        LogReader
            .Read(_scene.Run.Folder.PathOf("run.log"))[0]
            .GetProperty("arguments")
            .EnumerateArray()
            .Select(static item => item.GetString())
            .ShouldContain(static item => item != null && item.EndsWith("***", StringComparison.Ordinal));
    }

    // The rule for an unknown option: nothing after it is read.
    [Fact]
    public async Task Run_MisspeltConnectionOptionFollowedByTheValue_NamesTheOptionAlone()
    {
        var result = await _scene.DescribeAsync("--conection", "postgres=" + Secrets.ConnectionWithMarker);

        result.ShouldBe(new CliResult(1, "", "sqlsource: unknown option '--conection'\n"));
    }

    // A password typed the way mysql takes one is far from every option, so only its position is printed.
    [Fact]
    public async Task Run_SecretTypedAsAShortOption_IsNamedByItsPosition()
    {
        var result = await _scene.DescribeAsync("-p" + Secrets.Marker);

        result.ShouldBe(new CliResult(1, "", "sqlsource: unknown option at position 2\n"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    public async Task Run_DescriberThatThrowsWithTheValue_PrintsTheMarkInItsPlace(string? debug)
    {
        if (debug is not null)
        {
            _scene.Run.Environment[Cli.DebugVariable] = debug;
        }

        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = Secrets.ConnectionWithMarker;
        _scene.Describer.OpenException = new ArgumentException(
            $"Format of the initialization string: {Secrets.ConnectionWithMarker}"
        );

        var result = await _scene.DescribeAsync();

        result.ExitCode.ShouldBe(1);
        result.Out.ShouldBeEmpty();
        result.Error.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldStartWith(
            "sqlsource : error SQLSRC200: sqlsource failed unexpectedly: System.ArgumentException: Format of the "
                + "initialization string: ***\n"
        );
        result.Error.Contains("    trace: ", StringComparison.Ordinal).ShouldBe(debug is not null);
    }

    [Fact]
    public async Task Run_DescriberThatReturnsTheValue_PrintsTheMarkInEachPlace()
    {
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = Secrets.ConnectionWithMarker;
        _scene.Describer.Server = FakeDescriber.ServerWith($"16.4 ({Secrets.ConnectionWithMarker})");
        _scene.Describer.Failures["Bad"] = FakeDescriber.Failure(
            $"Bad at {Secrets.ConnectionWithMarker}",
            DescribeStep.DescribeColumns,
            $"check {Secrets.ConnectionWithMarker}",
            $"connection to {Secrets.ConnectionWithMarker} was lost"
        );
        // A query that is described would put the server's version, which holds the value, into its entry, and that
        // ends the run.
        _scene.Describer.Failures["Good"] = FakeDescriber.Failure("Good");

        var result = await _scene.DescribeAsync();

        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldStartWith(
            $"{_users}(1,10): error SQLSRC999: The server rejected the query 'Bad at ***'\n"
                + "    query: Bad, database postgres, postgres 16.4 (***), FakeDriver\n"
                + "    step: describe columns\n"
                + "    server: connection to *** was lost\n"
                + "    help: check ***\n"
        );
    }

    // A password that the driver takes from the environment is in no string of the value, so the describer gives it
    // from the host's environment, and the run removes it.
    [Fact]
    public async Task Run_DescribersPasswordFromTheEnvironment_IsTheMarkInAFailure()
    {
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = "Host=db";
        _scene.Run.Environment["FAKE_PASSWORD"] = Secrets.Marker;
        _scene.Describer.SecretsFrom = environment => environment("FAKE_PASSWORD") is { } password ? [password] : [];
        _scene.Describer.Failures["Bad"] = FakeDescriber.Failure(
            "Bad",
            DescribeStep.Explain,
            "check the SQL",
            $"password {Secrets.Marker} failed"
        );
        _scene.Describer.Failures["Good"] = FakeDescriber.Failure("Good");

        var result = await _scene.DescribeAsync();

        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldContain("    server: password *** failed\n");
    }

    // The driver writes the value again in its own order, and an error quotes that text whole.
    [Fact]
    public async Task Run_DescribersRewriteInAFailure_IsTheMark()
    {
        const string Rewrite = "Password=ab cd;Host=db";
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = "Host=db;Password=\"ab cd\"";
        _scene.Describer.Rewrite = Rewrite;
        _scene.Describer.Failures["Bad"] = FakeDescriber.Failure(
            "Bad",
            DescribeStep.Explain,
            "check the SQL",
            $"cannot use '{Rewrite}'"
        );
        _scene.Describer.Failures["Good"] = FakeDescriber.Failure("Good");

        var result = await _scene.DescribeAsync();

        result.Out.ShouldNotContain(Rewrite);
        result.Error.ShouldNotContain(Rewrite);
        result.Error.ShouldContain("    server: cannot use '***'\n");
    }

    // The descriptor of a failure is a describer's text too, when the describer built it from what a server said.
    [Fact]
    public async Task Run_DescriberWhoseFailureHasADescriptorWithTheValue_PrintsTheMarkInEachPlace()
    {
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = Secrets.ConnectionWithMarker;
        _scene.Describer.Failures["Bad"] = FakeDescriber.Failure("Bad") with
        {
            Descriptor = FakeDescriber.RejectedWith(Secrets.ConnectionWithMarker),
        };

        var result = await _scene.DescribeAsync();

        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldStartWith(
            $"{_users}(1,10): error ***: *** rejected the query 'Bad'\n"
                + "    query: Bad, database postgres, postgres 16.4, FakeDriver 1.2.3\n"
                + "    step: describe columns\n"
                + "    help: check the SQL\n"
                + "    see: https://example.test/***\n"
        );
    }

    // A describer cuts what a server said into lines, and a value that holds a line break is then in two of them.
    // The cut drops the kind of break, so the value is found whichever kind it has.
    [Theory]
    [InlineData("Host=db;\nPassword=s3cret-marker")]
    [InlineData("Host=db;\r\nPassword=s3cret-marker")]
    [InlineData("Host=db;\rPassword=s3cret-marker")]
    public async Task Run_DescriberThatReturnsTheValueOverTwoServerLines_PrintsTheMarkOnOne(string value)
    {
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = value;
        _scene.Describer.Failures["Bad"] = FakeDescriber.Failure(
            "Bad",
            "cannot read 'Host=db;",
            "Password=s3cret-marker' as a connection",
            "no session"
        );

        var result = await _scene.DescribeAsync();

        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldStartWith(
            $"{_users}(1,10): error SQLSRC999: The server rejected the query 'Bad'\n"
                + "    query: Bad, database postgres, postgres 16.4, FakeDriver 1.2.3\n"
                + "    step: describe columns\n"
                + "    server: cannot read '***' as a connection\n"
                + "    server: no session\n"
                + "    help: check the SQL\n"
        );
    }

    // A description that holds the value is a bug of the describer: the run ends, and nothing is written, since a
    // sidecar is a file that is committed.
    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    public async Task Run_DescriberThatPutsTheValueInItsDescription_EndsTheRunAndWritesNoSidecar(string? debug)
    {
        if (debug is not null)
        {
            _scene.Run.Environment[Cli.DebugVariable] = debug;
        }

        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = Secrets.ConnectionWithMarker;
        _scene.Describer.Server = FakeDescriber.ServerWith($"16.4 ({Secrets.ConnectionWithMarker})");

        var result = await _scene.DescribeAsync();

        result.ExitCode.ShouldBe(1);
        result.Out.ShouldBeEmpty();
        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldStartWith(
            "sqlsource : error SQLSRC200: sqlsource failed unexpectedly: System.InvalidOperationException: The "
                + "describer put the connection's value in its description of the query 'Bad'.\n"
        );
        File.Exists(SidecarFormat.PathFor(_users)).ShouldBeFalse();
    }

    // A value that the sidecar holds without the describer, as a word of the format, the engine or the name of the
    // database, is no value the describer put there: such a run describes its queries like any other.
    [Theory]
    [InlineData("postgres")]
    [InlineData("resultKind")]
    [InlineData("Good")]
    public async Task Run_ConnectionThatTheSidecarHoldsWithoutTheDescriber_DescribesAndWritesTheSidecar(string value)
    {
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = value;

        var result = await _scene.DescribeAsync();

        result.ShouldBe(new CliResult(0, "postgres (postgres): 2 described, 0 skipped, 0 failed\n", ""));
        File.Exists(SidecarFormat.PathFor(_users)).ShouldBeTrue();
    }

    // A description is searched for the whole value alone: a password that equals a column's name is the catalog's.
    [Fact]
    public async Task Run_PasswordTheDescriberGaveThatIsAColumnsName_DescribesAndWritesTheSidecar()
    {
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = "Host=db;Password=password";
        _scene.Describer.Secrets = ["password"];
        _scene.Describer.Descriptions["Good"] = FakeDescriber.Rows with
        {
            Columns = new EquatableArray<SidecarColumn>([
                new SidecarColumn(0, "password", new OtherEngineType("text"), null, null, null, null, null),
            ]),
        };

        var result = await _scene.DescribeAsync();

        result.ShouldBe(new CliResult(0, "postgres (postgres): 2 described, 0 skipped, 0 failed\n", ""));
        (
            await File.ReadAllTextAsync(SidecarFormat.PathFor(_users), TestContext.Current.CancellationToken)
        ).ShouldContain("\"name\": \"password\"");
    }

    // --check prints what differs, and a text of the describer is among it.  The guard on a description comes first,
    // so the comparison that would print the value is never reached.
    [Fact]
    public async Task Check_DescriberThatPutsTheValueInAColumnOfAQueryThatDiffers_EndsTheRunAndPrintsNothingOfIt()
    {
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = Secrets.ConnectionWithMarker;
        (await _scene.DescribeAsync()).ExitCode.ShouldBe(0);
        _scene.Describer.Descriptions["Good"] = new QueryDescription(
            SidecarResultKind.Rows,
            EquatableArray<DescribedParameter>.Empty,
            new EquatableArray<SidecarColumn>([
                new SidecarColumn(
                    0,
                    Secrets.ConnectionWithMarker,
                    new OtherEngineType("int4"),
                    null,
                    null,
                    null,
                    null,
                    null
                ),
            ]),
            null,
            null,
            null
        );

        var result = await _scene.DescribeAsync("--check");

        result.ExitCode.ShouldBe(1);
        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldStartWith(
            "sqlsource : error SQLSRC200: sqlsource failed unexpectedly: System.InvalidOperationException: The "
                + "describer put the connection's value in its description of the query 'Good'.\n"
        );
        result.Error.ShouldNotContain("SQLSRC219");
    }

    // What is written to a sidecar is not printed, and is the server's own word.
    [Fact]
    public async Task Run_QueriesDescribed_PrintNothingOfTheConnection()
    {
        _scene.Run.Environment["SQLSOURCE_CONNECTION"] = Secrets.ConnectionWithMarker;

        var result = await _scene.DescribeAsync();

        result.ShouldBe(new CliResult(0, "postgres (postgres): 2 described, 0 skipped, 0 failed\n", ""));
        (
            await File.ReadAllTextAsync(SidecarFormat.PathFor(_users), TestContext.Current.CancellationToken)
        ).ShouldNotContain(Secrets.Marker);
    }

    // diagnose describes through a capturing exchange, and writes the capture into a bundle that is sent: nothing of
    // the value is printed, logged, said under --verbose or written into the zip.
    [Fact]
    public async Task Diagnose_ValueOnTheCommandLine_IsNeverPrintedLoggedOrWritten()
    {
        using var scene = new DiagnoseScene();
        _ = scene.AddCase(scene.Case("select-plain"));

        var result = await scene.DiagnoseAsync(
            "--query",
            "Users.sql:GetEverything",
            "--out",
            "raw.zip",
            "--no-obfuscate",
            "--connection",
            "postgres=" + Secrets.ConnectionWithMarker,
            "--verbose",
            "--log",
            "run.log"
        );

        result.ExitCode.ShouldBe(0, result.Error);
        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
        var log = await File.ReadAllTextAsync(scene.PathOf("run.log"), TestContext.Current.CancellationToken);
        log.ShouldNotContain(Secrets.Marker);
        var bundle = WrittenBundles.Read(scene.PathOf("raw.zip"));
        bundle.Capture.ShouldNotContain(Secrets.Marker);
        bundle.Query.ShouldNotContain(Secrets.Marker);
    }

    // A capture that holds the value is a fault of the describer, as an entry that holds it is: the run ends, and no
    // bundle is written.
    [Fact]
    public async Task Diagnose_CaptureThatHoldsTheValue_EndsTheRunAndWritesNoBundle()
    {
        using var scene = new DiagnoseScene();
        var fixture = scene.Case("select-plain");
        _ = scene.AddCase(fixture);
        var capture = JsonNode.Parse(fixture.Capture).ShouldNotBeNull();
        var open = capture["calls"]!.AsArray().First(static call => call!["method"]!.GetValue<string>() == "open")!;
        open["answer"]!["settings"]!.AsArray().Add(new JsonObject { ["name"] = "x_note", ["value"] = Secrets.Marker });
        scene.AnswerWith(CaptureJson.Read(capture.ToJsonString()).Value.ShouldNotBeNull());
        scene.Run.Environment["SQLSOURCE_CONNECTION_POSTGRES"] = Secrets.ConnectionWithMarker;

        var result = await scene.DiagnoseAsync(
            "--query",
            "Users.sql:GetEverything",
            "--out",
            "raw.zip",
            "--no-obfuscate"
        );

        result.ExitCode.ShouldBe(1);
        result.Out.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldNotContain(Secrets.Marker);
        result.Error.ShouldStartWith("sqlsource : error SQLSRC200: ");
        File.Exists(scene.PathOf("raw.zip")).ShouldBeFalse();
    }
}
