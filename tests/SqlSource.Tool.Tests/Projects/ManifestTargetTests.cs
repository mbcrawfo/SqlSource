using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Shouldly;
using SqlSource.Generation.Chains;
using SqlSource.Generation.Paths;
using SqlSource.Parsing;
using SqlSource.Tool.Projects;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.Tool.Tests.Projects;

// The target SqlSourceWriteManifest of build/SqlSource.targets, run by name with the real "dotnet msbuild" on the
// projects of Fixtures/Projects.  Each test starts MSBuild once or twice, which takes a second or two.
public sealed class ManifestTargetTests : IDisposable
{
    // The line of the folders the build writes into and the package folders, which is no setting and holds paths of
    // the machine.
    private const string BuildFoldersLine = "SqlSourceBuildFolders=";

    private readonly FixtureProjects _fixtures = new();

    public void Dispose() => _fixtures.Dispose();

    private static string[] Constants(string[] lines) =>
        lines
            .Single(line => line.StartsWith("DefineConstants=", StringComparison.Ordinal))["DefineConstants=".Length..]
            .Split(';');

    // The folders of the build that the manifest holds, decoded as the generator decodes them.
    private async Task<string[]> BuildFoldersOfAsync(string project)
    {
        var read = ManifestReader.Read(string.Join('\n', await _fixtures.WriteManifestAsync(project)));
        read.Succeeded.ShouldBeTrue(read.Failure);
        return [.. BuildFolders.Of(read.Value.ShouldNotBeNull().BuildFolders).Folders];
    }

    // The value of the line of the folders, escaped as the target writes it.
    private async Task<string> BuildFoldersValueOfAsync(string project) =>
        (await _fixtures.WriteManifestAsync(project)).Single(line =>
            line.StartsWith(BuildFoldersLine, StringComparison.Ordinal)
        )[BuildFoldersLine.Length..];

    [Fact]
    public async Task WriteManifest_ProjectWithOneFramework_HoldsWhatTheCompilerIsGiven()
    {
        var project = _fixtures.Copy("Single");
        var folder = Path.GetDirectoryName(project)!;

        var lines = await _fixtures.WriteManifestAsync(project);

        lines
            .Where(line =>
                !line.StartsWith("DefineConstants=", StringComparison.Ordinal)
                && !line.StartsWith(BuildFoldersLine, StringComparison.Ordinal)
            )
            .ShouldBe([
                "SqlSourceManifest=2",
                "Project=" + project,
                "TargetFramework=net10.0",
                "LangVersion=14.0",
                "File=" + Path.Combine(folder, "Queries", "Users.sql"),
                "Settings=" + Path.Combine(folder, "sqlsource.json"),
                "Compile=" + Path.Combine(folder, "UserRepository.cs"),
            ]);
        lines[4].ShouldStartWith("DefineConstants=");
        // Its value is the machine's: WriteManifest_BuildFoldersOfAnOddPath_DecodeToTheRealFolders reads it.
        lines[5].ShouldStartWith(BuildFoldersLine);
        lines.Count(line => line.StartsWith(BuildFoldersLine, StringComparison.Ordinal)).ShouldBe(1);
        // The project's settings are in its sqlsource.json and its file's header, and no line holds a setting.
        lines.ShouldAllBe(line =>
            !line.StartsWith("Property.", StringComparison.Ordinal)
            && !line.StartsWith("File.", StringComparison.Ordinal)
        );
    }

    // The line is written only when the property is true, which MSBuild compares ignoring case, and right after the
    // folders of the build.  Without it the manifest is what it was.
    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    public async Task WriteManifest_UnreleasedEnginesOn_HasItsLineAfterTheBuildFolders(string value)
    {
        var lines = await _fixtures.WriteManifestAsync(_fixtures.Copy("Single"), "SqlSourceUnreleasedEngines=" + value);

        lines[5].ShouldStartWith(BuildFoldersLine);
        lines[6].ShouldBe("SqlSourceUnreleasedEngines=true");
        lines.Count(line => line.StartsWith("SqlSourceUnreleasedEngines=", StringComparison.Ordinal)).ShouldBe(1);
        var read = ManifestReader.Read(string.Join('\n', lines));
        read.Succeeded.ShouldBeTrue(read.Failure);
        read.Value.ShouldNotBeNull().Unreleased.On.ShouldBeTrue();
    }

    [Theory]
    [InlineData("false")]
    [InlineData("")]
    [InlineData("yes")]
    public async Task WriteManifest_UnreleasedEnginesNotTrue_HasNoLineForIt(string value)
    {
        var lines = await _fixtures.WriteManifestAsync(_fixtures.Copy("Single"), "SqlSourceUnreleasedEngines=" + value);

        lines.ShouldAllBe(line => !line.StartsWith("SqlSourceUnreleasedEngines", StringComparison.Ordinal));
    }

    // The switch the generator reads: the SDK writes the property into the options file the compiler is given as
    // "build_property.<Name> = <value>", and the compiler's parse of that file trims the value and cuts it at the
    // first ";" or "#".  A value of several lines is written as it is, and its first line is the value.
    private static UnreleasedEngines GeneratorReads(string value)
    {
        var text = "is_global = true\nbuild_property.SqlSourceUnreleasedEngines = " + value + "\n";
        var config = AnalyzerConfig.Parse(text, "/obj/Project.GeneratedMSBuildEditorConfig.editorconfig");
        var options = AnalyzerConfigSet.Create(new[] { config }).GlobalConfigOptions.AnalyzerOptions;
        return UnreleasedEngines.Of(
            options.TryGetValue("build_property.sqlsourceunreleasedengines", out var read) ? read : null
        );
    }

    // The tool must plan with the switch the generator parses with, whatever the project writes: a value the
    // compiler trims, or cuts at a ";" or a "#", is read by the generator as it is read after that.
    [Theory]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData(" true ", true)]
    [InlineData("true ", true)]
    [InlineData("true #x", true)]
    [InlineData("true;x", true)]
    [InlineData("yes", false)]
    [InlineData("false", false)]
    [InlineData("", false)]
    [InlineData("\ntrue\n", false)]
    [InlineData("true\nx", true)]
    public async Task WriteManifest_UnreleasedEnginesOfAnyForm_IsOnAsTheGeneratorReadsIt(string value, bool on)
    {
        GeneratorReads(value).On.ShouldBe(on);

        // A ";" on the command line separates properties, so it is given escaped, as %3B.
        var lines = await _fixtures.WriteManifestAsync(
            _fixtures.Copy("Single"),
            "SqlSourceUnreleasedEngines=" + value.Replace(";", "%3B", StringComparison.Ordinal)
        );

        lines.Contains("SqlSourceUnreleasedEngines=true").ShouldBe(on);
    }

    // The SDK adds the constants of the framework only on the way to a compile, so the manifest target depends on
    // that step, AddImplicitDefineConstants.  Without them the tool would not find an attribute under
    // "#if NET8_0_OR_GREATER".
    [Fact]
    public async Task WriteManifest_ProjectWithOneFramework_HasTheConstantsOfItsFramework()
    {
        var constants = Constants(await _fixtures.WriteManifestAsync(_fixtures.Copy("Single")));

        // Not DEBUG: MSBuild reads the environment for its properties, and a machine that has a variable named
        // Configuration, as the workflow of this repository has, evaluates the project in that configuration.
        constants.ShouldContain("TRACE");
        constants.ShouldContain("NET10_0");
        constants.ShouldContain("NET8_0_OR_GREATER");
        constants.ShouldAllBe(constant => constant.Length > 0);
    }

    // A line break inside a value would end its line of the manifest, and the next line would have no key.
    [Fact]
    public async Task WriteManifest_ConstantsWrittenOverSeveralLines_AreOnOneLine()
    {
        var lines = await _fixtures.WriteManifestAsync(_fixtures.Copy("Constants"));

        lines.ShouldAllBe(line => line.Contains('='));
        var constants = lines.Single(line => line.StartsWith("DefineConstants=", StringComparison.Ordinal));
        constants.ShouldContain("FEATURE_A");
        constants.ShouldContain("FEATURE_B FEATURE_C");
        constants.ShouldContain("NET10_0");
    }

    // The SDK makes a Using item a global using only on the way to a compile, in a file under obj that no Compile line
    // names, so the manifest lists each with an alias, last.  A namespace or a static import is no alias.
    [Fact]
    public async Task WriteManifest_UsingItemsWithAnAlias_AreListedLast()
    {
        var project = _fixtures.Copy("Single");
        var text = await File.ReadAllTextAsync(project, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            project,
            text.Replace(
                "</PropertyGroup>",
                """
                </PropertyGroup>
                <ItemGroup>
                    <Using Include="SqlSource.SqlSourceGenerateAttribute" Alias="Gen" />
                    <Using Include="System.Text" />
                    <Using Include="System.Math" Static="true" />
                    <Using Include="System.Text.Json" Alias="Json" />
                </ItemGroup>
                """,
                StringComparison.Ordinal
            ),
            TestContext.Current.CancellationToken
        );

        var lines = await _fixtures.WriteManifestAsync(project);

        lines[^2..]
            .ShouldBe(["UsingAlias=Gen=SqlSource.SqlSourceGenerateAttribute", "UsingAlias=Json=System.Text.Json"]);
        lines.Count(line => line.StartsWith("UsingAlias=", StringComparison.Ordinal)).ShouldBe(2);
    }

    [Fact]
    public async Task WriteManifest_NoFileNamed_WritesOneUnderObj()
    {
        var project = _fixtures.Copy("Single");
        var obj = Path.Combine(Path.GetDirectoryName(project)!, "obj");

        var (exitCode, output) = await FixtureProjects.RunMSBuildAsync(project, ["-t:SqlSourceWriteManifest"]);

        exitCode.ShouldBe(0, output);
        // In the folder of the configuration and the framework, whichever configuration the machine evaluates in.
        var file = Directory
            .GetFiles(obj, "App.csproj.SqlSource.manifest", SearchOption.AllDirectories)
            .ShouldHaveSingleItem();
        Path.GetFileName(Path.GetDirectoryName(file)).ShouldBe("net10.0");
        (await File.ReadAllLinesAsync(file, TestContext.Current.CancellationToken))[0].ShouldBe("SqlSourceManifest=2");
    }

    [Fact]
    public async Task WriteManifest_FileNamed_WritesNothingIntoTheProject()
    {
        var project = _fixtures.Copy("Single");

        _ = await _fixtures.WriteManifestAsync(project);

        Directory.Exists(Path.Combine(Path.GetDirectoryName(project)!, "obj")).ShouldBeFalse();
        Directory.Exists(Path.Combine(Path.GetDirectoryName(project)!, "bin")).ShouldBeFalse();
    }

    // A project with several frameworks has no target of the package until it is given one of them.
    [Fact]
    public async Task WriteManifest_SeveralFrameworksAndNoneGiven_Fails()
    {
        var (exitCode, output) = await FixtureProjects.RunMSBuildAsync(
            _fixtures.Copy("Multi"),
            ["-t:SqlSourceWriteManifest"]
        );

        exitCode.ShouldNotBe(0);
        output.ShouldContain("MSB4057");
    }

    // The manifest is the given framework's: what the project lists for another alone is not in it.
    [Fact]
    public async Task WriteManifest_SeveralFrameworksAndTheFirstGiven_IsTheManifestOfThatFramework()
    {
        var project = _fixtures.Copy("Multi");
        var folder = Path.GetDirectoryName(project)!;

        var lines = await _fixtures.WriteManifestAsync(project, "TargetFramework=net8.0");

        lines.ShouldContain("TargetFramework=net8.0");
        Constants(lines).ShouldContain("NET8_0");
        Constants(lines).ShouldNotContain("NET10_0");
        lines
            .Where(line => line.StartsWith("File=", StringComparison.Ordinal))
            .ShouldBe(["File=" + Path.Combine(folder, "Queries", "Users.sql")]);
        lines
            .Where(line => line.StartsWith("Compile=", StringComparison.Ordinal))
            .ShouldBe(["Compile=" + Path.Combine(folder, "Queries.cs")]);
    }

    // The fixture's target hooks SqlSourceListFiles, which the manifest's target depends on first.
    [Fact]
    public async Task WriteManifest_FileAddedByATargetThatHooksSqlSourceListFiles_IsListed()
    {
        var project = _fixtures.Copy("LateFile");
        var folder = Path.GetDirectoryName(project)!;

        var lines = await _fixtures.WriteManifestAsync(project);

        lines.ShouldContain("File=" + Path.Combine(folder, "Generated", "Late.sql"));
        lines.ShouldContain("File=" + Path.Combine(folder, "Queries", "Users.sql"));
    }

    // TD-0025: the target runs no hook of a build.
    [Fact]
    public async Task WriteManifest_FileAddedByATargetThatHooksTheBuild_IsNotListed()
    {
        var project = _fixtures.Copy("BuildHookFile");
        var folder = Path.GetDirectoryName(project)!;

        var lines = await _fixtures.WriteManifestAsync(project);

        lines
            .Where(line => line.StartsWith("File=", StringComparison.Ordinal))
            .ShouldBe(["File=" + Path.Combine(folder, "Queries", "Users.sql")]);
    }

    [Fact]
    public async Task WriteManifest_ProjectThatListsItsOwnFiles_HoldsTheFilesItLists()
    {
        var project = _fixtures.Copy("OwnFiles");
        var folder = Path.GetDirectoryName(project)!;

        var lines = await _fixtures.WriteManifestAsync(project);

        lines
            .Where(line => line.StartsWith("File=", StringComparison.Ordinal))
            .ShouldBe([
                "File=" + Path.Combine(folder, "Queries", "One.sql"),
                "File=" + Path.Combine(folder, "Queries", "Two.sql"),
            ]);
    }

    // Every sqlsource.json above a .sql file or a Compile item, to the top of the drive, and none in a folder that
    // holds neither: above the project, in its folder and below, beside a .sql file linked from outside the folder,
    // beside a C# file, and beside a .sql file that a target adds from the hook the package names.  The project
    // lists the one above it itself, by a relative path, and it is listed once.  The lines come after the File lines
    // and before the Compile lines.
    [Fact]
    public async Task WriteManifest_SettingsFilesAboveTheFiles_AreListedBetweenTheSqlFilesAndTheCompileFiles()
    {
        var project = _fixtures.Copy("SettingsFiles", "App/App.csproj");
        var fixture = Path.GetDirectoryName(Path.GetDirectoryName(project))!;

        var lines = await _fixtures.WriteManifestAsync(project);

        lines
            .Where(line => line.StartsWith("Settings=", StringComparison.Ordinal))
            .ShouldBe(
                [
                    .. SettingsFileSearchTests.Found.Select(file =>
                        "Settings=" + Path.Combine(fixture, file.Replace('/', Path.DirectorySeparatorChar))
                    ),
                ],
                ignoreOrder: true
            );
        var settings = Array.FindIndex(lines, line => line.StartsWith("Settings=", StringComparison.Ordinal));
        settings.ShouldBe(Array.FindLastIndex(lines, line => line.StartsWith("File=", StringComparison.Ordinal)) + 1);
        Array
            .FindLastIndex(lines, line => line.StartsWith("Settings=", StringComparison.Ordinal))
            .ShouldBe(Array.FindIndex(lines, line => line.StartsWith("Compile=", StringComparison.Ordinal)) - 1);
    }

    // MSBuild splits a list at a semicolon and reads "%41" as "A".  A path is none of its lists.
    [Fact]
    public async Task WriteManifest_PathsWithCharactersThatMSBuildReads_AreListedWhole()
    {
        const string Odd = "q;=%41 'é";
        var project = _fixtures.Copy("OddPaths");
        var folder = Path.Combine(Path.GetDirectoryName(project)!, Odd);

        var lines = await _fixtures.WriteManifestAsync(project);

        lines.ShouldContain("File=" + Path.Combine(folder, "a;b=c%41 'é.sql"));
        lines.ShouldContain("Settings=" + Path.Combine(folder, "sqlsource.json"));
        lines.ShouldContain("Compile=" + Path.Combine(folder, "a;b=c%41 'é.cs"));
    }

    // A package that ships C# files as content adds Compile items under the folder NuGet restored it to, and their
    // chain would climb past the project's root file, so the line holds the NuGet package folders too: the global
    // packages folder, NuGetPackageRoot, once, though NuGetPackageFolders names it as well, and each fallback folder
    // of NuGetPackageFolders, which the targets split at its ;, with a # that they escape.  A restore writes both
    // properties into a file under obj that the project imports; without one they have no value.
    [Fact]
    public async Task WriteManifest_RestoredProject_HoldsTheNuGetPackageFolders()
    {
        var project = _fixtures.Copy("Single");
        var packages = _fixtures.PathOf("Packages") + Path.DirectorySeparatorChar;
        var fallback = _fixtures.PathOf("Fallback#1");
        var other = _fixtures.PathOf("Fallback 2");
        var (exitCode, output) = await FixtureProjects.RunMSBuildAsync(
            project,
            ["-t:Restore", $"-p:RestorePackagesPath={packages}", $"-p:RestoreFallbackFolders={fallback}%3B{other}"]
        );
        exitCode.ShouldBe(0, output);

        var value = await BuildFoldersValueOfAsync(project);

        value.ShouldContain("Fallback%231" + Path.DirectorySeparatorChar);
        var folders = BuildFolders.Of(value).Folders;
        folders.Count(folder => folder == SqlPath.Normalize(packages)).ShouldBe(1);
        folders.ShouldContain(SqlPath.Normalize(fallback + Path.DirectorySeparatorChar));
        folders.ShouldContain(SqlPath.Normalize(other + Path.DirectorySeparatorChar));
    }

    // Before a restore, NuGet has set neither property, and the line holds only the folders the build writes into,
    // all in the project's folder, and no empty entry: an empty property would be made the project's folder itself,
    // which holds every file of the project.
    [Fact]
    public async Task WriteManifest_ProjectNeverRestored_HoldsNoPackageFolder()
    {
        var project = _fixtures.Copy("Single");
        var folder = SqlPath.Normalize(Path.GetDirectoryName(project)!).ShouldNotBeNull();

        var value = await BuildFoldersValueOfAsync(project);

        value.ShouldNotContain("||");
        value.ShouldNotEndWith("|");
        var folders = BuildFolders.Of(value).Folders;
        folders.ShouldNotBeEmpty();
        folders.ShouldNotContain(folder);
        folders.ShouldAllBe(path => SqlPath.IsInFolder(path, folder));
    }

    // The tool reads the folders of the build from the manifest as the generator reads them from the compiler's
    // options: the line holds the obj and bin folders of the project.  The folder of the project holds a semicolon,
    // "%41" that MSBuild would read as "A", an equals sign, a quote and an accented letter.  The target escapes the
    // folder's %, |, # and ;, and the manifest line then writes the property through Escape, which WriteLinesToFile
    // undoes, so the line holds the target's escapes and BuildFolders decodes them.
    [Fact]
    public async Task WriteManifest_BuildFoldersOfAnOddPath_DecodeToTheRealFolders()
    {
        var project = _fixtures.Copy("OddPaths", folder: "q;=%41 'é");
        var folder = Path.GetDirectoryName(project)!;

        var folders = await BuildFoldersOfAsync(project);

        folders.ShouldContain(SqlPath.Normalize(Path.Combine(folder, "obj") + Path.DirectorySeparatorChar));
        folders.ShouldContain(SqlPath.Normalize(Path.Combine(folder, "bin") + Path.DirectorySeparatorChar));
    }
}
