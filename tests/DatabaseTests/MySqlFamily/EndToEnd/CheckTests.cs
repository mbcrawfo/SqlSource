using System.IO;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.DatabaseTests.TestHarness.EndToEnd;
using SqlSource.Parsing;
using SqlSource.Repository;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.EndToEnd;

// The sidecars committed beside the end-to-end queries are what the server answers today: "describe --check" on the
// project, with the real MSBuild and a connection to "app", finds every entry the same as its sidecar's.  It runs on
// the floor image too, so no entry may differ between an engine's images; one that did would declare its parameter's
// type with -- param:.  The count it prints is that of the entries the committed sidecars hold.
[Collection(UsesFamily.Name)]
public sealed class CheckTests(FamilyDatabases databases)
{
    [Fact]
    public async Task Check_Project_EveryEntryIsTheSame()
    {
        var sidecars = Directory.EnumerateFiles(
            Path.Combine(Path.GetDirectoryName(FamilyDatabases.Project)!, "EndToEnd", "Queries"),
            "*.sql.json",
            SearchOption.AllDirectories
        );
        var app = CommittedEntries.Count(sidecars, FamilyDatabases.AppDatabase);
        app.ShouldBeGreaterThan(0);

        // "describe --check" over the real project, on the real MSBuild and the describers of the released tool, as
        // the SQL Server project's CheckTests runs it.  The project's manifest carries the switch of unreleased engines
        // that tests/DatabaseTests/Directory.Build.props turns on, so the run sets no variable.
        using var run = CliRun.Real(RepositoryRoot.WorkingFolder);
        run.ReleasedDescribers = true;
        var result = await run.RunAsync(
            "describe",
            "--check",
            FamilyDatabases.Project,
            "--connection",
            FamilyDatabases.AppDatabase + "=" + databases.ConnectionStringOf(FamilyDatabases.AppDatabase)
        );

        result.ExitCode.ShouldBe(0, result.Error);
        var dialect = SqlDialectName.Canonical(FamilyDatabases.Dialect);
        result.Out.ShouldBe($"{FamilyDatabases.AppDatabase} ({dialect}): {app} same, 0 differ, 0 failed\n");
    }
}
