using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests;

// CI runs each test project in a job of build.yml that names it, not through `dotnet test --solution`, so a test
// project added to the solution runs in CI only once a job names it.  These tests fail until one does, or until the
// project is named here as one that only nightly.yml runs.  They also count the jobs each workflow starts together.
public sealed partial class CiTestProjectsTests
{
    private static readonly string[] NightlyOnly =
    [
        "tests/SqlSource.Tests.RoslynFloor",
        "tests/DatabaseTests/QueryMethodAllocation",
        "tests/DatabaseTests/Postgres.SyncAsync",
        "tests/DatabaseTests/SqlServer.SyncAsync",
    ];

    private static string BuildYml => File.ReadAllText(RepositoryRoot.Path(".github", "workflows", "build.yml"));

    private static string NightlyYml => File.ReadAllText(RepositoryRoot.Path(".github", "workflows", "nightly.yml"));

    [Fact]
    public void TestProjects_Solution_AreTheThirteenTestProjects()
    {
        var projects = TestProjects();

        projects.Count.ShouldBe(13);
        projects.ShouldContain("tests/SqlSource.Tests");
        projects.ShouldNotContain("tests/DatabaseTests/TestHarness");
    }

    [Fact]
    public void Unrun_EveryProjectButTheNightlyOnesInTheBuildWorkflow_IsEmpty() =>
        Unrun(TestProjects().Except(NightlyOnly), BuildYml).ShouldBeEmpty();

    [Fact]
    public void Unrun_NightlyOnlyProjects_AreAllUnrunByBuildAndNoneByNightly()
    {
        Unrun(NightlyOnly, BuildYml).ShouldBe(NightlyOnly);
        Unrun(NightlyOnly, NightlyYml).ShouldBeEmpty();
    }

    [Fact]
    public void Unrun_ProjectNamedOnlyInAComment_IsUnrun() =>
        Unrun(["tests/A"], "  # runs tests/A\nrun: true").ShouldBe(["tests/A"]);

    [Fact]
    public void Unrun_ProjectWhosePathStartsAnother_IsUnrunWhenOnlyTheOtherIsNamed() =>
        Unrun(["tests/DatabaseTests/Postgres"], "run: dotnet test tests/DatabaseTests/Postgres.Npgsql8")
            .ShouldBe(["tests/DatabaseTests/Postgres"]);

    [Fact]
    public void Unrun_ProjectNamedOnlyInACachePath_IsUnrun() =>
        Unrun(["tests/A"], "cache-dependency-path: tests/A/packages.lock.json").ShouldBe(["tests/A"]);

    [Fact]
    public void Unrun_ProjectsNamedInALoop_AreRun() =>
        Unrun(["tests/A", "tests/B"], "for project in tests/A \\\n    tests/B; do").ShouldBeEmpty();

    // The account runs 20 jobs at once, and a pull request's run and the nightly run may run together.
    [Theory]
    [InlineData("build.yml")]
    [InlineData("nightly.yml")]
    public void StartingJobs_OfEachWorkflow_AreAtMostTen(string workflow) =>
        StartingJobs(File.ReadAllText(RepositoryRoot.Path(".github", "workflows", workflow)))
            .ShouldBeLessThanOrEqualTo(10, $"{workflow} should start at most ten jobs together");

    [Fact]
    public void StartingJobs_PlainJobs_CountOneEach() =>
        StartingJobs("on: push\njobs:\n  a:\n    runs-on: x\n  b:\n    runs-on: x\n").ShouldBe(2);

    [Fact]
    public void StartingJobs_JobThatNeedsAnother_IsNotCounted() =>
        StartingJobs("jobs:\n  a:\n    runs-on: x\n  b:\n    needs: a\n    runs-on: x\n").ShouldBe(1);

    [Fact]
    public void StartingJobs_MatrixOfIncludes_CountsEachItem() =>
        StartingJobs(
                "jobs:\n  a:\n    strategy:\n      matrix:\n        include:\n          - key: one\n"
                    + "            name: One\n          - key: two\n          - key: three\n    steps:\n"
                    + "      - name: Step\n"
            )
            .ShouldBe(3);

    [Fact]
    public void StartingJobs_MatrixOfSystems_CountsEachSystem() =>
        StartingJobs(
                "jobs:\n  a:\n    strategy:\n      matrix:\n        os:\n          - windows-latest\n"
                    + "          - macos-latest\n    steps:\n      - name: Step\n  b:\n    runs-on: x\n"
            )
            .ShouldBe(3);

    [Fact]
    public void StartingJobs_CommentsAndNeedsDeeperInAStep_AreNotRead() =>
        StartingJobs("jobs:\n  # a:\n  a:\n    steps:\n      - name: Step\n        needs: nothing\n").ShouldBe(1);

    // A matrix the reading cannot count fails, naming its job, so that no shape passes as one job: a flow list, a
    // dimension other than include or os, two of them together, or a matrix built by an expression.
    [Theory]
    [InlineData("    strategy:\n      matrix:\n        os: [windows-latest, macos-latest]\n")]
    [InlineData("    strategy:\n      matrix:\n        engine:\n          - mysql\n          - mariadb\n")]
    [InlineData("    strategy:\n      matrix:\n        os:\n          - a\n        include:\n          - key: b\n")]
    [InlineData("    strategy:\n      matrix: ${{ fromJson(needs.plan.outputs.matrix) }}\n")]
    public void StartingJobs_MatrixOfAnotherShape_Fails(string strategy) =>
        Should
            .Throw<InvalidOperationException>(() => StartingJobs($"jobs:\n  odd:\n{strategy}    steps:\n"))
            .Message.ShouldContain("odd");

    // The jobs of a workflow that start together: a job is a line of two spaces, an id and a colon under `jobs:`; one
    // whose block has a `needs:` line of four spaces waits for another; one with a `matrix:` starts each item under its
    // `include:` or `os:`, and any other starts one.  A matrix of another shape fails: see MatrixItems.
    private static int StartingJobs(string workflow)
    {
        var lines = workflow.ReplaceLineEndings("\n").Split('\n').Where(line => !line.TrimStart().StartsWith('#'));
        var jobs = new List<(string Id, List<string> Lines)>();
        var inJobs = false;
        foreach (var line in lines)
        {
            if (line.Length > 0 && !char.IsWhiteSpace(line[0]))
            {
                inJobs = line.StartsWith("jobs:", StringComparison.Ordinal);
            }
            else if (inJobs && JobLinePattern().IsMatch(line))
            {
                jobs.Add((line.Trim().TrimEnd(':'), []));
            }
            else if (inJobs && jobs.Count > 0)
            {
                jobs[^1].Lines.Add(line);
            }
        }

        return jobs.Where(job => !job.Lines.Any(line => line.StartsWith("    needs:", StringComparison.Ordinal)))
            .Sum(job => MatrixItems(job.Id, job.Lines));
    }

    // The items of the block list under the job's `include:` or `os:`, or 1 when it has no matrix.  A matrix whose one
    // key is not a bare `include:` or `os:` fails, naming the job, since its legs are not counted here: a flow list, a
    // dimension of another name, two keys whose legs multiply, or an expression.
    private static int MatrixItems(string id, List<string> job)
    {
        var matrix = job.FindIndex(line => line.TrimStart().StartsWith("matrix:", StringComparison.Ordinal));
        if (matrix < 0)
        {
            return 1;
        }

        var indent = IndentOf(job[matrix]);
        var keys = job.Skip(matrix + 1)
            .TakeWhile(line => line.Trim().Length == 0 || IndentOf(line) > indent)
            .Where(line => line.Trim().Length > 0 && IndentOf(line) == indent + 2)
            .ToList();
        if (job[matrix].Trim() != "matrix:" || keys.Count != 1 || !MatrixListPattern().IsMatch(keys[0]))
        {
            throw new InvalidOperationException(
                $"The matrix of the job {id} is not one block list under include: or os:, so its legs are not counted."
            );
        }

        var list = job.IndexOf(keys[0], matrix);
        return job.Skip(list + 1)
            .TakeWhile(line => line.Trim().Length == 0 || IndentOf(line) > indent + 2)
            .Count(line => IndentOf(line) == indent + 4 && line.TrimStart().StartsWith("- ", StringComparison.Ordinal));
    }

    private static int IndentOf(string line) => line.Length - line.TrimStart().Length;

    [GeneratedRegex(@"^  [\w-]+:\s*$")]
    private static partial Regex JobLinePattern();

    [GeneratedRegex(@"^\s+(?:include|os):\s*$")]
    private static partial Regex MatrixListPattern();

    // The folder of each test project of the solution.
    private static List<string> TestProjects() =>
        [.. SolutionProjects.TestProjectFiles().Select(path => path[..path.LastIndexOf('/')])];

    // The projects that the workflow does not name outside its comment lines.  A path names a project only where no
    // character of a path stands before or after it, so tests/A/packages.lock.json does not name tests/A, nor
    // tests/A.B.
    private static List<string> Unrun(IEnumerable<string> projects, string workflow)
    {
        var text = string.Join('\n', workflow.Split('\n').Where(line => !line.TrimStart().StartsWith('#')));

        return [.. projects.Where(project => !Regex.IsMatch(text, $@"(?<![\w./-]){Regex.Escape(project)}(?![\w./-])"))];
    }
}
