using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Testing;
using SqlSource.Tool.Projects;
using SqlSource.Tool.Reporting;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Projects;

// How the tool asks MSBuild about a project, with a runner that answers in MSBuild's place.  FixtureProjectTests
// asks the real one.
public sealed class ProjectEvaluatorTests : IDisposable
{
    private static readonly string[] Evaluation =
    [
        "-nologo",
        "-getProperty:SqlSourceImported",
        "-getProperty:TargetFramework",
        "-getProperty:TargetFrameworks",
        "-getProperty:ProjectAssetsFile",
        "-getItem:PackageReference",
    ];

    private readonly TempFolder _folder = new();
    private readonly FakeProcessRunner _runner = new();
    private readonly Dictionary<string, string> _environment = [];
    private readonly string _project;
    private string _temp;
    private int _processors = 4;

    public ProjectEvaluatorTests()
    {
        _project = _folder.WriteFile("App/App.csproj");
        _temp = _folder.CreateFolder("tmp");
    }

    public void Dispose() => _folder.Dispose();

    private Task<System.Collections.Immutable.ImmutableArray<ProjectEvaluation>> EvaluateAsync(
        IReadOnlyList<string> projects,
        string? solution = null,
        CancellationToken? cancellationToken = null,
        string? configuration = null
    ) =>
        ProjectEvaluator.EvaluateAsync(
            Hosts.Create(_folder.Path, _runner, _temp, _processors, _environment),
            projects,
            solution,
            configuration,
            cancellationToken ?? TestContext.Current.CancellationToken
        );

    private async Task<ProjectEvaluation> EvaluateAsync(string? solution = null, string? configuration = null) =>
        (await EvaluateAsync([_project], solution, configuration: configuration)).ShouldHaveSingleItem();

    private string[] Projects(int count) =>
        [.. Enumerable.Range(0, count).Select(index => _folder.WriteFile($"P{index}/P{index}.csproj"))];

    [Fact]
    public async Task Evaluate_ProjectWithOneFramework_EvaluatesItAndRunsTheManifestTarget()
    {
        var evaluation = await EvaluateAsync();

        evaluation.State.ShouldBe(ProjectState.UsesSqlSource);
        evaluation.ProjectPath.ShouldBe(_project);
        evaluation.Manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_project);
        evaluation.Failure.ShouldBeNull();

        _runner.Requests.Count.ShouldBe(2);
        _runner.Requests[0].Arguments.ShouldBe(["msbuild", _project, .. Evaluation]);
        var target = _runner.Requests[1].Arguments;
        target.Length.ShouldBe(5);
        target.Take(4).ShouldBe(["msbuild", _project, "-nologo", "-t:SqlSourceWriteManifest"]);
        target[4].ShouldStartWith("-p:SqlSourceManifestFile=" + Path.Combine(_temp, "sqlsource-"));
        target[4].ShouldEndWith(Path.DirectorySeparatorChar + "0.manifest");
    }

    [Fact]
    public async Task Evaluate_ProjectWithSeveralFrameworks_EvaluatesEachAndWritesEachManifest()
    {
        _runner.Default = new FakeProject { TargetFrameworks = " net8.0 ; net10.0" };

        var evaluation = await EvaluateAsync();

        evaluation.State.ShouldBe(ProjectState.UsesSqlSource);
        evaluation.Manifests.Select(manifest => manifest.TargetFramework).ShouldBe(["net8.0", "net10.0"]);
        _runner.Requests.Count.ShouldBe(5);
        _runner.Requests[0].Arguments.ShouldBe(["msbuild", _project, .. Evaluation]);
        foreach (var (framework, first) in new[] { ("net8.0", 1), ("net10.0", 3) })
        {
            _runner
                .Requests[first]
                .Arguments.ShouldBe(["msbuild", _project, .. Evaluation, "-p:TargetFramework=" + framework]);
            var target = _runner.Requests[first + 1].Arguments;
            target[3].ShouldBe("-t:SqlSourceWriteManifest");
            target[5].ShouldBe("-p:TargetFramework=" + framework);
            target.Length.ShouldBe(6);
        }
    }

    // With no framework, NuGet's condition on TargetFramework keeps the package's props out, so the first
    // evaluation never has the marker.  Each framework's evaluation is the one that says.
    [Fact]
    public async Task Evaluate_SqlSourceForTheSecondFrameworkAlone_WritesThatManifestAlone()
    {
        var assets = _folder.WriteFile("App/obj/project.assets.json");
        var project = new FakeProject { TargetFrameworks = "net8.0;net10.0", ProjectAssetsFile = assets };
        project.ImportedByFramework["net8.0"] = "";
        _runner.Default = project;

        var evaluation = await EvaluateAsync();

        evaluation.State.ShouldBe(ProjectState.UsesSqlSource);
        evaluation.Manifests.ShouldHaveSingleItem().TargetFramework.ShouldBe("net10.0");
        _runner.Requests.Count.ShouldBe(4);
        _runner
            .Requests.Where(request => request.Arguments.Contains("-t:SqlSourceWriteManifest"))
            .ShouldHaveSingleItem()
            .Arguments.ShouldContain("-p:TargetFramework=net10.0");
    }

    [Fact]
    public async Task Evaluate_OneFrameworksTargetFails_FailsTheProjectWithNoManifest()
    {
        var project = new FakeProject { TargetFrameworks = "net8.0;net10.0", Output = "error MSB4057" };
        _runner.Default = project;
        _runner.BeforeAnswer = (request, _) =>
        {
            if (FakeProcessRunner.PropertyOf(request, "TargetFramework") == "net10.0")
            {
                project.TargetExitCode = 1;
            }

            return Task.CompletedTask;
        };

        var evaluation = await EvaluateAsync();

        evaluation.State.ShouldBe(ProjectState.Failed);
        evaluation.Manifests.ShouldBeEmpty();
        evaluation.Failure.ShouldNotBeNull().Descriptor.Id.ShouldBe("SQLSRC205");
    }

    [Fact]
    public async Task Evaluate_NoFrameworkImportsTheReference_IsNotRestored()
    {
        var project = new FakeProject
        {
            TargetFrameworks = "net8.0;net10.0",
            ProjectAssetsFile = _folder.CreateFolder("App/obj") + "/missing.json",
            Imported = "",
        };
        project.PackageReferences.Add("SqlSource");
        _runner.Default = project;

        var evaluation = await EvaluateAsync();

        evaluation.State.ShouldBe(ProjectState.NotRestored);
        evaluation.Manifests.ShouldBeEmpty();
        // The first framework that was not restored settles it: the second is not asked.
        _runner.Requests.Count.ShouldBe(2);
    }

    // A framework added since the last restore has the reference and none of the package, as NuGet's import under a
    // condition on the framework gives, and the project is not restored, first or last: a plan of the other frameworks
    // alone could leave out what only that one needs.
    [Theory]
    [InlineData("net8.0")]
    [InlineData("net10.0")]
    public async Task Evaluate_OneFrameworkNotRestored_IsNotRestoredWithNoManifest(string notRestored)
    {
        var assets = _folder.WriteFile("App/obj/project.assets.json");
        var project = new FakeProject { TargetFrameworks = "net8.0;net10.0", ProjectAssetsFile = assets };
        project.PackageReferences.Add("SqlSource");
        project.ImportedByFramework[notRestored] = "";
        _runner.Default = project;

        var evaluation = await EvaluateAsync();

        evaluation.State.ShouldBe(ProjectState.NotRestored);
        evaluation.Manifests.ShouldBeEmpty();
        evaluation.Failure.ShouldBeNull();
    }

    [Fact]
    public async Task Evaluate_ProjectWithBothKindsOfFramework_KeepsTheOneItHas()
    {
        _runner.Default = new FakeProject
        {
            TargetFramework = "net9.0",
            TargetFrameworks = "net8.0;net9.0",
            KeepsTargetFramework = true,
        };

        _ = await EvaluateAsync();

        _runner.Requests.Count.ShouldBe(2);
        _runner.Requests.ShouldAllBe(request => FakeProcessRunner.PropertyOf(request, "TargetFramework") == null);
    }

    [Fact]
    public async Task Evaluate_ProjectOfASolution_GivesEveryRunWhatABuildOfTheSolutionGives()
    {
        var solution = _folder.WriteFile("Acme, Inc;100%/App.slnx");
        var directory = Path.GetDirectoryName(solution) + Path.DirectorySeparatorChar;
        _runner.Default = new FakeProject { TargetFrameworks = "net8.0;net10.0" };

        var evaluation = await EvaluateAsync(solution);

        evaluation.State.ShouldBe(ProjectState.UsesSqlSource);
        _runner.Requests.Count.ShouldBe(5);
        foreach (var request in _runner.Requests)
        {
            // The fake reads a switch as MSBuild does, and throws at a ; or a , that was not escaped.
            FakeProcessRunner.PropertyOf(request, "SolutionDir").ShouldBe(directory);
            FakeProcessRunner.PropertyOf(request, "SolutionPath").ShouldBe(solution);
            FakeProcessRunner.PropertyOf(request, "SolutionName").ShouldBe("App");
            FakeProcessRunner.PropertyOf(request, "SolutionFileName").ShouldBe("App.slnx");
            FakeProcessRunner.PropertyOf(request, "SolutionExt").ShouldBe(".slnx");
            request
                .Arguments.Single(argument => argument.StartsWith("-p:SolutionDir=", StringComparison.Ordinal))
                .ShouldEndWith("Acme%2C Inc%3B100%25" + Path.DirectorySeparatorChar);
        }
    }

    // What "dotnet build -c" gives: the configuration as a global property of every run, each framework's too, escaped
    // as a path is.
    [Theory]
    [InlineData("Release", "Release")]
    [InlineData("Release;Staging,100%", "Release%3BStaging%2C100%25")]
    public async Task Evaluate_Configuration_IsGivenToEveryRun(string configuration, string written)
    {
        _runner.Default = new FakeProject { TargetFrameworks = "net8.0;net10.0" };

        var evaluation = await EvaluateAsync(configuration: configuration);

        evaluation.State.ShouldBe(ProjectState.UsesSqlSource);
        _runner.Requests.Count.ShouldBe(5);
        foreach (var request in _runner.Requests)
        {
            FakeProcessRunner.PropertyOf(request, "Configuration").ShouldBe(configuration);
            request.Arguments.ShouldContain("-p:Configuration=" + written);
        }
    }

    // Without it the project's own default holds, which a variable of the environment can set.
    [Fact]
    public async Task Evaluate_NoConfiguration_GivesNone()
    {
        _ = await EvaluateAsync();

        _runner.Requests.ShouldAllBe(request => FakeProcessRunner.PropertyOf(request, "Configuration") == null);
    }

    [Fact]
    public async Task Evaluate_ProjectAlone_GivesNoPropertyOfASolution()
    {
        _ = await EvaluateAsync();

        _runner.Requests.ShouldAllBe(request =>
            !request.Arguments.Any(argument => argument.StartsWith("-p:Solution", StringComparison.Ordinal))
        );
    }

    [Fact]
    public async Task Evaluate_TemporaryDirectoryWithCharactersThatMSBuildReads_NamesTheManifestEscaped()
    {
        _temp = _folder.CreateFolder("tmp;a,b%41");

        var evaluation = await EvaluateAsync();

        evaluation.State.ShouldBe(ProjectState.UsesSqlSource);
        _runner.Requests[1].Arguments[4].ShouldContain("tmp%3Ba%2Cb%2541");
        FakeProcessRunner.PropertyOf(_runner.Requests[1], "SqlSourceManifestFile").ShouldStartWith(_temp);
    }

    // Whether a project uses SqlSource: the first that holds, in the order that "evaluating a project" in
    // docs/architecture/tool.md gives.
    [Theory]
    [InlineData("true", "", "", nameof(ProjectState.UsesSqlSource))]
    [InlineData("True", "SqlSource", "missing", nameof(ProjectState.UsesSqlSource))]
    [InlineData("", "SqlSource", "exists", nameof(ProjectState.NotRestored))]
    [InlineData("", "Dapper;sqlsource", "", nameof(ProjectState.NotRestored))]
    [InlineData("false", "Dapper", "", nameof(ProjectState.DoesNotUseSqlSource))]
    [InlineData("", "", "missing", nameof(ProjectState.NotRestored))]
    [InlineData("", "SqlSource.Tool", "missing", nameof(ProjectState.NotRestored))]
    [InlineData("", "Dapper", "exists", nameof(ProjectState.DoesNotUseSqlSource))]
    [InlineData("", "SqlSource.Tool", "exists", nameof(ProjectState.DoesNotUseSqlSource))]
    [InlineData("", "", "relative", nameof(ProjectState.DoesNotUseSqlSource))]
    public async Task Evaluate_Project_IsReadByTheFirstRowOfTheTableThatHolds(
        string imported,
        string references,
        string assets,
        string state
    )
    {
        var expected = Enum.Parse<ProjectState>(state);
        var existing = _folder.WriteFile("App/obj/project.assets.json");
        var project = new FakeProject
        {
            Imported = imported,
            ProjectAssetsFile = assets switch
            {
                "exists" => existing,
                "relative" => "obj/project.assets.json",
                "missing" => _folder.PathOf("App/obj/none/project.assets.json"),
                _ => "",
            },
        };
        project.PackageReferences.AddRange(references.Split(';', StringSplitOptions.RemoveEmptyEntries));
        _runner.Default = project;

        var evaluation = await EvaluateAsync();

        evaluation.State.ShouldBe(expected);
        evaluation.Failure.ShouldBeNull();
        // The manifest target is run for a project that uses SqlSource, and for no other.
        _runner.Requests.Count.ShouldBe(expected == ProjectState.UsesSqlSource ? 2 : 1);
        evaluation.Manifests.IsEmpty.ShouldBe(expected != ProjectState.UsesSqlSource);
    }

    private static void ShouldBeSqlsrc205(ProjectEvaluation evaluation, params (string Label, string Text)[] lines)
    {
        evaluation.State.ShouldBe(ProjectState.Failed);
        evaluation.Manifests.ShouldBeEmpty();
        var failure = evaluation.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC205");
        failure.Path.ShouldBe(evaluation.ProjectPath);
        failure.Position.ShouldBeNull();
        failure.Arguments.ShouldBe([evaluation.ProjectPath]);
        failure.Lines.ShouldBe(lines.Select(line => new ContinuationLine(line.Label, line.Text)));
    }

    [Fact]
    public async Task Evaluate_EvaluationThatFails_IsSqlsrc205WithMSBuildsErrorOutputFirst()
    {
        _runner.Default = new FakeProject
        {
            EvaluationExitCode = 1,
            Error = "App.csproj(3,5): error MSB4019: no such import\r\n\n   \n",
            Output = "\nBuild FAILED.  \n",
        };

        var evaluation = await EvaluateAsync();

        ShouldBeSqlsrc205(
            evaluation,
            ("reason", "dotnet msbuild ended with the exit code 1"),
            ("msbuild", "App.csproj(3,5): error MSB4019: no such import"),
            ("msbuild", "Build FAILED.")
        );
        _runner.Requests.Count.ShouldBe(1);
    }

    // The evaluation of a framework fails as the first does, and no target is run.
    [Fact]
    public async Task Evaluate_ProjectWithSeveralFrameworksWhoseFrameworkEvaluationFails_IsSqlsrc205AndRunsNoTarget()
    {
        var project = new FakeProject
        {
            TargetFrameworks = "net8.0;net10.0",
            Error = "App.csproj(3,5): error MSB4019: no such import",
        };
        _runner.Default = project;
        _runner.BeforeAnswer = (request, _) =>
        {
            if (FakeProcessRunner.PropertyOf(request, "TargetFramework") is not null)
            {
                project.EvaluationExitCode = 1;
            }

            return Task.CompletedTask;
        };

        var evaluation = await EvaluateAsync();

        ShouldBeSqlsrc205(
            evaluation,
            ("reason", "dotnet msbuild ended with the exit code 1"),
            ("msbuild", "App.csproj(3,5): error MSB4019: no such import")
        );
        _runner.Requests.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Evaluate_RunThatPrintsManyLines_ShowsTheFirstTwenty()
    {
        _runner.Default = new FakeProject
        {
            EvaluationExitCode = 1,
            Error = string.Join('\n', Enumerable.Range(1, 15).Select(number => $"error {number}")),
            Output = string.Join('\n', Enumerable.Range(1, 15).Select(number => $"line {number}")),
        };

        var lines = (await EvaluateAsync()).Failure.ShouldNotBeNull().Lines;

        lines.Count.ShouldBe(1 + ProjectEvaluator.MaxOutputLines);
        lines[1].ShouldBe(new ContinuationLine("msbuild", "error 1"));
        lines[15].ShouldBe(new ContinuationLine("msbuild", "error 15"));
        lines[^1].ShouldBe(new ContinuationLine("msbuild", "line 5"));
    }

    [Theory]
    [InlineData("MSBuild version 18.0.0\n")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData( /*lang=json,strict*/
        "{\"Properties\":{\"SqlSourceImported\":\"true\"}}"
    )]
    [InlineData(
        "{\"Properties\":{\"SqlSourceImported\":true,\"TargetFramework\":\"\",\"TargetFrameworks\":\"\","
            + "\"ProjectAssetsFile\":\"\"},\"Items\":{\"PackageReference\":[]}}"
    )]
    [InlineData(
        "{\"Properties\":{\"SqlSourceImported\":\"\",\"TargetFramework\":\"\",\"TargetFrameworks\":\"\","
            + "\"ProjectAssetsFile\":\"\"},\"Items\":{\"PackageReference\":[{\"Version\":\"1.0.0\"}]}}"
    )]
    public async Task Evaluate_OutputThatIsNotTheJsonExpected_IsSqlsrc205(string output)
    {
        _runner.Default = new FakeProject { EvaluationOutput = output };

        var failure = (await EvaluateAsync()).Failure.ShouldNotBeNull();

        failure.Descriptor.Id.ShouldBe("SQLSRC205");
        failure
            .Lines[0]
            .ShouldBe(new ContinuationLine("reason", "dotnet msbuild did not print the JSON of an evaluation"));
        _runner.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Evaluate_ManifestTargetThatFails_IsSqlsrc205WithItsOutput()
    {
        _runner.Default = new FakeProject
        {
            TargetExitCode = 1,
            Output = "App.csproj : error MSB4057: The target \"SqlSourceWriteManifest\" does not exist in the project.",
        };

        var evaluation = await EvaluateAsync();

        ShouldBeSqlsrc205(
            evaluation,
            ("reason", "dotnet msbuild ended with the exit code 1"),
            (
                "msbuild",
                "App.csproj : error MSB4057: The target \"SqlSourceWriteManifest\" does not exist in the project."
            )
        );
    }

    [Fact]
    public async Task Evaluate_ManifestTargetThatWritesNoFile_IsSqlsrc205()
    {
        _runner.Default = new FakeProject { WritesManifest = false, Output = "Build succeeded." };

        var evaluation = await EvaluateAsync();

        ShouldBeSqlsrc205(
            evaluation,
            ("reason", "the target SqlSourceWriteManifest left no file that can be read"),
            ("msbuild", "Build succeeded.")
        );
    }

    [Fact]
    public async Task Evaluate_DotnetThatCannotBeStarted_IsSqlsrc205WithTheReason()
    {
        _runner.Default = new FakeProject { CannotBeStarted = true, Error = "No such file or directory" };

        var evaluation = await EvaluateAsync();

        ShouldBeSqlsrc205(
            evaluation,
            ("reason", "dotnet could not be started"),
            ("msbuild", "No such file or directory")
        );
    }

    // On Windows a program can end with a negative exit code.  It did start.
    [Fact]
    public async Task Evaluate_EvaluationThatEndsWithANegativeExitCode_IsSqlsrc205WithTheExitCode()
    {
        _runner.Default = new FakeProject { EvaluationExitCode = -1, Error = "error MSB1025: an internal failure" };

        var evaluation = await EvaluateAsync();

        ShouldBeSqlsrc205(
            evaluation,
            ("reason", "dotnet msbuild ended with the exit code -1"),
            ("msbuild", "error MSB1025: an internal failure")
        );
    }

    // A solution may list a project that is not on the disk, as after a branch was switched.  Its folder is where
    // MSBuild would be started, so with the folder gone nothing could be started at all.
    [Theory]
    [InlineData("App/Gone.csproj")]
    [InlineData("Gone/Gone.csproj")]
    public async Task Evaluate_ProjectFileThatDoesNotExist_IsSqlsrc205AndStartsNothing(string file)
    {
        var evaluation = (await EvaluateAsync([_folder.PathOf(file)])).ShouldHaveSingleItem();

        ShouldBeSqlsrc205(evaluation, ("reason", "the project file does not exist"));
        _runner.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Evaluate_ManifestThatCannotBeRead_IsSqlsrc206WithTheReason()
    {
        _runner.Default = new FakeProject { Manifest = "SqlSourceManifest=2\nCompile=/work/A.cs\n" };

        var evaluation = await EvaluateAsync();

        evaluation.State.ShouldBe(ProjectState.Failed);
        evaluation.Manifests.ShouldBeEmpty();
        var failure = evaluation.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC206");
        failure.Path.ShouldBe(_project);
        failure.Arguments.ShouldBe([$"of '{_project}'", "it names no project"]);
        failure.Lines.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/opt/dotnet/dotnet", "/opt/dotnet/dotnet")]
    [InlineData("", "dotnet")]
    [InlineData(null, "dotnet")]
    public async Task Evaluate_Project_RunsTheDotnetThatStartedTheToolOrTheOneOnThePath(
        string? hostPath,
        string expected
    )
    {
        if (hostPath is not null)
        {
            _environment["DOTNET_HOST_PATH"] = hostPath;
        }

        _ = await EvaluateAsync();

        _runner.Requests.Count.ShouldBe(2);
        _runner.Requests.ShouldAllBe(request => request.Program == expected);
    }

    [Fact]
    public async Task Evaluate_Project_RunsInTheProjectsFolderWithItsVariables()
    {
        _ = await EvaluateAsync();

        _runner.Requests.Count.ShouldBe(2);
        foreach (var request in _runner.Requests)
        {
            // The project's own global.json picks the SDK.
            request.WorkingDirectory.ShouldBe(Path.GetDirectoryName(_project));
            request
                .SetVariables.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => pair.Key + "=" + pair.Value)
                .ShouldBe(["DOTNET_CLI_FORCE_UTF8_ENCODING=true", "DOTNET_NOLOGO=true"]);
            request.RemovedVariables.ShouldBe(["MSBuildSDKsPath", "MSBuildExtensionsPath", "SQLSOURCE_CONNECTION"]);
            // A connection is for the describer: MSBuild reads the environment for properties, and a project's
            // targets would have it.
            request.RemovedPrefixes.ShouldBe(["SQLSOURCE_CONNECTION_"]);
        }
    }

    [Fact]
    public async Task Evaluate_NoProjects_StartsNothingAndMakesNoFolder()
    {
        // No folder can be made below a file, so a run that tried to make one would throw.
        _temp = Path.Combine(_folder.WriteFile("not-a-folder"), "tmp");

        (await EvaluateAsync([])).ShouldBeEmpty();

        _runner.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Evaluate_SeveralProjects_GivesThemInTheirOrderWhateverEndsFirst()
    {
        var projects = Projects(6);
        _processors = projects.Length;
        var gate = new ProcessGate();
        _runner.BeforeAnswer = gate.PassAsync;

        var run = EvaluateAsync(projects);
        // Each project is asked about twice.  The last project gets both its answers first, and the first project
        // gets its own last.
        var evaluated = await gate.ArrivalsAsync(projects.Length);
        foreach (var project in Enumerable.Reverse(projects))
        {
            gate.Release(evaluated.Single(request => request.Arguments[1] == project));
            gate.Release(await gate.ArrivalAsync());
        }

        var evaluations = await run;

        evaluations.Select(evaluation => evaluation.ProjectPath).ShouldBe(projects);
        evaluations.Select(evaluation => evaluation.Manifests.ShouldHaveSingleItem().ProjectPath).ShouldBe(projects);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(64, ProjectEvaluator.MaxAtOnce)]
    [InlineData(0, 1)]
    public async Task Evaluate_SeveralProjects_AsksAboutAsManyAtOnceAsTheMachineHasProcessorsAndEightAtMost(
        int processors,
        int expected
    )
    {
        _processors = processors;
        var gate = new ProcessGate();
        _runner.BeforeAnswer = gate.PassAsync;
        var projects = Projects(20);

        var run = EvaluateAsync(projects);
        // Each project is asked about twice.  As many requests are held as may run at once, and then one is let go
        // for each that comes, so that number waits to the end.  With a lower limit that many never come, and with
        // a higher one a further request comes while they wait.
        var held = (await gate.ArrivalsAsync(expected)).ToList();
        for (var arrived = expected; arrived < 2 * projects.Length; arrived++)
        {
            // An evaluation before a manifest run: the manifest run of the same project follows it, and what
            // follows a manifest run is the next project, which there may not be.
            var next = held.Find(request => !FakeProcessRunner.IsManifestRun(request)) ?? held[0];
            _ = held.Remove(next);
            gate.Release(next);
            held.Add(await gate.ArrivalAsync());
        }

        gate.Open();
        var evaluations = await run;

        evaluations.ShouldAllBe(evaluation => evaluation.State == ProjectState.UsesSqlSource);
        _runner.MostAtOnce.ShouldBe(expected);
    }

    // Two runs at one time, as from two terminals, or from an editor and a terminal: each has a folder of its own.
    [Fact]
    public async Task Evaluate_TwoRunsAtOnceOnOneProject_DoNotShareAManifestFile()
    {
        var gate = new ProcessGate();
        _runner.BeforeAnswer = gate.PassAsync;

        var runs = Task.WhenAll(EvaluateAsync([_project]), EvaluateAsync([_project]));
        // Each run has asked and neither has an answer, so both have their folders.
        _ = await gate.ArrivalsAsync(2);
        gate.Open();
        var both = await runs;

        both.ShouldAllBe(evaluations => evaluations[0].State == ProjectState.UsesSqlSource);
        _runner
            .Requests.Where(FakeProcessRunner.IsManifestRun)
            .Select(request => FakeProcessRunner.PropertyOf(request, "SqlSourceManifestFile"))
            .Distinct()
            .Count()
            .ShouldBe(2);
        Directory.EnumerateFileSystemEntries(_temp).ShouldBeEmpty();
    }

    [Fact]
    public async Task Evaluate_AfterTheRun_TheTemporaryFolderIsGone()
    {
        _ = await EvaluateAsync();

        Directory.EnumerateFileSystemEntries(_temp).ShouldBeEmpty();
    }

    [Fact]
    public async Task Evaluate_AfterARunThatFailed_TheTemporaryFolderIsGone()
    {
        _runner.Default = new FakeProject { Manifest = "not a manifest" };

        (await EvaluateAsync()).State.ShouldBe(ProjectState.Failed);

        Directory.EnumerateFileSystemEntries(_temp).ShouldBeEmpty();
    }

    [Fact]
    public async Task Evaluate_Cancelled_StartsNoFurtherProcessAndLeavesNoFolder()
    {
        _processors = 1;
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        _runner.BeforeAnswer = async (_, token) =>
        {
            await cancel.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
        };

        _ = await Should.ThrowAsync<OperationCanceledException>(EvaluateAsync(Projects(3), null, cancel.Token));

        _runner.Requests.Count.ShouldBe(1);
        Directory.EnumerateFileSystemEntries(_temp).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("net8.0;net10.0", new[] { "net8.0", "net10.0" })]
    [InlineData(" ; net8.0 ;net10.0", new[] { "net8.0", "net10.0" })]
    [InlineData("net8.0;NET8.0;net10.0;net8.0", new[] { "net8.0", "net10.0" })]
    [InlineData("net10.0", new[] { "net10.0" })]
    [InlineData("", new string[0])]
    [InlineData(" ; ", new string[0])]
    public void Frameworks_List_IsItsEntriesThatAreNotEmptyOrRepeated(string targetFrameworks, string[] expected) =>
        ProjectEvaluator.Frameworks(targetFrameworks).ShouldBe(expected);
}
