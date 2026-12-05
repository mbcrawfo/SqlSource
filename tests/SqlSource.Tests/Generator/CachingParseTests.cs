// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using SqlSource.Generation;
using SqlSource.Generation.Exceptions;
using SqlSource.Testing.Generator;
using Xunit;
using static SqlSource.Testing.Generator.CachingScene;
using static SqlSource.Testing.Generator.StepReasons;
using OutputKind = SqlSource.Settings.OutputKind;

namespace SqlSource.Tests.Generator;

// The caching of the read and parse of the .sql files: what an edit to a .sql file or to C#, or a file added, makes
// the generator read and emit again.
public sealed class CachingParseTests
{
    private readonly CachingScene _scene = new();

    [Fact]
    public void Run_SqlFileEdited_ParsesOnlyThatFileAndEmitsOnlyTheTypeThatUsesIt()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);

        var edited = new InMemoryAdditionalText(_scene.Users.Path, "-- name: GetUser\nSELECT 1, 2;\n");
        var result = Run(driver.ReplaceAdditionalText(_scene.Users, edited), compilation);

        // Only the edited file was read: the other one, and the claimed paths, are the inputs the read had.
        _scene.ShouldHaveReadOnly(result, _scene.Users, IncrementalStepRunReason.Cached);
        AllReasons(result, TrackingNames.ClaimedPaths).ShouldBe([IncrementalStepRunReason.Cached]);
        Reasons<TypeOutput>(result, TrackingNames.TypeOutput, output => output.HintName)
            .ShouldBe(
                new Dictionary<string, IncrementalStepRunReason>
                {
                    ["App.Users.UserQueries.g.cs"] = IncrementalStepRunReason.Modified,
                    ["App.Orders.OrderQueries.g.cs"] = IncrementalStepRunReason.Cached,
                },
                ignoreOrder: true
            );
        AllReasons(result, TrackingNames.TypeFiles).ShouldAllBeCached();
        AllReasons(result, TrackingNames.CaseCollisions).ShouldBe([IncrementalStepRunReason.Cached]);
        result
            .GeneratedTrees.Single(tree => tree.FilePath.EndsWith("UserQueries.g.cs", StringComparison.Ordinal))
            .ToString()
            .ShouldContain("SELECT 1, 2;");
    }

    // The switch for the engines not yet released comes from the options, which an edit to a .sql file leaves alone.
    [Fact]
    public void Run_SqlFileEdited_TakesTheUnreleasedEnginesFromThePreviousRun()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);

        var edited = new InMemoryAdditionalText(_scene.Users.Path, "-- name: GetUser\nSELECT 1, 2;\n");
        var result = Run(driver.ReplaceAdditionalText(_scene.Users, edited), compilation);

        AllReasons(result, TrackingNames.UnreleasedEngines).ShouldBe([IncrementalStepRunReason.Cached]);
    }

    [Fact]
    public void Run_SqlFileEditedWithoutChangingItsQueries_EmitsNothingAgain()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);

        var edited = new InMemoryAdditionalText(_scene.Users.Path, "-- name: GetUser\nSELECT 1; -- a new comment\n");
        var result = Run(driver.ReplaceAdditionalText(_scene.Users, edited), compilation);

        // The file was parsed again and gave an equal value, so nothing after the parse ran.
        AllReasons(result, TrackingNames.ParsedFile).ShouldAllBeCached();
        AllReasons(result, TrackingNames.TypeOutput).ShouldAllBeCached();
        OutputReasons(result).ShouldAllBeCached();
    }

    [Fact]
    public void Run_MethodBodyEdited_TakesEveryStepFromThePreviousRun()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);

        var result = Run(driver, WithMethodBodyEdited(compilation));

        // The run saw the new compilation: the framework check ran again and gave the same answer.  The declaration
        // was read again too, and gave an equal value, so nothing after it ran.
        AllReasons(result, TrackingNames.SupportedFramework).ShouldBe([IncrementalStepRunReason.Unchanged]);
        AllReasons(result, TrackingNames.NpgsqlProbe).ShouldBe([IncrementalStepRunReason.Unchanged]);
        AllReasons(result, TrackingNames.SqlClientProbe).ShouldBe([IncrementalStepRunReason.Unchanged]);
        AllReasons(result, TrackingNames.MySqlConnectorProbe).ShouldBe([IncrementalStepRunReason.Unchanged]);
        AllReasons(result, TrackingNames.ReferencedDrivers).ShouldBe([IncrementalStepRunReason.Cached]);
        AllReasons(result, TrackingNames.ExceptionProbe).ShouldBe([IncrementalStepRunReason.Unchanged]);
        AllReasons(result, TrackingNames.ResolvedTypes).ShouldBe([IncrementalStepRunReason.Unchanged]);
        AllReasons(result, TrackingNames.CompilePaths).ShouldBe([IncrementalStepRunReason.Unchanged]);
        // The project's settings file, which gives the output, is the one settings file, and is not read again.
        AllReasons(result, TrackingNames.SettingsFile).ShouldBe([IncrementalStepRunReason.Cached]);
        string[] steps =
        [
            TrackingNames.SettingsFiles,
            TrackingNames.TargetTypes,
            TrackingNames.SqlPaths,
            TrackingNames.ReachedSettingsFiles,
            TrackingNames.CaseCollisions,
            TrackingNames.UnsupportedLanguageVersion,
            TrackingNames.TypeFiles,
            TrackingNames.ClaimedPaths,
            TrackingNames.FileParseInput,
            TrackingNames.FileClaim,
            TrackingNames.ParsedFile,
            TrackingNames.ParsedFiles,
            TrackingNames.FileLevel,
            TrackingNames.FileLevels,
            TrackingNames.TypeQueries,
            TrackingNames.TypeOutput,
            TrackingNames.SidecarInput,
            TrackingNames.SidecarFile,
            TrackingNames.Sidecars,
            TrackingNames.TypeNeeds,
            TrackingNames.FileNeeds,
            TrackingNames.SidecarCheckInput,
            TrackingNames.SidecarCheck,
            TrackingNames.UsesPostgresEntries,
            TrackingNames.UsesSqlServerEntries,
            TrackingNames.MappedTypeNames,
            TrackingNames.FileTypesInput,
            TrackingNames.FileTypes,
        ];
        foreach (var step in steps)
        {
            AllReasons(result, step).ShouldAllBe(reason => reason == IncrementalStepRunReason.Cached, step);
        }

        OutputReasons(result).ShouldAllBeCached();
    }

    // A friend gives the project its exceptions, so the probe holds the friend's name.  On a new compilation it runs
    // again, and its record, equal by value, stops there.
    [Fact]
    public void Run_MethodBodyEditedWithAFriendsExceptions_LeavesTheExceptionProbeUnchanged()
    {
        var friend = GeneratorHarness.CreateReference(
            OutputKind.Sql,
            "Friend",
            "[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"TestAssembly\")]\n"
                + "public class InFriend { }\n"
        );
        var compilation = GeneratorHarness.CreateCompilation(Sources, references: [friend]);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);

        var result = Run(driver, WithMethodBodyEdited(compilation));

        var (probe, reason) = Outputs(result, TrackingNames.ExceptionProbe).ShouldHaveSingleItem();
        reason.ShouldBe(IncrementalStepRunReason.Unchanged);
        probe.ShouldBe(new ExceptionProbe(ExceptionOrigin.Referenced, new(["Friend"])));
        OutputReasons(result).ShouldAllBeCached();
    }

    // The declaration has a new member, so the names that a nested class of its queries cannot take changed.  The
    // nested class is known only once the files are parsed, so the type's later steps run again, and the other type's
    // do not.  The member takes no name of the type's, so its file comes out equal and no output is written again.
    [Fact]
    public void Run_MemberAdded_RunsTheLaterStepsOfThatTypeAlone()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);

        var result = Run(
            driver,
            compilation.ReplaceSyntaxTree(
                compilation.SyntaxTrees.Single(tree => tree.FilePath == UsersSourcePath),
                CSharpSyntaxTree.ParseText(
                    UsersSource.Replace("{\n", "{\n    private static int _count;\n", StringComparison.Ordinal),
                    GeneratorHarness.ParseOptions,
                    UsersSourcePath,
                    cancellationToken: TestContext.Current.CancellationToken
                )
            )
        );

        Reasons<TargetType>(result, TrackingNames.TargetTypes, type => type.Name)
            .ShouldBe(
                new Dictionary<string, IncrementalStepRunReason>
                {
                    ["UserQueries"] = IncrementalStepRunReason.Modified,
                    ["OrderQueries"] = IncrementalStepRunReason.Cached,
                },
                ignoreOrder: true
            );
        Reasons<TypeFiles>(result, TrackingNames.TypeFiles, files => files.Type.Name)
            .ShouldBe(
                new Dictionary<string, IncrementalStepRunReason>
                {
                    ["UserQueries"] = IncrementalStepRunReason.Modified,
                    ["OrderQueries"] = IncrementalStepRunReason.Cached,
                },
                ignoreOrder: true
            );
        TypeReasons(result)
            .ShouldBe(
                new Dictionary<string, IncrementalStepRunReason>
                {
                    ["App.Users.UserQueries.g.cs"] = IncrementalStepRunReason.Unchanged,
                    ["App.Orders.OrderQueries.g.cs"] = IncrementalStepRunReason.Cached,
                },
                ignoreOrder: true
            );
        OutputReasons(result).ShouldAllBeCached();
    }

    // A project that references Npgsql and needs entries of postgres: the probe runs on the new compilation, gives an
    // equal value, and nothing after it runs again.
    [Fact]
    public void Run_CSharpEdit_RunsTheProbeAndNothingAfterIt()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources, references: [NpgsqlReferences.Npgsql10]);
        var driver = _scene.FirstRunWithSidecars(compilation);
        var before = Outputs(driver.GetRunResult(), TrackingNames.NpgsqlProbe).ShouldHaveSingleItem().Value;
        (
            (bool)Outputs(driver.GetRunResult(), TrackingNames.UsesPostgresEntries).ShouldHaveSingleItem().Value
        ).ShouldBeTrue();

        var result = Run(driver, WithMethodBodyEdited(compilation));

        var (probe, reason) = Outputs(result, TrackingNames.NpgsqlProbe).ShouldHaveSingleItem();
        reason.ShouldBe(IncrementalStepRunReason.Unchanged);
        probe.ShouldBe(before);
        AllReasons(result, TrackingNames.UsesPostgresEntries)
            .ShouldHaveSingleItem()
            .ShouldBeOneOf(IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged);
        OutputReasons(result).ShouldAllBeCached();
    }

    // A project that references SqlClient and needs entries of mssql: the probe runs on the new compilation, gives an
    // equal value, and nothing after it runs again.  No query needs an entry of postgres.
    [Fact]
    public void Run_CSharpEdit_RunsTheProbeOfSqlClientAndNothingAfterIt()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources, references: [SqlClientReferences.SqlClient7]);
        var driver = _scene.FirstRunWithSqlServerSidecars(compilation);
        var before = Outputs(driver.GetRunResult(), TrackingNames.SqlClientProbe).ShouldHaveSingleItem().Value;
        (
            (bool)Outputs(driver.GetRunResult(), TrackingNames.UsesSqlServerEntries).ShouldHaveSingleItem().Value
        ).ShouldBeTrue();
        (
            (bool)Outputs(driver.GetRunResult(), TrackingNames.UsesPostgresEntries).ShouldHaveSingleItem().Value
        ).ShouldBeFalse();

        var result = Run(driver, WithMethodBodyEdited(compilation));

        var (probe, reason) = Outputs(result, TrackingNames.SqlClientProbe).ShouldHaveSingleItem();
        reason.ShouldBe(IncrementalStepRunReason.Unchanged);
        probe.ShouldBe(before);
        AllReasons(result, TrackingNames.UsesSqlServerEntries)
            .ShouldHaveSingleItem()
            .ShouldBeOneOf(IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged);
        OutputReasons(result).ShouldAllBeCached();
    }

    [Fact]
    public void Run_SqlFileAddedThatNoTypeClaims_ReadsNoFileAndEmitsNothingAgain()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);

        var result = Run(
            driver.AddAdditionalTexts([new InMemoryAdditionalText("/app/Migrations/001_init.sql", "SELECT 'x;\n")]),
            compilation
        );

        AllReasons(result, TrackingNames.SqlPaths).ShouldBe([IncrementalStepRunReason.Modified]);
        AllReasons(result, TrackingNames.TypeFiles).ShouldAllBe(IncrementalStepRunReason.Unchanged);

        // The files that were read before were not read again: each is the input it was, and so are the claimed
        // paths.  The new file is not listed, here or under ParsedFile: the read gives nothing for a file that no type
        // claims, and the driver tracks a step only when something it gave reaches an output.
        ParseInputs(result)
            .ShouldBe(
                new Dictionary<string, IncrementalStepRunReason>
                {
                    [_scene.Users.Path] = IncrementalStepRunReason.Cached,
                    [_scene.Orders.Path] = IncrementalStepRunReason.Cached,
                },
                ignoreOrder: true
            );
        AllReasons(result, TrackingNames.ClaimedPaths).ShouldBe([IncrementalStepRunReason.Cached]);
        Reasons<ParsedSqlFile>(result, TrackingNames.ParsedFile, file => file.FileName)
            .Keys.ShouldBe(["Users.sql", "Orders.sql"], ignoreOrder: true);
        AllReasons(result, TrackingNames.ParsedFile).ShouldAllBeCached();
        AllReasons(result, TrackingNames.TypeOutput).ShouldAllBeCached();
        result.Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void Run_SqlFileAddedWhosePathDiffersOnlyByCase_ReportsItAndEmitsNothingAgain()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);

        var result = Run(
            driver.AddAdditionalTexts([new InMemoryAdditionalText("/app/Users/users.sql", "SELECT 3;\n")]),
            compilation
        );

        // The type keeps the file it had, so nothing about it is worked out again.
        AllReasons(result, TrackingNames.CaseCollisions).ShouldBe([IncrementalStepRunReason.Modified]);
        AllReasons(result, TrackingNames.SqlPaths).ShouldBe([IncrementalStepRunReason.Unchanged]);
        AllReasons(result, TrackingNames.TypeFiles).ShouldAllBeCached();
        AllReasons(result, TrackingNames.TypeOutput).ShouldAllBeCached();
        result.Diagnostics.ShouldHaveSingleItem().Id.ShouldBe("SQLSRC013");
    }

    [Fact]
    public void Run_SqlFileAddedToATypesFolder_EmitsOnlyThatTypeAgain()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);

        var result = Run(
            driver.AddAdditionalTexts([new InMemoryAdditionalText("/app/Orders/Count.sql", "SELECT 3;\n")]),
            compilation
        );

        Reasons<TypeOutput>(result, TrackingNames.TypeOutput, output => output.HintName)
            .ShouldBe(
                new Dictionary<string, IncrementalStepRunReason>
                {
                    ["App.Users.UserQueries.g.cs"] = IncrementalStepRunReason.Cached,
                    ["App.Orders.OrderQueries.g.cs"] = IncrementalStepRunReason.Modified,
                },
                ignoreOrder: true
            );
        Reasons<ParsedSqlFile>(result, TrackingNames.ParsedFile, file => file.FileName)["Users.sql"]
            .ShouldBe(IncrementalStepRunReason.Cached);
    }

    // A file added to a folder a type claims changes the claimed paths.  Every file's claim is worked out again, and
    // only the added file's is new, so it alone is read.
    [Fact]
    public void Run_SqlFileAddedToAClaimedFolder_ReadsOnlyThatFile()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);
        var count = new InMemoryAdditionalText("/app/Orders/Count.sql", "SELECT 3;\n");

        var result = Run(driver.AddAdditionalTexts([count]), compilation);

        AllReasons(result, TrackingNames.ClaimedPaths).ShouldBe([IncrementalStepRunReason.Modified]);
        Claims(result)
            .ShouldBe(
                new Dictionary<string, IncrementalStepRunReason>
                {
                    [_scene.Users.Path] = IncrementalStepRunReason.Unchanged,
                    [_scene.Orders.Path] = IncrementalStepRunReason.Unchanged,
                    [count.Path] = IncrementalStepRunReason.New,
                },
                ignoreOrder: true
            );
        Reasons<ParsedSqlFile>(result, TrackingNames.ParsedFile, file => file.FileName)
            .ShouldBe(
                new Dictionary<string, IncrementalStepRunReason>
                {
                    ["Users.sql"] = IncrementalStepRunReason.Cached,
                    ["Orders.sql"] = IncrementalStepRunReason.Cached,
                    ["Count.sql"] = IncrementalStepRunReason.New,
                },
                ignoreOrder: true
            );
    }

    // UserQueries comes to claim Orders.sql in place of its folder, so Users.sql leaves the claimed paths.  Its claim
    // alone changes, and it is no longer read.  Orders.sql stays claimed, so its claim is equal and it is not read
    // again.
    [Fact]
    public void Run_SqlFileLeavesTheClaimedPaths_ReadsNoOtherFile()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources);
        var driver = _scene.FirstRun(OutputKind.Sql, compilation);

        var result = Run(driver, WithArgumentsOnUserQueries(compilation, "Source = \"../Orders/Orders.sql\""));

        AllReasons(result, TrackingNames.ClaimedPaths).ShouldBe([IncrementalStepRunReason.Modified]);
        Claims(result)
            .ShouldBe(
                new Dictionary<string, IncrementalStepRunReason>
                {
                    [_scene.Users.Path] = IncrementalStepRunReason.Modified,
                    [_scene.Orders.Path] = IncrementalStepRunReason.Unchanged,
                },
                ignoreOrder: true
            );
        Reasons<ParsedSqlFile>(result, TrackingNames.ParsedFile, file => file.FileName)
            .ShouldBe(
                new Dictionary<string, IncrementalStepRunReason>
                {
                    ["Users.sql"] = IncrementalStepRunReason.Removed,
                    ["Orders.sql"] = IncrementalStepRunReason.Cached,
                },
                ignoreOrder: true
            );
        result.Diagnostics.ShouldBeEmpty();
    }
}
