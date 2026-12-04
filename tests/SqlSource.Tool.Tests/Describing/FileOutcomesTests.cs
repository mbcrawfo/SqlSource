using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Shouldly;
using SqlSource.Snapshot;
using SqlSource.Testing;
using SqlSource.Testing.Snapshot;
using SqlSource.Tool.Describing;
using SqlSource.Tool.Planning;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing;

// Step 4 of the run: what happens to each file's sidecar, and what the sidecar is to hold.  Nothing is written here.
public sealed class FileOutcomesTests : IDisposable
{
    private static readonly RunFilters OnlyBilling = new([], [new UsageValue(null, "billing", 1)]);

    private readonly TempFolder _folder = new();
    private readonly TestProject _project;

    public FileOutcomesTests()
    {
        _project = Plans.Postgres(_folder);
        _ = _project.AddSql("Users.sql", SqlTexts.UsersAndPlain);
    }

    public void Dispose() => _folder.Dispose();

    // Decides for the plan, and describes what the run would: each such query gets an entry of a newer server.
    private static ImmutableArray<FileWork> Described(
        RunPlan plan,
        bool force = false,
        bool overwriteNewer = false,
        string[]? failing = null
    )
    {
        var files = RunDecisions.Decide(plan, force ? RunMode.Force : RunMode.Describe, overwriteNewer, []);
        foreach (var query in files.SelectMany(file => file.Queries).Where(q => q.State == QueryState.ToDescribe))
        {
            if (failing?.Contains(query.Planned.Query.Name) == true)
            {
                query.State = QueryState.Failed;
                continue;
            }

            query.State = QueryState.Described;
            query.Entry = SidecarFiles.EntryFor(query.Planned) with { ServerVersion = "17.0" };
        }

        return files;
    }

    private static FileOutcome Outcome(
        ImmutableArray<FileWork> files,
        bool mayDelete = true,
        bool overwriteNewer = false
    ) => FileOutcomes.Decide(files, mayDelete, overwriteNewer, SidecarOnDisk.Read)[0];

    [Fact]
    public void Decide_EveryQueryDescribed_WritesATargetOfTheToolsVersionsInTheFilesOrder()
    {
        var plan = Plans.Of(_project);

        var outcome = Outcome(Described(plan));

        outcome.Action.ShouldBe(FileAction.Write);
        outcome.File.ShouldBe(plan.Files[0]);
        outcome.SidecarPath.ShouldBe(SidecarFormat.PathFor(plan.Files[0].Path));
        var target = outcome.Target.ShouldNotBeNull();
        target.FormatVersion.ShouldBe(SidecarFormat.Version);
        target.ToolVersion.ShouldBe(PackageVersion.Prefix);
        target
            .Queries.Select(entry => (entry.Name, entry.ServerVersion))
            .ShouldBe([("GetUser", "17.0"), ("GetInvoice", "17.0")]);
        outcome.Text.ShouldBe(SidecarWriter.Write(target));
    }

    [Fact]
    public void Decide_EveryEntryCurrent_IsUnchanged()
    {
        var plan = Plans.Of(_project);
        _ = SidecarFiles.WriteCurrent(plan.Files[0]);

        Outcome(Described(plan)).Action.ShouldBe(FileAction.Unchanged);
    }

    // What git or an editor did to the file's bytes is no change.
    [Fact]
    public void Decide_SameContentWithAByteOrderMarkAndOtherLineEndings_IsUnchanged()
    {
        var plan = Plans.Of(_project);
        var path = SidecarFiles.WriteCurrent(plan.Files[0]);
        var text = File.ReadAllText(path).Replace("\n", "\r\n", StringComparison.Ordinal);
        File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        Outcome(Described(plan)).Action.ShouldBe(FileAction.Unchanged);
    }

    // An update of the tool alone changes no file: the old file's toolVersion is no reason to write it.
    [Fact]
    public void Decide_NothingDescribedAndSameQueries_IsUnchangedThoughTheTextWouldDiffer()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        _ = SidecarFiles.Write(file, file.Queries.Take(2).Select(SidecarFiles.EntryFor), toolVersion: "0.0.1");

        var outcome = Outcome(Described(plan));

        outcome.Action.ShouldBe(FileAction.Unchanged);
        outcome.HasDescribed.ShouldBeFalse();
        outcome.Target.ShouldNotBeNull().ToolVersion.ShouldBe("0.0.1");
    }

    // Nor is an old file's lack of a revision key.
    [Fact]
    public void Decide_AllEntriesKeptWithoutRevisionKey_IsUnchanged()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        var path = SidecarFiles.WriteCurrent(file);
        var text = File.ReadAllText(path);
        text.ShouldContain("\"describerRevision\"");
        File.WriteAllText(
            path,
            string.Join(
                '\n',
                text.Split('\n').Where(line => !line.Contains("describerRevision", StringComparison.Ordinal))
            )
        );

        Outcome(Described(plan)).Action.ShouldBe(FileAction.Unchanged);
    }

    [Fact]
    public void Decide_NothingDescribedButAnEntryDropped_Writes()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        var gone = SidecarFiles.EntryFor(file.Queries[0]) with { Name = "Gone" };
        _ = SidecarFiles.Write(
            file,
            [.. file.Queries.Take(2).Select(SidecarFiles.EntryFor), gone],
            toolVersion: "0.0.1"
        );

        var outcome = Outcome(Described(plan));

        outcome.Action.ShouldBe(FileAction.Write);
        outcome.Target.ShouldNotBeNull().ToolVersion.ShouldBe(PackageVersion.Prefix);
    }

    [Fact]
    public void Decide_OneDescribed_WritesWithThisToolsVersion()
    {
        var plan = Plans.Of(_project);
        _ = SidecarFiles.Write(plan.Files[0], [SidecarFiles.EntryFor(plan.Files[0].Queries[1])], toolVersion: "0.0.1");

        var outcome = Outcome(Described(plan));

        outcome.Action.ShouldBe(FileAction.Write);
        outcome.Target.ShouldNotBeNull().ToolVersion.ShouldBe(PackageVersion.Prefix);
    }

    [Fact]
    public void Decide_OneQueryDescribedAndOneKept_WritesBoth()
    {
        var plan = Plans.Of(_project);
        _ = SidecarFiles.Write(plan.Files[0], [SidecarFiles.EntryFor(plan.Files[0].Queries[1])]);

        var outcome = Outcome(Described(plan));

        outcome.Action.ShouldBe(FileAction.Write);
        outcome
            .Target.ShouldNotBeNull()
            .Queries.Select(entry => (entry.Name, entry.ServerVersion))
            .ShouldBe([("GetUser", "17.0"), ("GetInvoice", "16.4")]);
    }

    [Fact]
    public void Decide_EntryOfAQueryThatIsGone_IsDroppedAndTheFileIsWritten()
    {
        var plan = Plans.Of(_project);
        var file = plan.Files[0];
        var gone = SidecarFiles.EntryFor(file.Queries[0]) with { Name = "Gone" };
        _ = SidecarFiles.Write(file, [.. file.Queries.Take(2).Select(SidecarFiles.EntryFor), gone]);

        var outcome = Outcome(Described(plan));

        outcome.Action.ShouldBe(FileAction.Write);
        outcome.Target.ShouldNotBeNull().Queries.Select(entry => entry.Name).ShouldBe(["GetUser", "GetInvoice"]);
    }

    [Fact]
    public void Decide_QueryThatFailed_HoldsTheFileBackAndSaysThatOneWasDescribed()
    {
        var outcome = Outcome(Described(Plans.Of(_project), failing: ["GetUser"]));

        outcome.Action.ShouldBe(FileAction.HeldBack);
        outcome.Target.ShouldBeNull();
        outcome.Text.ShouldBeNull();
        outcome.HeldBackBy.ToArray().ShouldBe([new HeldBackQuery("GetUser", Failed: true)]);
        outcome.HasDescribed.ShouldBeTrue();
    }

    [Fact]
    public void Decide_EveryQueryFailed_HoldsTheFileBackAndSaysThatNoneWasDescribed()
    {
        var outcome = Outcome(Described(Plans.Of(_project), failing: ["GetUser", "GetInvoice"]));

        outcome.Action.ShouldBe(FileAction.HeldBack);
        outcome.HeldBackBy.Count.ShouldBe(2);
        outcome.HasDescribed.ShouldBeFalse();
    }

    [Fact]
    public void Decide_QueryThatIsNotInTheRunAndHasNoCurrentEntry_HoldsTheFileBack()
    {
        var outcome = Outcome(Described(Plans.Of(OnlyBilling, _project)), mayDelete: false);

        outcome.Action.ShouldBe(FileAction.HeldBack);
        outcome.HeldBackBy.ToArray().ShouldBe([new HeldBackQuery("GetUser", Failed: false)]);
        outcome.HasDescribed.ShouldBeTrue();
    }

    [Fact]
    public void Decide_QueryThatIsNotInTheRunAndHasACurrentEntry_IsWrittenBesideTheNewOne()
    {
        var all = Plans.Of(_project);
        _ = SidecarFiles.Write(all.Files[0], [SidecarFiles.EntryFor(all.Files[0].Queries[0])]);

        var outcome = Outcome(Described(Plans.Of(OnlyBilling, _project)), mayDelete: false);

        outcome.Action.ShouldBe(FileAction.Write);
        outcome
            .Target.ShouldNotBeNull()
            .Queries.Select(entry => (entry.Name, entry.ServerVersion))
            .ShouldBe([("GetUser", "16.4"), ("GetInvoice", "17.0")]);
    }

    [Fact]
    public void Decide_FileWithNoSelectedQuery_IsNotTouched()
    {
        var project = Plans.Postgres(_folder, "Other");
        _ = project.AddSql("Q.sql", "-- name: A\nSELECT 1;\n");
        var plan = Plans.Of(OnlyBilling, project);
        File.WriteAllText(SidecarFormat.PathFor(plan.Files[0].Path), "anything");

        var outcome = Outcome(Described(plan), mayDelete: false);

        outcome.Action.ShouldBe(FileAction.None);
        outcome.Target.ShouldBeNull();
    }

    // Which run may delete is DescribeRun's to say: one with no filter and no offline database that reported nothing.
    // FilterRunTests and OnlineRunTests hold that.
    [Theory]
    [InlineData(true, true, nameof(FileAction.Delete))]
    [InlineData(false, true, nameof(FileAction.None))]
    [InlineData(true, false, nameof(FileAction.None))]
    public void Decide_FileThatNeedsNoEntry_LosesItsSidecarOnlyInARunThatMayDeleteAndWhenThereIsOne(
        bool mayDelete,
        bool sidecarExists,
        string action
    )
    {
        var project = Plans.Postgres(_folder, "Other");
        var sql = project.AddSql("Plain.sql", "-- name: Plain\n-- output: sql\nSELECT 3;\n");
        if (sidecarExists)
        {
            File.WriteAllText(SidecarFormat.PathFor(sql), "anything");
        }

        Outcome(Described(Plans.Of(project)), mayDelete).Action.ShouldBe(Enum.Parse<FileAction>(action));
    }

    // A sidecar of a higher format version is a newer tool's file, which SQLSRC221 says is left alone.
    [Fact]
    public void Decide_FileThatNeedsNoEntryWithASidecarOfAHigherFormat_IsNotDeleted()
    {
        var project = Plans.Postgres(_folder, "Other");
        var sql = project.AddSql("Plain.sql", "-- name: Plain\n-- output: sql\nSELECT 3;\n");
        File.WriteAllText(SidecarFormat.PathFor(sql), SidecarFiles.Newer);

        var outcome = Outcome(Described(Plans.Of(project)));

        outcome.Action.ShouldBe(FileAction.None);
        outcome.Target.ShouldBeNull();
    }

    // An entry of a higher revision is a newer tool's work, which a run leaves unless it was told to write over it.
    [Theory]
    [InlineData(false, nameof(FileAction.None))]
    [InlineData(true, nameof(FileAction.Delete))]
    public void Decide_FileThatNeedsNoEntryWithASidecarOfANewerEntry_IsDeletedOnlyWithOverwriteNewer(
        bool overwriteNewer,
        string action
    )
    {
        var project = Plans.Postgres(_folder, "Other");
        var sql = project.AddSql("Plain.sql", "-- name: Plain\n-- output: sql\nSELECT 3;\n");
        var plan = Plans.Of(project);
        var entry = TestSidecars.Entry("Gone", describerRevision: DescriberRevisions.Postgres + 1);
        File.WriteAllText(
            SidecarFormat.PathFor(sql),
            SidecarWriter.Write(new Sidecar(SidecarFormat.Version, "9.9.9", new EquatableArray<SidecarEntry>([entry])))
        );

        Outcome(Described(plan), overwriteNewer: overwriteNewer).Action.ShouldBe(Enum.Parse<FileAction>(action));
    }

    // A mysql or mariadb file whose queries are all sql passes no gate, so with the switch off its sidecar's entry
    // named for its engine is one this tool knows no revision of, as before the engines: the sidecar is deleted.  With
    // the switch on the file is its engine's, and an entry of a higher revision than the engine's is a newer tool's.
    [Theory]
    [InlineData("mysql", false, nameof(FileAction.Delete))]
    [InlineData("mysql", true, nameof(FileAction.None))]
    [InlineData("mariadb", false, nameof(FileAction.Delete))]
    [InlineData("mariadb", true, nameof(FileAction.None))]
    public void Decide_FileOfAnUnreleasedEngineThatNeedsNoEntryWithAnEntryOfRevision2_IsDeletedOnlyWithTheSwitchOff(
        string dialect,
        bool unreleased,
        string action
    )
    {
        var project = Plans.Postgres(_folder, "Other");
        project.Settings["dialect"] = dialect;
        project.Unreleased = unreleased;
        var sql = project.AddSql("Plain.sql", "-- name: Plain\n-- output: sql\nSELECT 3;\n");
        var plan = Plans.Of(project);
        var entry = TestSidecars.Entry("Gone", engine: dialect, describerRevision: 2);
        File.WriteAllText(
            SidecarFormat.PathFor(sql),
            SidecarWriter.Write(new Sidecar(SidecarFormat.Version, "9.9.9", new EquatableArray<SidecarEntry>([entry])))
        );

        plan.Files.ShouldHaveSingleItem().State.ShouldBe(PlannedFileState.Ready);
        Outcome(Described(plan)).Action.ShouldBe(Enum.Parse<FileAction>(action));
    }

    // What cannot be opened cannot be told from a newer tool's file: it is left, and the outcome holds the error.
    [Fact]
    public void Decide_FileThatNeedsNoEntryWithASidecarThatCannotBeOpened_IsUnreadableWithTheSystemsReason()
    {
        var project = Plans.Postgres(_folder, "Other");
        var sidecar = SidecarFormat.PathFor(project.AddSql("Plain.sql", "-- name: Plain\n-- output: sql\nSELECT 3;\n"));
        _ = Directory.CreateDirectory(sidecar);
        var reason = SidecarOnDisk.Read(project.PathOf("Plain.sql"), unreleased: false).OpenFailure.ShouldNotBeNull();

        var outcome = Outcome(Described(Plans.Of(project)));

        outcome.Action.ShouldBe(FileAction.Unreadable);
        var failure = outcome.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC218");
        failure.Path.ShouldBe(sidecar);
        failure.Arguments.AsEnumerable().ShouldBe([$"'{sidecar}'", "read", reason]);
    }

    [Fact]
    public void Decide_FileThatNeedsNoEntryWithASidecarThatCannotBeOpened_IsNotLookedAtInARunThatMayNotDelete()
    {
        var project = Plans.Postgres(_folder, "Other");
        _ = Directory.CreateDirectory(
            SidecarFormat.PathFor(project.AddSql("Plain.sql", "-- name: Plain\n-- output: sql\nSELECT 3;\n"))
        );

        var outcome = Outcome(Described(Plans.Of(project)), mayDelete: false);

        outcome.Action.ShouldBe(FileAction.None);
        outcome.Failure.ShouldBeNull();
    }

    [Fact]
    public void Decide_FileThatIsNotReady_IsNotTouched()
    {
        _project.Settings["dialect"] = "ansi";
        var plan = Plans.Of(_project);
        File.WriteAllText(SidecarFormat.PathFor(plan.Files[0].Path), "anything");

        Outcome(Described(plan)).Action.ShouldBe(FileAction.None);
    }
}
