using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Shouldly;
using SqlSource.Diagnostics;
using SqlSource.Snapshot;
using SqlSource.Testing;
using SqlSource.Tool.Describing;
using SqlSource.Tool.Planning;
using SqlSource.Tool.Reporting;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing;

// Steps 1 and 2 of the run: the sidecars that are there, and what each query needs of the run.
public sealed class RunDecisionsTests : IDisposable
{
    private static readonly RunFilters OnlyBilling = new([], [new UsageValue(null, "billing", 1)]);

    private readonly TempFolder _folder = new();
    private readonly TestProject _project;
    private readonly List<ToolDiagnostic> _errors = [];

    public RunDecisionsTests()
    {
        _project = Plans.Postgres(_folder);
        _ = _project.AddSql("Users.sql", SqlTexts.UsersAndPlain);
    }

    public void Dispose() => _folder.Dispose();

    // The states of the file's queries, in the file's order.
    private QueryState[] States(RunPlan plan, RunMode mode = RunMode.Describe, bool overwriteNewer = false) =>
        [.. RunDecisions.Decide(plan, mode, overwriteNewer, _errors)[0].Queries.Select(query => query.State)];

    [Fact]
    public void Decide_NoSidecar_DescribesWhatNeedsAnEntry()
    {
        States(Plans.Of(_project)).ShouldBe([QueryState.ToDescribe, QueryState.ToDescribe, QueryState.NotNeeded]);

        _errors.ShouldBeEmpty();
    }

    [Fact]
    public void Decide_CurrentEntries_AreSkippedAndKept()
    {
        var plan = Plans.Of(_project);
        _ = SidecarFiles.WriteCurrent(plan.Files[0]);

        var file = RunDecisions.Decide(plan, RunMode.Describe, false, _errors)[0];

        file.Queries.Select(query => query.State)
            .ShouldBe([QueryState.Skipped, QueryState.Skipped, QueryState.NotNeeded]);
        file.Queries[0].Entry.ShouldNotBeNull().Name.ShouldBe("GetUser");
        file.Queries[1].Entry.ShouldNotBeNull().Database.ShouldBe("billing");
        _ = file.OnDisk.ShouldNotBeNull().Sidecar.ShouldNotBeNull();
    }

    [Fact]
    public void Decide_CurrentEntriesUnderForce_AreDescribedAgain()
    {
        var plan = Plans.Of(_project);
        _ = SidecarFiles.WriteCurrent(plan.Files[0]);

        States(plan, RunMode.Force).ShouldBe([QueryState.ToDescribe, QueryState.ToDescribe, QueryState.NotNeeded]);
    }

    [Fact]
    public void Decide_EntryWithAnotherHash_IsDescribed()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        _ = SidecarFiles.Write(
            file,
            [SidecarFiles.EntryFor(file.Queries[0]) with { Hash = "0000" }, SidecarFiles.EntryFor(file.Queries[1])]
        );

        States(plan).ShouldBe([QueryState.ToDescribe, QueryState.Skipped, QueryState.NotNeeded]);
    }

    [Fact]
    public void Decide_EntryOfAnotherDatabase_IsDescribed()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        _ = SidecarFiles.Write(
            file,
            [
                SidecarFiles.EntryFor(file.Queries[0]) with
                {
                    Database = "elsewhere",
                },
                SidecarFiles.EntryFor(file.Queries[1]),
            ]
        );

        States(plan).ShouldBe([QueryState.ToDescribe, QueryState.Skipped, QueryState.NotNeeded]);
    }

    // The name of a database is compared ignoring case, as its connection variable is.
    [Fact]
    public void Decide_EntryWhoseDatabaseDiffersInCase_IsCurrent()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        _ = SidecarFiles.Write(
            file,
            [
                SidecarFiles.EntryFor(file.Queries[0]),
                SidecarFiles.EntryFor(file.Queries[1]) with
                {
                    Database = "BILLING",
                },
            ]
        );

        States(plan).ShouldBe([QueryState.Skipped, QueryState.Skipped, QueryState.NotNeeded]);
    }

    [Fact]
    public void Decide_SidecarOfAnotherToolVersion_IsSkipped()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        _ = SidecarFiles.Write(file, file.Queries.Take(2).Select(SidecarFiles.EntryFor), toolVersion: "0.0.1");

        States(plan).ShouldBe([QueryState.Skipped, QueryState.Skipped, QueryState.NotNeeded]);
        _errors.ShouldBeEmpty();
    }

    // A git merge can put an older describer's entry in a file this tool wrote: the entry's own revision decides.
    [Fact]
    public void Decide_EntryOfAnOlderRevisionInAFileOfThisTool_IsToDescribe()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        _ = SidecarFiles.Write(
            file,
            [
                SidecarFiles.EntryFor(file.Queries[0]) with
                {
                    DescriberRevision = DescriberRevisions.Postgres - 1,
                },
                SidecarFiles.EntryFor(file.Queries[1]),
            ]
        );

        States(plan).ShouldBe([QueryState.ToDescribe, QueryState.Skipped, QueryState.NotNeeded]);
        _errors.ShouldBeEmpty();
    }

    // The file's toolVersion is that of its last write, and decides nothing.
    [Fact]
    public void Decide_EntryOfThisToolInAFileOfAnotherTool_IsSkipped()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        File.WriteAllText(
            SidecarFormat.PathFor(file.Path),
            SidecarWriter.Write(
                new Sidecar(
                    SidecarFormat.Version,
                    "0.0.1",
                    new EquatableArray<SidecarEntry>([.. file.Queries.Take(2).Select(SidecarFiles.EntryFor)])
                )
            )
        );

        States(plan).ShouldBe([QueryState.Skipped, QueryState.Skipped, QueryState.NotNeeded]);
        _errors.ShouldBeEmpty();
    }

    // The tool's version is informational, so a build with a suffix wrote a current entry.
    [Fact]
    public void Decide_EntryVersionWithSuffix_IsSkipped()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        _ = SidecarFiles.Write(
            file,
            [
                SidecarFiles.EntryFor(file.Queries[0]),
                SidecarFiles.EntryFor(file.Queries[1]) with
                {
                    ToolVersion = PackageVersion.Prefix + "-dev",
                },
            ]
        );

        States(plan).ShouldBe([QueryState.Skipped, QueryState.Skipped, QueryState.NotNeeded]);
    }

    [Fact]
    public void Decide_SidecarOfALowerFormatVersion_IsAbsent()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        _ = SidecarFiles.Write(file, file.Queries.Take(2).Select(SidecarFiles.EntryFor), formatVersion: 0);

        States(plan).ShouldBe([QueryState.ToDescribe, QueryState.ToDescribe, QueryState.NotNeeded]);
        _errors.ShouldBeEmpty();
    }

    // The usual cause is a merge conflict, and "describe" is the fix.
    [Fact]
    public void Decide_SidecarThatCannotBeParsed_IsAbsent()
    {
        var plan = Plans.Of(_project);
        File.WriteAllText(SidecarFormat.PathFor(plan.Files[0].Path), "<<<<<<< HEAD\n{");

        var file = RunDecisions.Decide(plan, RunMode.Describe, false, _errors)[0];

        file.Queries.Select(query => query.State)
            .ShouldBe([QueryState.ToDescribe, QueryState.ToDescribe, QueryState.NotNeeded]);
        file.OnDisk.ShouldNotBeNull().Text.ShouldBe("<<<<<<< HEAD\n{");
        _errors.ShouldBeEmpty();
    }

    [Fact]
    public void Decide_SidecarPathThatIsADirectory_IsAbsentAndNothingThrows()
    {
        var plan = Plans.Of(_project);
        _ = Directory.CreateDirectory(SidecarFormat.PathFor(plan.Files[0].Path));

        var file = RunDecisions.Decide(plan, RunMode.Describe, false, _errors)[0];

        file.Queries[0].State.ShouldBe(QueryState.ToDescribe);
        file.OnDisk.ShouldNotBeNull().Text.ShouldBeNull();
        _errors.ShouldBeEmpty();
    }

    [Fact]
    public void Decide_SidecarOfAHigherFormatVersion_IsSqlsrc221AndItsSelectedQueriesFail()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        var path = SidecarFiles.Write(
            file,
            file.Queries.Take(2).Select(SidecarFiles.EntryFor),
            formatVersion: SidecarFormat.Version + 1
        );

        States(plan, RunMode.Force).ShouldBe([QueryState.Failed, QueryState.Failed, QueryState.NotNeeded]);

        _errors
            .ShouldHaveSingleItem()
            .ShouldBe(
                ToolDiagnostic
                    .ForFile(
                        ToolDiagnostics.SidecarOfNewerTool,
                        path,
                        $"it has format {SidecarFormat.Version + 1}, and this tool writes format "
                            + SidecarFormat.Version
                    )
                    .WithLines(NewerHelp)
            );
    }

    private static readonly ContinuationLine[] NewerHelp =
    [
        new("help", "update the SqlSource.Tool package"),
        new("help", "or run 'dotnet sqlsource describe --overwrite-newer' to write it with this tool"),
    ];

    private static string WriteWithANewerEntry(RunPlan plan)
    {
        var file = plan.Files[0];
        return SidecarFiles.Write(
            file,
            [
                SidecarFiles.EntryFor(file.Queries[0]) with
                {
                    DescriberRevision = DescriberRevisions.Postgres + 1,
                    ToolVersion = "9.9.9",
                },
                SidecarFiles.EntryFor(file.Queries[1]),
            ]
        );
    }

    [Fact]
    public void Decide_SidecarWithNewerEntry_Reports221AndFailsItsSelectedQueries()
    {
        var plan = Plans.Of(_project);
        var path = WriteWithANewerEntry(plan);

        States(plan).ShouldBe([QueryState.Failed, QueryState.Failed, QueryState.NotNeeded]);

        _errors
            .ShouldHaveSingleItem()
            .ShouldBe(
                ToolDiagnostic
                    .ForFile(
                        ToolDiagnostics.SidecarOfNewerTool,
                        path,
                        "the entry of 'GetUser' was described by sqlsource 9.9.9, which describes postgres queries "
                            + "differently"
                    )
                    .WithLines(NewerHelp)
            );
    }

    // A pin for the unit that releases MySQL: an entry named for an engine this version does not know has no
    // revision to be newer than, so it is neither SQLSRC221 nor current.
    [Fact]
    public void Decide_EntryOfAnEngineThisVersionDoesNotKnow_IsNoSqlsrc221AndIsDescribedAgain()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        _ = SidecarFiles.Write(
            file,
            [
                SidecarFiles.EntryFor(file.Queries[0]) with
                {
                    Engine = "mysql",
                    DescriberRevision = 2,
                },
                SidecarFiles.EntryFor(file.Queries[1]),
            ]
        );

        States(plan).ShouldBe([QueryState.ToDescribe, QueryState.Skipped, QueryState.NotNeeded]);

        _errors.ShouldBeEmpty();
    }

    // With the switch on, a mysql or mariadb file at models passed the plan's gate, so its own entry is asked its
    // engine's revision: one of revision 1 is current and kept, and one of revision 2 is a newer tool's, SQLSRC221.
    [Theory]
    [InlineData("mysql", 1)]
    [InlineData("mysql", 2)]
    [InlineData("mariadb", 1)]
    [InlineData("mariadb", 2)]
    public void Decide_OwnEntryOfAnUnreleasedEngineWithTheSwitchOn_IsAskedItsEnginesRevision(
        string dialect,
        int revision
    )
    {
        var project = Plans.Postgres(_folder, "Dark");
        project.Settings["dialect"] = dialect;
        project.Unreleased = true;
        _ = project.AddSql("One.sql", "-- name: One\nSELECT 1;\n");
        var plan = Plans.Of(project);
        var file = plan.Files.ShouldHaveSingleItem();
        file.State.ShouldBe(PlannedFileState.Ready);
        _ = SidecarFiles.Write(
            file,
            [SidecarFiles.EntryFor(file.Queries[0]) with { Engine = dialect, DescriberRevision = revision }]
        );

        States(plan).ShouldBe([revision == 1 ? QueryState.Skipped : QueryState.Failed]);

        _errors.Select(error => error.Descriptor.Id).ShouldBe(revision == 1 ? [] : ["SQLSRC221"]);
    }

    [Fact]
    public void Decide_SidecarWithNewerEntryUnderOverwriteNewer_DescribesItAgain()
    {
        var plan = Plans.Of(_project);
        _ = WriteWithANewerEntry(plan);

        States(plan, overwriteNewer: true).ShouldBe([QueryState.ToDescribe, QueryState.Skipped, QueryState.NotNeeded]);

        _errors.ShouldBeEmpty();
    }

    [Fact]
    public void Decide_NewerFormatUnderOverwriteNewer_ReportsNothing()
    {
        var plan = Plans.Of(_project);
        _ = SidecarFiles.Write(plan.Files[0], [], formatVersion: SidecarFormat.Version + 1);

        States(plan, overwriteNewer: true)
            .ShouldBe([QueryState.ToDescribe, QueryState.ToDescribe, QueryState.NotNeeded]);

        _errors.ShouldBeEmpty();
    }

    [Fact]
    public void Decide_SidecarWithNewerEntryUnderCheck_ReportsNothing()
    {
        var plan = Plans.Of(_project);
        _ = WriteWithANewerEntry(plan);

        States(plan, RunMode.Check).ShouldBe([QueryState.ToDescribe, QueryState.ToDescribe, QueryState.NotNeeded]);

        _errors.ShouldBeEmpty();
    }

    // "--check" writes nothing, so a sidecar of a newer tool is no error for it: it is a difference, and the queries
    // of its file are described as any other.
    [Fact]
    public void Decide_SidecarOfAHigherFormatVersionUnderCheck_IsNoErrorAndItsQueriesAreDescribed()
    {
        var plan = Plans.Of(_project);
        _ = SidecarFiles.Write(plan.Files[0], [], formatVersion: SidecarFormat.Version + 1);

        var file = RunDecisions.Decide(plan, RunMode.Check, false, _errors)[0];

        _errors.ShouldBeEmpty();
        file.Queries.Where(query => query.Planned.NeedsEntry)
            .ShouldAllBe(query => query.State == QueryState.ToDescribe);
    }

    [Fact]
    public void Decide_QueryWithAProblemOfThePlan_FailsEvenUnderForce()
    {
        _ = _project.AddSql("Tokens.sql", "-- name: Find\nSELECT 1 {{where}};\n");
        var plan = Plans.Of(_project);

        var tokens = RunDecisions
            .Decide(plan, RunMode.Force, false, _errors)
            .Single(file => file.File.Path.EndsWith("Tokens.sql", StringComparison.Ordinal));

        tokens.Queries.ShouldHaveSingleItem().State.ShouldBe(QueryState.Failed);
    }

    // The plan reported SQLSRC209 for the file.  Its queries fail, and its sidecar is not read.
    [Fact]
    public void Decide_FileThatIsNotReady_FailsItsQueriesAndReadsNoSidecar()
    {
        _project.Settings["dialect"] = "ansi";
        var plan = Plans.Of(_project);
        plan.Files[0].State.ShouldBe(PlannedFileState.NotDescribable);
        _ = SidecarFiles.Write(plan.Files[0], [], formatVersion: SidecarFormat.Version + 1);

        var file = RunDecisions.Decide(plan, RunMode.Describe, false, _errors)[0];

        file.Queries.Select(query => query.State)
            .ShouldBe([QueryState.Failed, QueryState.Failed, QueryState.NotNeeded]);
        file.OnDisk.ShouldBeNull();
        _errors.ShouldBeEmpty();
    }

    [Fact]
    public void Decide_QueryThatIsNotSelected_IsKeptWhenCurrentAndLeftOutOtherwise()
    {
        var all = Plans.Of(_project);
        _ = SidecarFiles.Write(all.Files[0], [SidecarFiles.EntryFor(all.Files[0].Queries[0])]);

        States(Plans.Of(OnlyBilling, _project))
            .ShouldBe([QueryState.Skipped, QueryState.ToDescribe, QueryState.NotNeeded]);

        File.Delete(SidecarFormat.PathFor(all.Files[0].Path));
        States(Plans.Of(OnlyBilling, _project))
            .ShouldBe([QueryState.LeftOut, QueryState.ToDescribe, QueryState.NotNeeded]);
    }

    // "--force" describes what is selected, and nothing else.
    [Fact]
    public void Decide_QueryThatIsNotSelectedUnderForce_IsStillKept()
    {
        var all = Plans.Of(_project);
        _ = SidecarFiles.WriteCurrent(all.Files[0]);

        States(Plans.Of(OnlyBilling, _project), RunMode.Force)
            .ShouldBe([QueryState.Skipped, QueryState.ToDescribe, QueryState.NotNeeded]);
    }

    // A filter narrows what a run reads as well as what it changes.
    [Fact]
    public void Decide_FileWithNoSelectedQuery_IsNotRead()
    {
        _ = _project.AddSql("Other.sql", "-- name: Other\nSELECT 4;\n");
        var all = Plans.Of(_project);
        var other = all.Files.Single(file => file.Path.EndsWith("Other.sql", StringComparison.Ordinal));
        _ = SidecarFiles.Write(other, [], formatVersion: 2);

        var file = RunDecisions
            .Decide(Plans.Of(OnlyBilling, _project), RunMode.Describe, false, _errors)
            .Single(work => work.File.Path == other.Path);

        file.OnDisk.ShouldBeNull();
        file.Queries.ShouldHaveSingleItem().State.ShouldBe(QueryState.LeftOut);
        _errors.ShouldBeEmpty();
    }

    [Fact]
    public void SelectedDatabases_Filter_GivesTheDatabasesOfSelectedQueriesInThePlansOrder()
    {
        RunDecisions
            .SelectedDatabases(Plans.Of(_project))
            .Select(database => database.Name)
            .ShouldBe(["postgres", "billing"]);
        RunDecisions
            .SelectedDatabases(Plans.Of(OnlyBilling, _project))
            .Select(database => database.Name)
            .ShouldBe(["billing"]);
    }

    // "ansi" has only the query of a file that cannot be described (SQLSRC209), and "reports" only one with a token
    // that has no default (SQLSRC210).
    [Fact]
    public void DescribableDatabases_DatabaseWhoseEveryQueryThePlanFailed_IsLeftOut()
    {
        _ = _project.AddSql("Old.sql", "-- dialect: ansi\n-- name: Old\nSELECT 1;\n");
        _ = _project.AddSql("Tokens.sql", "-- name: Find\n-- database: reports\nSELECT 1 {{where}};\n");
        var plan = Plans.Of(_project);

        RunDecisions
            .SelectedDatabases(plan)
            .Select(database => database.Name)
            .ShouldBe(["ansi", "reports", "postgres", "billing"], ignoreOrder: true);
        RunDecisions.DescribableDatabases(plan).Select(database => database.Name).ShouldBe(["postgres", "billing"]);
    }

    [Fact]
    public void DescribableDatabases_Filter_GivesOnlyTheDatabasesOfSelectedQueries() =>
        RunDecisions
            .DescribableDatabases(Plans.Of(OnlyBilling, _project))
            .Select(database => database.Name)
            .ShouldBe(["billing"]);
}
