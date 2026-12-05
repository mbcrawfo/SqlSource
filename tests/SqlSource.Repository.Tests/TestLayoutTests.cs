using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests;

// The rules of tests/AGENTS.md about how the test projects share code that a test can check, read from the
// repository itself.
public sealed class TestLayoutTests
{
    private static readonly string Tests = RepositoryRoot.Path("tests");

    // A test project shares code through a library, SqlSource.Repository, SqlSource.Testing,
    // tests/DatabaseTests/TestHarness or SqlSource.Tool.Testing, never by compiling another project's file.
    // RoslynFloor's compile of the generator's tests is one exception, and the compile of
    // tests/DatabaseTests/MySqlFamily/, a folder of no project, by the MySQL and MariaDB projects the other.  The
    // database projects sit one level down, in tests/DatabaseTests/.
    [Fact]
    public void TestProjects_CompileIncludes_ReachNoFileOfAnotherProject() =>
        Directory
            .EnumerateDirectories(Tests)
            .Concat(Directory.EnumerateDirectories(Path.Combine(Tests, "DatabaseTests")))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.csproj"))
            .SelectMany(project =>
                IncludesFromOutside(Path.GetDirectoryName(project)!, XDocument.Load(project))
                    .Select(include => $"{Path.GetFileName(project)}: {include}")
            )
            .ShouldBe(
                [
                    "SqlSource.Tests.RoslynFloor.csproj: ../SqlSource.Tests/Generator/**/*.cs",
                    "MySql.csproj: ../MySqlFamily/**/*.cs",
                    "MariaDb.csproj: ../MySqlFamily/**/*.cs",
                ],
                ignoreOrder: true
            );

    // The tests that MySQL's and MariaDB's projects both compile are code alone: a query, a sidecar or a settings file
    // there would be read by two projects whose engines describe it differently (TD-0033).  Finder's .DS_Store, which
    // macOS writes into a folder it shows and git ignores, is no file of the repository.
    [Fact]
    public void MySqlFamily_Files_AreSourceAndItsAgentsFileAlone() =>
        Directory
            .EnumerateFiles(Path.Combine(Tests, "DatabaseTests", "MySqlFamily"), "*", SearchOption.AllDirectories)
            .Select(Path.GetFileName)
            .Where(name => name is not ("AGENTS.md" or ".DS_Store") && Path.GetExtension(name) != ".cs")
            .ShouldBeEmpty();

    // Each spelling of a file outside the project that MSBuild and an IDE write: a relative path with either
    // separator, from one of MSBuild's folder properties, or absolute.
    [Theory]
    [InlineData("../Other/File.cs")]
    [InlineData(@"..\Other\File.cs")]
    [InlineData("$(MSBuildThisFileDirectory)../Other/File.cs")]
    [InlineData(@"$(MSBuildProjectDirectory)\..\Other\File.cs")]
    [InlineData("Sub/../../Other/File.cs")]
    [InlineData("/elsewhere/File.cs")]
    public void IncludesFromOutside_FileOfAnotherFolder_IsFound(string include) =>
        IncludesFromOutside("/repo/tests/App", Project(include)).ShouldBe([include]);

    [Theory]
    [InlineData("File.cs")]
    [InlineData(@"Sub\File.cs")]
    [InlineData("$(MSBuildThisFileDirectory)Sub/File.cs")]
    [InlineData("Sub/../File.cs")]
    public void IncludesFromOutside_FileOfTheProject_IsNotFound(string include) =>
        IncludesFromOutside("/repo/tests/App", Project(include)).ShouldBeEmpty();

    private static XDocument Project(string include) =>
        new(
            new XElement(
                "Project",
                new XElement("ItemGroup", new XElement("Compile", new XAttribute("Include", include)))
            )
        );

    private static IEnumerable<string> IncludesFromOutside(string projectFolder, XDocument project) =>
        ProjectIncludes.FromOutside(projectFolder, project, static item => item.Name.LocalName == "Compile");

    // The harness is referenced by the projects that pin the oldest supported driver, so it brings no driver, no Dapper
    // and nothing of the tool.
    [Fact]
    public void TestHarness_References_BringNoDriverAndNothingOfTheTool()
    {
        var project = XDocument.Load(RepositoryRoot.Path("tests/DatabaseTests/TestHarness/TestHarness.csproj"));

        Includes(project, "PackageReference")
            .ShouldBe(
                [
                    "Shouldly",
                    "Testcontainers.MariaDb",
                    "Testcontainers.MsSql",
                    "Testcontainers.MySql",
                    "Testcontainers.PostgreSql",
                    "xunit.v3.assert",
                    "xunit.v3.extensibility.core",
                ],
                ignoreOrder: true
            );
        Includes(project, "ProjectReference")
            .Select(Path.GetFileName)
            .ShouldBe(
                ["SqlSource.csproj", "SqlSource.Repository.csproj", "SqlSource.Testing.csproj"],
                ignoreOrder: true
            );
    }

    // Every Testcontainers module of a version depends on the Testcontainers core of that version as a floor, and
    // central transitive pinning runs every module on the highest core any of them asks for, so modules of two versions
    // would run one of them on a core it was not built against.
    [Fact]
    public void TestcontainersModules_OfThePackagePins_ShareOneVersion()
    {
        var versions = XDocument
            .Load(RepositoryRoot.Path("Directory.Packages.props"))
            .Descendants()
            .Where(element => element.Name.LocalName == "PackageVersion")
            .Where(element =>
                ((string?)element.Attribute("Include") ?? "").StartsWith("Testcontainers.", StringComparison.Ordinal)
            )
            .Select(element => ((string)element.Attribute("Include")!, (string?)element.Attribute("Version")))
            .ToList();

        versions.Count.ShouldBeGreaterThan(1, "Directory.Packages.props should pin the Testcontainers modules");
        _ = versions
            .Select(pin => pin.Item2)
            .Distinct()
            .ShouldHaveSingleItem(
                "Directory.Packages.props should pin every Testcontainers module at one version: "
                    + string.Join(", ", versions.Select(pin => $"{pin.Item1} {pin.Item2}"))
            );
    }

    // SqlSource.Testing is referenced by RoslynFloor, so it brings no Testcontainers, which the harness carries for it.
    [Fact]
    public void SqlSourceTesting_PackageReferences_BringNoTestcontainers() =>
        Includes(
                XDocument.Load(RepositoryRoot.Path("tests/SqlSource.Testing/SqlSource.Testing.csproj")),
                "PackageReference"
            )
            .Where(include => include.StartsWith("Testcontainers.", StringComparison.Ordinal))
            .ShouldBeEmpty();

    private static IEnumerable<string> Includes(XDocument project, string item) =>
        project
            .Descendants()
            .Where(element => element.Name.LocalName == item)
            .Select(element => (string)element.Attribute("Include")!);
}
