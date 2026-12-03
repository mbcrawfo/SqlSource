using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.CommandLine;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Testing;
using SqlSource.Tool.Processes;
using SqlSource.Tool.Projects;
using SqlSource.Tool.Reporting;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Projects;

// Which projects a run is on, and what it says of the ones it cannot read, with a runner that answers in MSBuild's
// place.
public sealed class RunProjectsTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeProcessRunner _runner = new();
    private readonly StringWriter _error = new(CultureInfo.InvariantCulture) { NewLine = "\n" };
    private readonly string _solution;
    private readonly string _a;
    private readonly string _b;
    private readonly string _c;

    public RunProjectsTests()
    {
        _a = _folder.WriteFile("A/A.csproj");
        _b = _folder.WriteFile("B/B.csproj");
        _c = _folder.WriteFile("C/C.csproj");
        // Not in the order of their paths, and with a project of another language.
        _solution = _folder.WriteFile(
            "App.slnx",
            """
            <Solution>
                <Project Path="C/C.csproj" />
                <Project Path="A/A.csproj" />
                <Project Path="F/F.fsproj" />
                <Project Path="B/B.csproj" />
            </Solution>
            """
        );
    }

    public void Dispose()
    {
        _folder.Dispose();
        _error.Dispose();
    }

    private static readonly Option<string[]> ProjectOption = new("--project");

    // As the values of --project come from the command line: each follows the option, from position 3.
    private Task<ImmutableArray<ProjectManifest>> FindAsync(RunUnit unit, params string[] named) =>
        FindValuesAsync(
            unit,
            [
                .. named.Select(
                    (text, index) =>
                        new UsageValue(ProjectOption, text, 3 + (2 * index))
                        {
                            MayBePrintedAsPath = !PathToken.HoldsConnectionText(text),
                        }
                ),
            ]
        );

    private async Task<ImmutableArray<ProjectManifest>> FindValuesAsync(RunUnit unit, params UsageValue[] named) =>
        (await FindProjectsAsync(unit, named)).Manifests;

    private Task<FoundProjects> FindProjectsAsync(RunUnit unit, params UsageValue[] named) =>
        FindProjectsAsync(unit, readsOthers: false, named);

    private Task<FoundProjects> FindProjectsAsync(RunUnit unit, bool readsOthers, params UsageValue[] named) =>
        RunProjects.FindAsync(
            unit,
            named,
            configuration: null,
            new RunContext(
                Hosts.Create(_folder.Path, _runner, _folder.CreateFolder("tmp")),
                new Reporter(_error),
                TestContext.Current.CancellationToken
            ),
            readsOthers
        );

    // As every run of describe asks, --check and a watch included: the projects that --project leaves out are read too.
    private Task<FoundProjects> FindWithOthersAsync(params string[] named) =>
        FindProjectsAsync(
            new RunUnit(RunUnitKind.Solution, _solution),
            readsOthers: true,
            [
                .. named.Select(
                    (text, index) => new UsageValue(ProjectOption, text, 3 + (2 * index)) { MayBePrintedAsPath = true }
                ),
            ]
        );

    private Task<ImmutableArray<ProjectManifest>> FindInSolutionAsync(params string[] named) =>
        FindAsync(new RunUnit(RunUnitKind.Solution, _solution), named);

    private Task<ImmutableArray<ProjectManifest>> FindInProjectAsync(params string[] named) =>
        FindAsync(new RunUnit(RunUnitKind.Project, _a), named);

    // The projects MSBuild was asked about, each once, in the order of the first question.
    private IEnumerable<string> Asked() => _runner.Requests.Select(request => request.Arguments[1]).Distinct();

    private FakeProject DoesNotUse(string project)
    {
        var assets = Path.Combine(Path.GetDirectoryName(project)!, "obj", "project.assets.json");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(assets)!);
        File.WriteAllText(assets, "{}");
        return _runner.Projects[project] = new FakeProject { Imported = "", ProjectAssetsFile = assets };
    }

    private FakeProject NotRestored(string project) =>
        _runner.Projects[project] = new FakeProject
        {
            Imported = "",
            ProjectAssetsFile = Path.Combine(Path.GetDirectoryName(project)!, "obj", "project.assets.json"),
        };

    private static string Sqlsrc204(string project) =>
        $"{project} : error SQLSRC204: '{project}' does not use SqlSource\n"
        + "    help: add the SqlSource package to the project\n"
        + Expected.See("SQLSRC204");

    private static string Sqlsrc220(string project) =>
        $"{project} : error SQLSRC220: '{project}' has not been restored, or not since the SqlSource package was "
        + "added to it\n"
        + "    help: run 'dotnet restore'\n"
        + Expected.See("SQLSRC220");

    private string Sqlsrc207(string path, string? unit = null) =>
        $"sqlsource : error SQLSRC207: '{path}' is not a project of '{unit ?? _solution}'\n"
        + Expected.See("SQLSRC207");

    private string Sqlsrc207ByPosition(int position) =>
        $"sqlsource : error SQLSRC207: The path at position {position} is not a project of '{_solution}'\n"
        + Expected.See("SQLSRC207");

    [Fact]
    public async Task Find_ProjectThatUsesSqlSource_GivesItsManifest()
    {
        var manifests = await FindInProjectAsync();

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_a);
        _error.ToString().ShouldBeEmpty();
        // A project alone is given nothing of a solution.
        _runner.Requests.ShouldAllBe(request => FakeProcessRunner.PropertyOf(request, "SolutionDir") == null);
    }

    // The assets file of each project that MSBuild names one for, full, whether the project uses SqlSource or not and
    // whether it was restored or not, in the order of the projects: a watch watches where each restore writes.
    [Fact]
    public async Task Find_ProjectsWithAnAssetsFile_GiveEachFull()
    {
        _runner.Projects[_a] = new FakeProject { ProjectAssetsFile = "../artifacts/obj/A/project.assets.json" };
        _ = NotRestored(_b);

        var found = await FindProjectsAsync(new RunUnit(RunUnitKind.Solution, _solution));

        found.AssetsFiles.ShouldBe([
            (_a, _folder.PathOf("artifacts/obj/A/project.assets.json")),
            (_b, Path.Combine(Path.GetDirectoryName(_b)!, "obj", "project.assets.json")),
        ]);
    }

    [Fact]
    public async Task Find_ProjectThatDoesNotUseSqlSource_IsSqlsrc204()
    {
        _ = DoesNotUse(_a);

        (await FindInProjectAsync()).ShouldBeEmpty();

        _error.ToString().ShouldBe(Sqlsrc204(_a));
    }

    [Fact]
    public async Task Find_ProjectThatWasNotRestored_IsSqlsrc220()
    {
        _ = NotRestored(_a);

        (await FindInProjectAsync()).ShouldBeEmpty();

        _error.ToString().ShouldBe(Sqlsrc220(_a));
    }

    [Fact]
    public async Task Find_Solution_GivesTheManifestsOfItsCSharpProjectsInOrdinalOrder()
    {
        var manifests = await FindInSolutionAsync();

        manifests.Select(manifest => manifest.ProjectPath).ShouldBe([_a, _b, _c]);
        _error.ToString().ShouldBeEmpty();
        Asked().ShouldBe([_a, _b, _c], ignoreOrder: true);
        _runner.Requests.ShouldAllBe(request => FakeProcessRunner.PropertyOf(request, "SolutionPath") == _solution);
    }

    [Fact]
    public async Task Find_SolutionWithAProjectThatDoesNotUseSqlSource_LeavesItOutAndSaysNothing()
    {
        _ = DoesNotUse(_b);

        var manifests = await FindInSolutionAsync();

        manifests.Select(manifest => manifest.ProjectPath).ShouldBe([_a, _c]);
        _error.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task Find_SolutionWhereNoProjectUsesSqlSource_GivesNoneAndSaysNothing()
    {
        _ = DoesNotUse(_a);
        _ = DoesNotUse(_b);
        _ = DoesNotUse(_c);

        (await FindInSolutionAsync()).ShouldBeEmpty();

        _error.ToString().ShouldBeEmpty();
    }

    // A fresh checkout: nothing was restored, so no project has the package's props.  The run must not pass.
    [Fact]
    public async Task Find_SolutionWithAProjectThatWasNotRestored_IsSqlsrc220AndReadsTheRest()
    {
        _ = NotRestored(_b);

        var manifests = await FindInSolutionAsync();

        manifests.Select(manifest => manifest.ProjectPath).ShouldBe([_a, _c]);
        _error.ToString().ShouldBe(Sqlsrc220(_b));
    }

    [Fact]
    public async Task Find_SolutionWithProjectsThatFail_ReportsThemInTheOrderOfTheProjects()
    {
        _runner.Projects[_a] = new FakeProject { EvaluationExitCode = 1, Error = "error of A" };
        _runner.Projects[_c] = new FakeProject { Manifest = "SqlSourceManifest=7\n" };
        var gate = new ProcessGate();
        _runner.BeforeAnswer = gate.PassAsync;

        var find = FindInSolutionAsync();
        // A is answered last: its one request waits while B and C are asked about twice each.
        ProcessRequest? ofA = null;
        for (var arrived = 0; arrived < 5; arrived++)
        {
            var request = await gate.ArrivalAsync();
            if (request.Arguments[1] == _a)
            {
                ofA = request;
            }
            else
            {
                gate.Release(request);
            }
        }

        gate.Release(ofA.ShouldNotBeNull());
        var manifests = await find;

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_b);
        var errors = _error.ToString();
        errors.ShouldStartWith(
            $"{_a} : error SQLSRC205: MSBuild could not evaluate '{_a}'\n"
                + "    reason: dotnet msbuild ended with the exit code 1\n"
                + "    msbuild: error of A\n"
                + Expected.See("SQLSRC205")
                + $"{_c} : error SQLSRC206: The project manifest of '{_c}' cannot be read: it has version '7'"
        );
        errors.ShouldEndWith(Expected.See("SQLSRC206"));
    }

    [Fact]
    public async Task Find_SolutionWithAProjectThatIsNotOnTheDisk_IsSqlsrc205AndReadsTheRest()
    {
        Directory.Delete(Path.GetDirectoryName(_b)!, recursive: true);

        var manifests = await FindInSolutionAsync();

        manifests.Select(manifest => manifest.ProjectPath).ShouldBe([_a, _c]);
        _error
            .ToString()
            .ShouldBe(
                $"{_b} : error SQLSRC205: MSBuild could not evaluate '{_b}'\n"
                    + "    reason: the project file does not exist\n"
                    + Expected.See("SQLSRC205")
            );
        Asked().ShouldBe([_a, _c], ignoreOrder: true);
    }

    // As diagnose asks, which writes no sidecar.
    [Fact]
    public async Task Find_OneProjectNamed_IsTheOnlyOneAskedAbout()
    {
        var manifests = await FindInSolutionAsync(_b);

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_b);
        Asked().ShouldBe([_b]);
        _error.ToString().ShouldBeEmpty();
    }

    // describe reads the others for what they need of the files they share with it, and says nothing of them.
    [Fact]
    public async Task Find_OneProjectNamedReadingTheOthers_GivesTheirManifestsApart()
    {
        var found = await FindWithOthersAsync(_b);

        found.Projects.ShouldBe([_b]);
        found.Manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_b);
        found.Others.Select(manifest => manifest.ProjectPath).ShouldBe([_a, _c]);
        Asked().ShouldBe([_a, _b, _c], ignoreOrder: true);
        _error.ToString().ShouldBeEmpty();
    }

    // A project left out may not build: it is no project of the run, so it stops nothing.
    [Fact]
    public async Task Find_OneProjectNamedReadingTheOthers_SaysNothingOfAnOtherThatCannotBeRead()
    {
        _ = NotRestored(_a);
        _ = DoesNotUse(_c);

        var found = await FindWithOthersAsync(_b);

        found.Manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_b);
        found.Others.ShouldBeEmpty();
        _error.ToString().ShouldBeEmpty();
    }

    // A run that --project leaves with no project has no file for the others to share.
    [Fact]
    public async Task Find_NoProjectNamedOfTheSolutionReadingTheOthers_AsksAboutNone()
    {
        var typo = Path.Combine(_folder.Path, "Typo.csproj");

        var found = await FindWithOthersAsync(typo);

        found.Manifests.ShouldBeEmpty();
        found.Others.ShouldBeEmpty();
        _runner.Requests.ShouldBeEmpty();
        _error.ToString().ShouldBe(Sqlsrc207(typo));
    }

    [Fact]
    public async Task Find_SolutionReadingTheOthersWithNoProjectNamed_HasNoOthers()
    {
        var found = await FindWithOthersAsync();

        found.Manifests.Select(manifest => manifest.ProjectPath).ShouldBe([_a, _b, _c]);
        found.Others.ShouldBeEmpty();
    }

    [Fact]
    public async Task Find_TwoProjectsNamed_AreGivenInTheOrderOfTheSolution()
    {
        // A relative path is resolved against the working directory, and a path is compared ignoring case.
        var manifests = await FindInSolutionAsync(Path.Combine("C", "C.csproj"), _a.ToUpperInvariant());

        manifests.Select(manifest => manifest.ProjectPath).ShouldBe([_a, _c]);
        Asked().ShouldBe([_a, _c], ignoreOrder: true);
        _error.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task Find_ProjectNamedTwice_IsAskedAboutOnce()
    {
        var manifests = await FindInSolutionAsync(_b, Path.Combine("B", "B.csproj"), _b);

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_b);
        _runner.Requests.Count.ShouldBe(2);
    }

    // A shell's $PWD keeps the spelling of a link to the working directory, which the system gives as the real folder.
    [Fact]
    public async Task Find_ProjectNamedThroughALinkToTheWorkingDirectory_IsThatProject()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), SymbolicLinks.SkipReason);
        _ = Directory.CreateSymbolicLink(_folder.PathOf("Link"), _folder.Path);

        var manifests = await FindInSolutionAsync(_folder.PathOf("Link/B/B.csproj"));

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_b);
        Asked().ShouldBe([_b]);
        _error.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task Find_ProjectNamedThroughALinkToAFolderAbove_IsThatProject()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), SymbolicLinks.SkipReason);
        var above = Path.GetDirectoryName(_folder.Path)!;
        _ = Directory.CreateSymbolicLink(_folder.PathOf("Up"), above);

        var manifests = await FindInSolutionAsync(
            Path.Combine(_folder.PathOf("Up"), Path.GetFileName(_folder.Path), "B", "B.csproj")
        );

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_b);
        _error.ToString().ShouldBeEmpty();
    }

    // The unit keeps the spelling it was named by, and so do its projects, which MSBuild is asked about.
    [Fact]
    public async Task Find_SolutionNamedThroughALinkAndProjectByItsRealPath_IsTheSolutionsSpelling()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), SymbolicLinks.SkipReason);
        _ = Directory.CreateSymbolicLink(_folder.PathOf("Link"), _folder.Path);
        var throughLink = _folder.PathOf("Link/B/B.csproj");

        var manifests = await FindAsync(new RunUnit(RunUnitKind.Solution, _folder.PathOf("Link/App.slnx")), _b);

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(throughLink);
        Asked().ShouldBe([throughLink]);
        _error.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task Find_MissingProjectNamedThroughALink_IsSqlsrc207AsTyped()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), SymbolicLinks.SkipReason);
        _ = Directory.CreateSymbolicLink(_folder.PathOf("Link"), _folder.Path);
        var missing = _folder.PathOf("Link/D/D.csproj");

        var manifests = await FindInSolutionAsync(missing, _b);

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_b);
        _error.ToString().ShouldBe(Sqlsrc207(missing));
    }

    [Fact]
    public async Task Find_NamedPathOutsideTheSolution_IsSqlsrc207AndTheRestIsRead()
    {
        var outside = _folder.WriteFile("Other/Other.csproj");

        var manifests = await FindInSolutionAsync(Path.Combine("Other", "Other.csproj"), _b, outside);

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_b);
        Asked().ShouldBe([_b]);
        // Once, though it was named twice.
        _error.ToString().ShouldBe(Sqlsrc207(outside));
    }

    [Theory]
    [InlineData("F/F.fsproj")]
    [InlineData("App.slnx")]
    [InlineData("A")]
    public async Task Find_NamedPathThatIsNoCSharpProjectOfTheSolution_IsSqlsrc207(string path)
    {
        (await FindInSolutionAsync(path)).ShouldBeEmpty();

        _runner.Requests.ShouldBeEmpty();
        _error.ToString().ShouldBe(Sqlsrc207(_folder.PathOf(path)));
    }

    // A connection string typed after --project: it is named by its position, and never repeated.
    [Theory]
    [InlineData("Host=db;Password=" + Secrets.Marker)]
    [InlineData("Other;" + Secrets.Marker + ".csproj")]
    public async Task FindAsync_ProjectWithASemicolon_IsNamedByItsPosition(string text)
    {
        var manifests = await FindValuesAsync(
            new RunUnit(RunUnitKind.Solution, _solution),
            new UsageValue(ProjectOption, text, 4)
        );

        manifests.ShouldBeEmpty();
        _runner.Requests.ShouldBeEmpty();
        _error.ToString().ShouldBe(Sqlsrc207ByPosition(4));
    }

    // The first token that names a project the run does not hold is the one that is reported.
    [Fact]
    public async Task FindAsync_ProjectGivenTwiceAndNotInTheRun_IsNamedByTheFirstToken()
    {
        var manifests = await FindValuesAsync(
            new RunUnit(RunUnitKind.Solution, _solution),
            new UsageValue(ProjectOption, "a=b/../Missing.csproj", 3),
            new UsageValue(ProjectOption, "Missing.csproj", 5)
        );

        manifests.ShouldBeEmpty();
        _error.ToString().ShouldBe(Sqlsrc207ByPosition(3));
    }

    // What --project "$UNSET" gives.
    [Fact]
    public async Task Find_EmptyNamedPath_IsSqlsrc207AndNotTheWorkingDirectory()
    {
        (await FindInSolutionAsync("")).ShouldBeEmpty();

        _runner.Requests.ShouldBeEmpty();
        _error.ToString().ShouldBe(Sqlsrc207(""));
    }

    [Fact]
    public async Task Find_NamedProjectThatDoesNotUseSqlSource_IsSqlsrc204()
    {
        _ = DoesNotUse(_a);
        _ = DoesNotUse(_b);

        var manifests = await FindInSolutionAsync(_b, _c);

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_c);
        // B was named.  A was not, and is not asked about.
        _error.ToString().ShouldBe(Sqlsrc204(_b));
        Asked().ShouldBe([_b, _c], ignoreOrder: true);
    }

    [Fact]
    public async Task Find_NamedProjectThatWasNotRestored_IsSqlsrc220()
    {
        _ = NotRestored(_b);

        (await FindInSolutionAsync(_b)).ShouldBeEmpty();

        _error.ToString().ShouldBe(Sqlsrc220(_b));
    }

    [Fact]
    public async Task Find_ProjectAsTheUnitAndNamed_IsThatProject()
    {
        var manifests = await FindInProjectAsync(Path.Combine("A", "A.csproj"));

        manifests.ShouldHaveSingleItem().ProjectPath.ShouldBe(_a);
        _error.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task Find_ProjectWithSeveralFrameworks_GivesTheManifestOfEachConsecutively()
    {
        _runner.Projects[_a] = new FakeProject { TargetFrameworks = "net8.0;net10.0" };

        var manifests = await FindInSolutionAsync();

        manifests
            .Select(manifest => (Path.GetFileName(manifest.ProjectPath), manifest.TargetFramework))
            .ShouldBe([
                ("A.csproj", "net8.0"),
                ("A.csproj", "net10.0"),
                ("B.csproj", "net10.0"),
                ("C.csproj", "net10.0"),
            ]);
    }

    [Fact]
    public async Task Find_ProjectWithSqlSourceForASecondFrameworkAlone_IsInTheRunOfASolution()
    {
        var project = new FakeProject { TargetFrameworks = "net8.0;net10.0" };
        project.ImportedByFramework["net8.0"] = "";
        _runner.Projects[_a] = project;

        var manifests = await FindInSolutionAsync();

        manifests.Select(manifest => manifest.ProjectPath).ShouldBe([_a, _b, _c]);
        _error.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task Find_ProjectAsTheUnitAndAnotherNamed_IsSqlsrc207AndNothingIsRead()
    {
        (await FindInProjectAsync(_b)).ShouldBeEmpty();

        _runner.Requests.ShouldBeEmpty();
        _error.ToString().ShouldBe(Sqlsrc207(_b, _a));
    }

    // A watch watches every project of the run, the ones without a manifest too, and none that --project leaves out.
    [Fact]
    public async Task Find_Projects_AreEveryProjectAskedAboutWithOrWithoutAManifest()
    {
        _ = NotRestored(_a);
        _ = DoesNotUse(_b);

        var found = await FindProjectsAsync(new RunUnit(RunUnitKind.Solution, _solution));

        found.Projects.ShouldBe([_a, _b, _c]);
        found.Manifests.Select(manifest => manifest.ProjectPath).ShouldBe([_c]);
    }

    [Fact]
    public async Task Find_ProjectsWithProjectNamed_AreTheNamedOnes()
    {
        var found = await FindProjectsAsync(
            new RunUnit(RunUnitKind.Solution, _solution),
            new UsageValue(ProjectOption, _b, 3)
        );

        found.Projects.ShouldBe([_b]);
    }

    [Fact]
    public async Task Find_ProjectsOfAProject_AreThatProject()
    {
        _ = NotRestored(_a);

        (await FindProjectsAsync(new RunUnit(RunUnitKind.Project, _a))).Projects.ShouldBe([_a]);
    }

    [Fact]
    public async Task Find_ProjectsOfASolutionThatCannotBeRead_AreNone()
    {
        var solution = _folder.WriteFile("Broken.sln", "this is not a solution\n");

        (await FindProjectsAsync(new RunUnit(RunUnitKind.Solution, solution))).Projects.ShouldBeEmpty();
    }

    [Fact]
    public async Task Find_SolutionThatCannotBeRead_IsSqlsrc223AndNothingIsRead()
    {
        var solution = _folder.WriteFile("Broken.sln", "this is not a solution\n");

        (await FindAsync(new RunUnit(RunUnitKind.Solution, solution), _a)).ShouldBeEmpty();

        _runner.Requests.ShouldBeEmpty();
        var lines = _error.ToString().Split('\n');
        lines.Length.ShouldBe(3, _error.ToString());
        // The reason is the library's own text.
        lines[0].ShouldStartWith($"{solution} : error SQLSRC223: '{solution}' cannot be read: ");
        lines[0].Length.ShouldBeGreaterThan($"{solution} : error SQLSRC223: '{solution}' cannot be read: ".Length);
        (lines[1] + "\n").ShouldBe(Expected.See("SQLSRC223"));
    }

    [Fact]
    public async Task Find_SolutionWithNoCSharpProject_GivesNoneAndStartsNothing()
    {
        var solution = _folder.WriteFile("Empty.slnx", "<Solution><Project Path=\"F/F.fsproj\" /></Solution>");

        (await FindAsync(new RunUnit(RunUnitKind.Solution, solution))).ShouldBeEmpty();

        _runner.Requests.ShouldBeEmpty();
        _error.ToString().ShouldBeEmpty();
    }
}
