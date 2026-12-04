using System.Collections.Immutable;
using SqlSource.Parsing;

namespace SqlSource.Tool.Projects;

/// <summary>
/// What the compiler is given for one project, as the target <c>SqlSourceWriteManifest</c> of the package wrote it.
/// </summary>
/// <remarks>
/// A class and not a record: its collections would compare by reference, and nothing compares two manifests.
/// </remarks>
internal sealed class ProjectManifest
{
    /// <summary>The full path of the project file.</summary>
    public required string ProjectPath { get; init; }

    /// <summary>The framework the manifest was written for.  Empty for a project that is not of the SDK.</summary>
    public required string TargetFramework { get; init; }

    /// <summary>The project's <c>LangVersion</c> as MSBuild has it: empty, a number, or a word as latest is.</summary>
    public required string LangVersion { get; init; }

    /// <summary>The constants the project's code is compiled with.</summary>
    public required ImmutableArray<string> DefineConstants { get; init; }

    /// <summary>
    /// The folders the build writes C# files and its outputs into and the NuGet package folders, as the package's
    /// target escapes them and the compiler is given them: <c>BuildFolders.Of</c> reads it.  Empty when the manifest
    /// has no such line.
    /// </summary>
    public required string BuildFolders { get; init; }

    /// <summary>
    /// The project's <c>SqlSourceUnreleasedEngines</c>, which the generator reads from the same property.  Off when the
    /// manifest has no such line.
    /// </summary>
    public required UnreleasedEngines Unreleased { get; init; }

    /// <summary>
    /// The full paths of the <c>.sql</c> files of the project, as MSBuild gives them, in the order of its items.
    /// </summary>
    public required ImmutableArray<string> Files { get; init; }

    /// <summary>
    /// The full paths of the settings files the compiler is given, each <c>sqlsource.json</c> above a <c>.sql</c> file
    /// or a <c>Compile</c> item and any the project lists itself, once each, in the order of the manifest.
    /// </summary>
    public required ImmutableArray<string> SettingsFiles { get; init; }

    /// <summary>The full paths of the project's <c>Compile</c> items.</summary>
    public required ImmutableArray<string> CompileFiles { get; init; }

    /// <summary>
    /// The project's <c>Using</c> items with an <c>Alias</c>, which the SDK makes global usings only on the way to a
    /// compile, in the order of the manifest.  Empty for a manifest of an older package, which has no such line.
    /// </summary>
    public ImmutableArray<UsingAlias> UsingAliases { get; init; } = [];
}

/// <summary>A <c>Using</c> item of the project with an <c>Alias</c>: the alias's name and the type it names.</summary>
/// <param name="Name">The alias, as the item's metadata has it.</param>
/// <param name="Target">The item's identity, the name of the type or namespace, without <c>global::</c>.</param>
internal readonly record struct UsingAlias(string Name, string Target);
