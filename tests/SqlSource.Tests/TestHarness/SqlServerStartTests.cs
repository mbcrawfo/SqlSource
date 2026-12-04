using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DotNet.Testcontainers.Containers;
using Shouldly;
using SqlSource.DatabaseTests.TestHarness;
using SqlSource.Repository;
using SqlSource.Testing;
using Xunit;

namespace SqlSource.Tests.TestHarness;

// The start of a SQL Server container and its one retry after the crash of TD-0072, and the save of each crash, over
// fakes: the crash does not happen on a developer's machine, so no container is started here.
public sealed class SqlServerStartTests : IDisposable
{
    private static readonly string ImageName = EngineImage.SqlServer.Default;

    private const string CrashLog =
        $"SQL Server 2025 will run as non-root by default.\n{SqlServerStart.FatalError}\n"
        + "Reason: 0x00000002\n       Crash Id: 1234-abcd\n";

    private readonly List<string> _reports = [];

    // The crash folder is under it and is not created: the code under test creates it.
    private readonly TempFolder _folder = new();

    private string Crashes => _folder.PathOf("crashes");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task StartAsync_FirstStarts_ReturnsItAndReportsNothing()
    {
        var first = new FakeStartingContainer { Image = ImageName };
        var builds = new Builds(first);

        var started = await StartAsync(builds);

        started.ShouldBeSameAs(first);
        builds.Count.ShouldBe(1);
        first.Starts.ShouldBe(1);
        first.Disposals.ShouldBe(0);
        _reports.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartAsync_FirstCrashes_DisposesItAndStartsAnother(bool inStderr)
    {
        var first = Crashed(inStderr ? ("", CrashLog) : (CrashLog, ""));
        var second = new FakeStartingContainer { Image = ImageName };
        var builds = new Builds(first, second);

        var started = await StartAsync(builds);

        started.ShouldBeSameAs(second);
        builds.Count.ShouldBe(2);
        first.Starts.ShouldBe(1);
        first.Disposals.ShouldBe(1);
        second.Starts.ShouldBe(1);
        second.Disposals.ShouldBe(0);
        var report = _reports.ShouldHaveSingleItem();
        report.ShouldContain(SqlServerStart.FatalError);
        report.ShouldStartWith(
            $"The SQL Server container of {ImageName} stopped at its start with sqlservr's fatal error, so the tests "
                + "start a new one, once (TD-0072).  Crash Id: 1234-abcd.  Its console log and the archive of "
                + $"/var/opt/mssql/log, with the dump, are saved in {Path.Combine(Crashes, "1234-abcd")}."
        );
    }

    [Fact]
    public async Task StartAsync_FirstCrashes_SavesItsConsoleAndLogFolderBeforeItIsDisposed()
    {
        var first = Crashed(("out\n", CrashLog));
        first.Archive = [7, 8, 9];
        var builds = new Builds(first, new FakeStartingContainer { Image = ImageName });

        _ = await StartAsync(builds);

        first.ArchivedFolders.ShouldBe(["/var/opt/mssql/log"]);
        first.DisposalsWhenArchived.ShouldBe(0);
        var folder = Path.Combine(Crashes, "1234-abcd");
        var token = TestContext.Current.CancellationToken;
        (await File.ReadAllTextAsync(Path.Combine(folder, SqlServerStart.ConsoleFile), token)).ShouldBe(
            $"stdout:\nout\n\nstderr:\n{CrashLog}"
        );
        (await File.ReadAllBytesAsync(Path.Combine(folder, SqlServerStart.ArchiveFile), token)).ShouldBe([7, 8, 9]);
    }

    // A log with no crash id, or one that is not a guid's characters, names the folder by the container, so that
    // nothing in the log can name a folder outside the crashes' own.
    [Theory]
    [InlineData("Reason: 0x00000002\n")]
    [InlineData("Crash Id: ../../escaped\n")]
    public async Task StartAsync_NoCrashId_NamesTheFolderByTheContainer(string tail)
    {
        var first = Crashed(($"{SqlServerStart.FatalError}\n{tail}", ""));
        var builds = new Builds(first, new FakeStartingContainer { Image = ImageName });

        _ = await StartAsync(builds);

        Directory.GetDirectories(Crashes).ShouldBe([Path.Combine(Crashes, first.Id)]);
        File.Exists(Path.Combine(Crashes, first.Id, SqlServerStart.ArchiveFile)).ShouldBeTrue();
        _reports.ShouldHaveSingleItem().ShouldContain("Crash Id: none in its log.");
    }

    [Fact]
    public async Task StartAsync_SaveFails_ReportsItAndStartsAnother()
    {
        var first = Crashed((CrashLog, ""));
        first.ArchiveFailure = new IOException("No space left on device.");
        var second = new FakeStartingContainer { Image = ImageName };
        var builds = new Builds(first, second);

        var started = await StartAsync(builds);

        started.ShouldBeSameAs(second);
        first.Disposals.ShouldBe(1);
        var folder = Path.Combine(Crashes, "1234-abcd");
        Directory.GetFiles(folder).ShouldBe([Path.Combine(folder, SqlServerStart.ConsoleFile)]);
        var report = _reports.ShouldHaveSingleItem();
        report.ShouldContain(
            $"Its console log is saved in {folder}, but the archive of /var/opt/mssql/log could not be: "
                + "No space left on device."
        );
        report.ShouldContain(SqlServerStart.FatalError);
    }

    [Fact]
    public async Task StartAsync_ConsoleCannotBeSaved_ReportsItAndStartsAnother()
    {
        var token = TestContext.Current.CancellationToken;
        _ = Directory.CreateDirectory(Crashes);
        var notAFolder = Path.Combine(Crashes, "file");
        await File.WriteAllTextAsync(notAFolder, "", token);
        var first = Crashed((CrashLog, ""));
        var second = new FakeStartingContainer { Image = ImageName };
        var builds = new Builds(first, second);

        var started = await SqlServerStart.StartAsync(builds.Next, Report, notAFolder, token);

        started.ShouldBeSameAs(second);
        first.ArchivedFolders.ShouldBeEmpty();
        first.Disposals.ShouldBe(1);
        _reports
            .ShouldHaveSingleItem()
            .ShouldContain(
                "Neither its console log nor the archive of /var/opt/mssql/log could be saved in "
                    + $"{Path.Combine(notAFolder, "1234-abcd")}: "
            );
    }

    // Testcontainers reads the state, then runs its wait, which finds the container gone: its exception says the
    // container stopped while the state it read still says running.
    [Fact]
    public async Task StartAsync_NotRunningWhileStateSaysRunning_DisposesItAndStartsAnother()
    {
        var first = new FakeStartingContainer
        {
            Image = ImageName,
            Failure = new ContainerNotRunningException("id", CrashLog, "", 1, new InvalidOperationException()),
            State = TestcontainersStates.Running,
            Logs = (CrashLog, ""),
        };
        var second = new FakeStartingContainer { Image = ImageName };
        var builds = new Builds(first, second);

        var started = await StartAsync(builds);

        started.ShouldBeSameAs(second);
        builds.Count.ShouldBe(2);
        first.Disposals.ShouldBe(1);
        _ = _reports.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task StartAsync_BothCrash_DisposesBothAndThrows()
    {
        var first = Crashed((CrashLog, ""));
        var second = Crashed((CrashLog.Replace("1234-abcd", "5678-ef90", StringComparison.Ordinal), ""));
        var builds = new Builds(first, second);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(builds));

        thrown.ShouldBeSameAs(second.Failure);
        builds.Count.ShouldBe(2);
        first.Disposals.ShouldBe(1);
        second.Disposals.ShouldBe(1);
        second.DisposalsWhenArchived.ShouldBe(0);
        _reports.Count.ShouldBe(2);
        _reports[1]
            .ShouldStartWith(
                $"The second SQL Server container of {ImageName} stopped at its start with sqlservr's fatal "
                    + "error too, so the tests that need it fail (TD-0072).  Crash Id: 5678-ef90."
            );
        Directory
            .GetDirectories(Crashes)
            .Order(StringComparer.Ordinal)
            .ShouldBe([Path.Combine(Crashes, "1234-abcd"), Path.Combine(Crashes, "5678-ef90")]);
    }

    [Fact]
    public async Task StartAsync_SecondFailsWithoutCrash_ReportsTheFirstAloneAndThrows()
    {
        var first = Crashed((CrashLog, ""));
        var second = new FakeStartingContainer
        {
            Image = ImageName,
            Failure = new TimeoutException("The wait strategy timed out."),
        };
        var builds = new Builds(first, second);

        _ = await Should.ThrowAsync<TimeoutException>(() => StartAsync(builds));

        second.ArchivedFolders.ShouldBeEmpty();
        second.Disposals.ShouldBe(1);
        _ = _reports.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task StartAsync_ExitsWithoutFatalError_DisposesAndThrows()
    {
        var first = Crashed(("ERROR: the server could not bind its port\n", ""));
        var builds = new Builds(first);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(builds));

        thrown.ShouldBeSameAs(first.Failure);
        builds.Count.ShouldBe(1);
        first.Disposals.ShouldBe(1);
        first.ArchivedFolders.ShouldBeEmpty();
        _reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task StartAsync_FailsWhileRunning_DisposesAndThrows()
    {
        var first = new FakeStartingContainer
        {
            Image = ImageName,
            Failure = new TimeoutException("The wait strategy timed out."),
            State = TestcontainersStates.Running,
            Logs = (CrashLog, ""),
        };
        var builds = new Builds(first);

        _ = await Should.ThrowAsync<TimeoutException>(() => StartAsync(builds));

        builds.Count.ShouldBe(1);
        first.LogReads.ShouldBe(0);
        first.ArchivedFolders.ShouldBeEmpty();
        first.Disposals.ShouldBe(1);
        _reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task StartAsync_Cancelled_DisposesAndDoesNotRetry()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var first = Crashed((CrashLog, ""));
        first.Failure = new OperationCanceledException(cancelled.Token);
        var builds = new Builds(first);

        _ = await Should.ThrowAsync<OperationCanceledException>(() =>
            SqlServerStart.StartAsync(builds.Next, Report, Crashes, cancelled.Token)
        );

        builds.Count.ShouldBe(1);
        first.ArchivedFolders.ShouldBeEmpty();
        first.Disposals.ShouldBe(1);
        _reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task StartAsync_LogReadFails_DisposesAndThrows()
    {
        var first = Crashed((CrashLog, ""));
        first.LogFailure = new InvalidOperationException("The log cannot be read.");
        var builds = new Builds(first);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(builds));

        thrown.ShouldBeSameAs(first.LogFailure);
        builds.Count.ShouldBe(1);
        first.Disposals.ShouldBe(1);
        _reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReportAsync_SummaryPath_AppendsAWarning()
    {
        var path = Path.GetTempFileName();
        try
        {
            var token = TestContext.Current.CancellationToken;
            await File.WriteAllTextAsync(path, "before\n", token);

            await SqlServerStart.ReportAsync("one\ntwo", path);

            (await File.ReadAllTextAsync(path, token)).ShouldBe("before\n> [!WARNING]\n> one\n> two\n\n");
        }
        finally
        {
            File.Delete(path);
        }
    }

    // CI uploads the folder that a step's variable names, so a variable the harness does not read keeps nothing.  Each
    // step that starts SQL Server containers names a folder of its own, and the upload after it uploads that folder
    // under a name no other step uses.
    [Theory]
    [InlineData("build.yml", 2)]
    [InlineData("nightly.yml", 4)]
    public void Workflow_SqlServerCrashes_SetsEachStepsFolderAndUploadsIt(string workflow, int uploads)
    {
        const string Folder = "${{ github.workspace }}/artifacts/sqlserver-crashes/";
        // A checkout on Windows may end its lines with CRLF.
        var lines = File.ReadAllText(RepositoryRoot.Path(".github", "workflows", workflow))
            .ReplaceLineEndings("\n")
            .Split('\n');

        var folders = lines
            .Select(line => line.Trim())
            .Where(line => line.StartsWith($"{SqlServerStart.CrashesVariable}:", StringComparison.Ordinal))
            .Select(line => line[(SqlServerStart.CrashesVariable.Length + 1)..].Trim())
            .ToList();
        var steps = UploadsOfCrashes(lines);

        folders.Count.ShouldBe(uploads);
        folders.ShouldBeUnique();
        folders.ShouldAllBe(folder =>
            folder.StartsWith(Folder, StringComparison.Ordinal) && folder.Length > Folder.Length
        );
        steps.Count.ShouldBe(uploads);
        steps.Select(step => step.Path).ShouldBe(folders, ignoreOrder: true);
        steps
            .Select(step => step.Name)
            .ShouldBe([.. steps.Select(step => $"sqlserver-crash-{step.Path[Folder.Length..]}")]);
        StepsOf(lines, $"{SqlServerStart.CrashesVariable}:")
            .ShouldAllBe(
                step => step.Contains("dotnet test", StringComparison.Ordinal),
                "the crash folder belongs on a step that runs the tests"
            );
    }

    // A leg of build.yml's test-database matrix uploads its crashes only when its row sets `crashes: true`, so a leg
    // that runs a SQL Server project without it would lose every dump.
    [Fact]
    public void Workflow_TestDatabaseRowsOfSqlServer_UploadCrashes()
    {
        var lines = File.ReadAllText(RepositoryRoot.Path(".github", "workflows", "build.yml"))
            .ReplaceLineEndings("\n")
            .Split('\n');
        var job = Array.IndexOf(lines, "  test-database:");
        job.ShouldBeGreaterThanOrEqualTo(0, "build.yml should have the job test-database");

        var rows = new List<List<string>>();
        foreach (
            var line in lines
                .Skip(job + 1)
                .TakeWhile(line => line.Length == 0 || line.StartsWith("   ", StringComparison.Ordinal))
        )
        {
            if (line.StartsWith("          - ", StringComparison.Ordinal))
            {
                rows.Add([line]);
            }
            else if (rows.Count > 0 && line.StartsWith("            ", StringComparison.Ordinal))
            {
                rows[^1].Add(line);
            }
        }

        var sqlServerRows = rows.Where(row =>
                row.Any(line => line.Contains("tests/DatabaseTests/SqlServer", StringComparison.Ordinal))
            )
            .ToList();
        sqlServerRows.ShouldNotBeEmpty("test-database should have a row of SQL Server");
        sqlServerRows.ShouldAllBe(row => row.Any(line => line.Trim() == "crashes: true"));
    }

    // The text of each step that holds a line starting with the text: from its `- ` line to the next line of its indent
    // or less.
    private static List<string> StepsOf(string[] lines, string text)
    {
        var steps = new List<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].TrimStart().StartsWith(text, StringComparison.Ordinal))
            {
                continue;
            }

            var start = index;
            while (start > 0 && !lines[start].TrimStart().StartsWith("- ", StringComparison.Ordinal))
            {
                start--;
            }

            var indent = lines[start].Length - lines[start].TrimStart().Length;
            var body = lines
                .Skip(start + 1)
                .TakeWhile(line => line.Trim().Length == 0 || line.Length - line.TrimStart().Length > indent);
            steps.Add(string.Join('\n', body.Prepend(lines[start])));
        }

        return steps;
    }

    // The artifact's name and path of each step whose name starts with `Upload SQL Server crashes`.
    private static List<(string Name, string Path)> UploadsOfCrashes(string[] lines)
    {
        var steps = new List<(string Name, string Path)>();
        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].TrimStart().StartsWith("- name: Upload SQL Server crashes", StringComparison.Ordinal))
            {
                continue;
            }

            var indent = lines[index].Length - lines[index].TrimStart().Length;
            var body = lines
                .Skip(index + 1)
                .TakeWhile(line => line.Trim().Length == 0 || line.Length - line.TrimStart().Length > indent)
                .Select(line => line.Trim())
                .ToList();
            steps.Add((ValueOf(body, "name:"), ValueOf(body, "path:")));
        }

        return steps;
    }

    private static string ValueOf(List<string> body, string key) =>
        body.Single(line => line.StartsWith(key, StringComparison.Ordinal))[key.Length..].Trim();

    [Fact]
    public void CrashFolderOf_Variable_IsItsFullPath() =>
        SqlServerStart.CrashFolderOf("crashes").ShouldBe(Path.GetFullPath("crashes"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void CrashFolderOf_NoVariable_IsInTheTemporaryFolder(string? variable) =>
        SqlServerStart
            .CrashFolderOf(variable)
            .ShouldBe(Path.Combine(Path.GetTempPath(), "sqlsource-sqlserver-crashes"));

    [Fact]
    public async Task ReportAsync_NoSummaryPath_Completes() =>
        await Should.NotThrowAsync(() => SqlServerStart.ReportAsync("one", summaryPath: null));

    private Task<FakeStartingContainer> StartAsync(Builds builds) =>
        SqlServerStart.StartAsync(builds.Next, Report, Crashes, TestContext.Current.CancellationToken);

    private Task Report(string message)
    {
        _reports.Add(message);
        return Task.CompletedTask;
    }

    // A container that stopped before it was ready, with that log.
    private static FakeStartingContainer Crashed((string Stdout, string Stderr) logs) =>
        new()
        {
            Image = ImageName,
            Failure = new InvalidOperationException("The container exited."),
            State = TestcontainersStates.Exited,
            Logs = logs,
        };

    // Hands out the containers in order, one for each build, and fails a build past the last.
    private sealed class Builds(params FakeStartingContainer[] containers)
    {
        public int Count { get; private set; }

        public FakeStartingContainer Next() =>
            Count < containers.Length
                ? containers[Count++]
                : throw new InvalidOperationException("More containers were built than the test expects.");
    }
}
