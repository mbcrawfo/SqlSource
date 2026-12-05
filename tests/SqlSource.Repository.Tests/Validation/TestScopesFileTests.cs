using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests.Validation;

// tools/test-scopes.txt itself.  pre-commit-validation.sh trusts it to decide which database tests a change can skip,
// so a line that matches nothing, left behind by a renamed folder, would skip tests it should run.
public sealed class TestScopesFileTests
{
    // Folders that hold output or tooling state and no file the scopes sort.  Git is not asked, so that no test runs
    // it; a folder is skipped by its name, and the worktrees of an agent session by their place.
    private static readonly string[] SkippedFolders = [".git", "bin", "obj", "TestResults", "artifacts"];

    private const string AgentWorktrees = ".claude/worktrees";

    [Fact]
    public void RepositoryFile_EveryPattern_MatchesAFile()
    {
        var files = FilesOfTheRepository().ToList();

        var dead = TestScopes
            .Repository.Lines.Select(line => line.Pattern)
            .Where(pattern => !files.Any(file => TestScopes.Matches(pattern, file)))
            .ToList();

        dead.ShouldBeEmpty("These patterns match no file of the repository: " + string.Join(", ", dead));
    }

    // The first match wins, so the order of the lines is part of the meaning: an engine's fixtures and the folders of
    // its projects come before the broad `none` lines.  Each file that a line names alone has a row, and so does a file
    // of a shared folder that stays all.
    [Theory]
    [InlineData("tests/SqlSource.Tool.Tests/Fixtures/Describers/postgres/schema.sql", "postgres")]
    [InlineData("tests/SqlSource.Tool.Tests/Fixtures/Describers/mssql/schema.sql", "sqlserver")]
    [InlineData("tests/SqlSource.Tool.Tests/Fixtures/Describers/mysql/schema.sql", "mysql")]
    [InlineData("tests/SqlSource.Tool.Tests/Fixtures/Describers/mariadb/schema.sql", "mariadb")]
    [InlineData("tests/SqlSource.Tool.Tests/Fixtures/Projects/Single/App.csproj", "postgres")]
    [InlineData("tests/SqlSource.Tool.Tests/Fixtures/Projects/SqlServer/App.csproj", "sqlserver")]
    [InlineData("src/SqlSource.Tool/Bundles/Renaming/Postgres/PostgresRenaming.cs", "postgres")]
    [InlineData("src/SqlSource.Tool/Bundles/Renaming/BundleRenamer.cs", "all")]
    [InlineData("tests/SqlSource.Tool.Tests/Bundles/Renaming/Postgres/PostgresRenamingTests.cs", "postgres")]
    [InlineData("tests/SqlSource.Tool.Tests/Bundles/Renaming/BundleRenamerTests.cs", "none")]
    [InlineData("tests/SqlSource.Tool.Tests/SqlSource.Tool.Tests.csproj", "none")]
    [InlineData("tests/DatabaseTests/Postgres/Postgres.csproj", "postgres")]
    [InlineData("tests/DatabaseTests/Postgres.Npgsql8/AppContainer.cs", "postgres")]
    [InlineData("tests/DatabaseTests/Postgres.SyncAsync/Postgres.SyncAsync.csproj", "none")]
    [InlineData("tests/DatabaseTests/QueryMethodAllocation/QueryMethodAllocation.csproj", "none")]
    [InlineData("tests/DatabaseTests/SqlServer.SyncAsync/SqlServer.SyncAsync.csproj", "none")]
    [InlineData("tests/DatabaseTests/Directory.Build.props", "all")]
    [InlineData("tests/DatabaseTests/README.md", "none")]
    [InlineData("tests/DatabaseTests/TestHarness/EngineImage.cs", "all")]
    [InlineData("tests/DatabaseTests/TestHarness/pinned-images.txt", "all")]
    [InlineData("tools/pinned-images.sh", "postgres")]
    [InlineData("tests/DatabaseTests/TestHarness/SqlServerStart.cs", "all")]
    [InlineData("tests/DatabaseTests/TestHarness/Postgis/Dockerfile", "postgres")]
    [InlineData("tests/DatabaseTests/TestHarness/PostgisContainer.cs", "postgres")]
    [InlineData("tests/DatabaseTests/TestHarness/PostgresContainer.cs", "postgres")]
    [InlineData("tests/DatabaseTests/TestHarness/SqlServerContainer.cs", "sqlserver")]
    [InlineData("tests/DatabaseTests/TestHarness/EndToEnd/SqlServerAllTypesRows.cs", "sqlserver")]
    [InlineData("tests/DatabaseTests/MySqlFamily/FamilyDatabasesTests.cs", "mysql,mariadb")]
    [InlineData("tests/DatabaseTests/TestHarness/MySqlFamilyContainer.cs", "mysql,mariadb")]
    [InlineData("tests/DatabaseTests/TestHarness/MySqlFamilyVersion.cs", "mysql,mariadb")]
    [InlineData("tests/DatabaseTests/MySql/MySql.csproj", "mysql")]
    [InlineData("tests/DatabaseTests/TestHarness/MySqlContainer.cs", "mysql")]
    [InlineData("tests/DatabaseTests/MariaDb/MariaDb.csproj", "mariadb")]
    [InlineData("tests/DatabaseTests/TestHarness/MariaDbContainer.cs", "mariadb")]
    [InlineData("tests/SqlSource.Testing/Generator/NpgsqlReferences.cs", "all")]
    [InlineData("tests/SqlSource.Testing/Generator/SqlClientReferences.cs", "all")]
    [InlineData("tests/SqlSource.Tool.Testing/Bundles/PostgresBundleLeaks.cs", "postgres")]
    [InlineData("tests/SqlSource.Tool.Testing/Bundles/SqlServerBundleLeaks.cs", "sqlserver")]
    [InlineData("src/SqlSource/Generation/Emitting/ParameterBinder.cs", "all")]
    [InlineData("src/SqlSource/Generation/Emitting/PostgresParameterBinder.cs", "postgres")]
    [InlineData("src/SqlSource/Generation/Emitting/SqlServerParameterBinder.cs", "sqlserver")]
    [InlineData("src/SqlSource/Generation/Types/Drivers/NpgsqlColumn.cs", "postgres")]
    [InlineData("src/SqlSource/Generation/Types/Drivers/NpgsqlProbe.cs", "postgres")]
    [InlineData("src/SqlSource/Generation/Types/Drivers/SqlClientColumn.cs", "sqlserver")]
    [InlineData("src/SqlSource/Generation/Types/Drivers/SqlClientProbe.cs", "sqlserver")]
    [InlineData("src/SqlSource/Generation/Types/Maps/LibraryRows.cs", "all")]
    [InlineData("src/SqlSource/Generation/Types/Maps/PostgresTypeMap.cs", "postgres")]
    [InlineData("src/SqlSource/Generation/Types/Maps/SqlServerTypeMap.cs", "sqlserver")]
    [InlineData("src/SqlSource/Snapshot/PostgresType.cs", "postgres")]
    [InlineData("src/SqlSource/Snapshot/PostgresTypeKind.cs", "postgres")]
    [InlineData("src/SqlSource/Snapshot/SqlServerType.cs", "sqlserver")]
    [InlineData("src/SqlSource/Snapshot/SqlServerUserType.cs", "sqlserver")]
    [InlineData("src/SqlSource/SqlServerNames.cs", "sqlserver")]
    [InlineData("tools/build-postgis-image.sh", "postgres")]
    [InlineData("tools/platform.sh", "postgres")]
    [InlineData(".sqlfluff", "none")]
    [InlineData(".sqlfluffignore", "none")]
    [InlineData("tests/DatabaseTests/Postgres/.sqlfluff", "none")]
    [InlineData("tests/DatabaseTests/SqlServer/.sqlfluff", "none")]
    public void Of_RealPath_IsDecidedAsIntended(string path, string scope) =>
        TestScopes.Repository.Of(path).ToString().ShouldBe(scope);

    [Fact]
    public void RepositoryFile_EveryProjectFile_Exists()
    {
        foreach (var projectFile in TestScopes.Repository.ProjectFiles)
        {
            File.Exists(RepositoryRoot.Path(projectFile)).ShouldBeTrue(projectFile);
        }
    }

    // TestScopes.ProjectOf puts every project line under TestScopes.AssemblyPrefix, which only
    // tests/DatabaseTests/Directory.Build.props gives an assembly, so a project listed elsewhere would never match
    // its own name and would read every file unchecked.
    [Fact]
    public void RepositoryFile_EveryProjectFile_IsUnderDatabaseTests() =>
        TestScopes.Repository.ProjectFiles.ShouldAllBe(file =>
            file.StartsWith("tests/DatabaseTests/", StringComparison.Ordinal)
        );

    // The script runs the projects that the project lines name, so a test project of tests/DatabaseTests/ that the
    // nightly does not run alone, as the `none` lines of its folder say, has a line, and no line names anything else.
    [Fact]
    public void RepositoryFile_ProjectFiles_AreTheContainerTestProjectsOfTheSolution() =>
        TestScopes.Repository.ProjectFiles.ShouldBe(
            SolutionProjects
                .TestProjectFiles()
                .Where(file => file.StartsWith("tests/DatabaseTests/", StringComparison.Ordinal))
                .Where(file => TestScopes.Repository.Of(file) != TestScope.None),
            ignoreOrder: true
        );

    [Fact]
    public void RepositoryFile_EveryEngine_HasAProject() =>
        TestScopes.Repository.Engines.ShouldAllBe(engine => TestScopes.Repository.Projects.Values.Contains(engine));

    // A project whose own file's scope skips it would not run for a change to that file.
    [Fact]
    public void RepositoryFile_EveryProjectFile_HasAScopeThatRunsIt() =>
        TestScopes.Repository.ProjectFiles.ShouldAllBe(file =>
            TestScopes.Repository.Runs(TestScopes.ProjectOf(file), TestScopes.Repository.Of(file))
        );

    // A line of a list of engines names a folder that is wholly theirs, as `<folder>/*`, or one file, and never files
    // of a shared folder by a part of their name, which would scope a file nobody has read.  That the folder is wholly
    // theirs, and that the file's callers were read, stays with the reviewer.
    [Fact]
    public void RepositoryFile_EveryEngineLine_NamesAFolderOrOneFile()
    {
        var partial = TestScopes
            .Repository.Lines.Where(line => line.Scope != TestScope.None && !line.Scope.IsAll)
            .Select(line => line.Pattern)
            .Where(pattern => !IsFolderOrOneFile(pattern))
            .ToList();

        partial.ShouldBeEmpty("These lines name files by a part of their name: " + string.Join(", ", partial));
    }

    [Theory]
    [InlineData("src/SqlSource.Tool/Describing/Postgres/*", true)]
    [InlineData("src/SqlSource/Snapshot/PostgresType.cs", true)]
    [InlineData("src/SqlSource/Snapshot/Postgres*", false)]
    [InlineData("src/*/Postgres/*", false)]
    [InlineData("*", false)]
    public void IsFolderOrOneFile_Pattern_IsDecided(string pattern, bool allowed) =>
        IsFolderOrOneFile(pattern).ShouldBe(allowed);

    private static bool IsFolderOrOneFile(string pattern)
    {
        var star = pattern.IndexOf('*', StringComparison.Ordinal);
        return star < 0 || (star == pattern.Length - 1 && pattern.Length > 2 && pattern[^2] == '/');
    }

    // Every file under the root, as a path from it with `/` as the separator.
    private static IEnumerable<string> FilesOfTheRepository()
    {
        var root = new DirectoryInfo(RepositoryRoot.Path());
        var pending = new Stack<DirectoryInfo>([root]);
        while (pending.Count > 0)
        {
            var folder = pending.Pop();
            foreach (var file in folder.EnumerateFiles())
            {
                yield return RelativePath(root, file.FullName);
            }

            foreach (var child in folder.EnumerateDirectories())
            {
                if (
                    !SkippedFolders.Contains(child.Name, StringComparer.Ordinal)
                    && RelativePath(root, child.FullName) != AgentWorktrees
                )
                {
                    pending.Push(child);
                }
            }
        }
    }

    private static string RelativePath(DirectoryInfo root, string path) =>
        Path.GetRelativePath(root.FullName, path).Replace('\\', '/');
}
