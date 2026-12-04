using System;
using System.Collections.Immutable;
using System.Globalization;
using SqlSource.Parsing;

namespace SqlSource.Tool.Projects;

/// <summary>
/// Reads a project manifest: lines of <c>key=value</c>, where the key ends at the first <c>=</c> and the value is
/// the rest of the line as it is.
/// </summary>
/// <remarks>
/// The format is a contract with <c>build/SqlSource.targets</c> of the package, which may be of another version than
/// the tool.  So a key that is not known is passed over, and so is an empty line: both are how a later package adds
/// to the format.  A manifest of another version is not read at all: version 1 held the settings of the project and
/// of each file, as <c>Property.</c> and <c>File.</c> lines, which this tool would read as setting nothing.
/// </remarks>
internal static class ManifestReader
{
    /// <summary>The version of the format that this reader reads.</summary>
    public const string Version = "2";

    private const string VersionKey = "SqlSourceManifest";

    // What the compiler separates constants at.  The target puts the value on one line, so a constant that a
    // project wrote on a line of its own has a space before it.
    private static readonly char[] ConstantSeparators = [';', ',', ' ', '\t'];

    /// <summary>
    /// The manifest, or why the text is not one, as the end of a sentence.
    /// </summary>
    /// <param name="text">The text of the file.</param>
    public static Outcome<ProjectManifest, string> Read(string text)
    {
        // WriteLinesToFile writes none, but an editor or a copy may add one.
        var rest = text.AsSpan().TrimStart('﻿');

        string? project = null;
        var targetFramework = "";
        var langVersion = "";
        var constants = "";
        var buildFolders = "";
        var unreleased = UnreleasedEngines.Off;
        var files = ImmutableArray.CreateBuilder<string>();
        var settingsFiles = ImmutableArray.CreateBuilder<string>();
        var compileFiles = ImmutableArray.CreateBuilder<string>();
        var usingAliases = ImmutableArray.CreateBuilder<UsingAlias>();

        var number = 0;
        while (TryReadLine(ref rest, out var line))
        {
            number++;
            if (number == 1)
            {
                if (!IsVersionLine(line, out var reason))
                {
                    return No(reason);
                }

                continue;
            }

            if (line.IsEmpty)
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator < 0)
            {
                return No(string.Create(CultureInfo.InvariantCulture, $"line {number} has no '='"));
            }

            var value = line[(separator + 1)..].ToString();
            switch (line[..separator])
            {
                case "Project":
                    project = value;
                    break;
                case "TargetFramework":
                    targetFramework = value;
                    break;
                case "LangVersion":
                    langVersion = value;
                    break;
                case "DefineConstants":
                    constants = value;
                    break;
                case "SqlSourceBuildFolders":
                    buildFolders = value;
                    break;
                case UnreleasedEngines.PropertyName:
                    unreleased = UnreleasedEngines.Of(value);
                    break;
                case "File":
                    files.Add(value);
                    break;
                case "Settings":
                    settingsFiles.Add(value);
                    break;
                case "Compile":
                    compileFiles.Add(value);
                    break;
                case "UsingAlias":
                    // alias=type.  An alias is an identifier and holds no "=", and a value without one names
                    // nothing the compiler would accept, so it is passed over.
                    var at = value.IndexOf('=', StringComparison.Ordinal);
                    if (at > 0)
                    {
                        usingAliases.Add(new UsingAlias(value[..at].Trim(), value[(at + 1)..].Trim()));
                    }

                    break;
                default:
                    // A key of a later package, or a Property. or File. line, which no package of version 2 writes.
                    break;
            }
        }

        if (number == 0)
        {
            return No("it is empty");
        }

        if (string.IsNullOrEmpty(project))
        {
            return No("it names no project");
        }

        return Outcome<ProjectManifest, string>.Of(
            new ProjectManifest
            {
                ProjectPath = project,
                TargetFramework = targetFramework,
                LangVersion = langVersion,
                DefineConstants =
                [
                    .. constants.Split(
                        ConstantSeparators,
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    ),
                ],
                BuildFolders = buildFolders,
                Unreleased = unreleased,
                Files = files.ToImmutable(),
                SettingsFiles = settingsFiles.ToImmutable(),
                CompileFiles = compileFiles.ToImmutable(),
                UsingAliases = usingAliases.ToImmutable(),
            }
        );
    }

    private static Outcome<ProjectManifest, string> No(string reason) =>
        Outcome<ProjectManifest, string>.Failed(reason);

    private static bool IsVersionLine(ReadOnlySpan<char> line, out string reason)
    {
        const string Prefix = VersionKey + "=";
        if (!line.StartsWith(Prefix, StringComparison.Ordinal))
        {
            reason = $"its first line is not '{Prefix}{Version}'";
            return false;
        }

        var version = line[Prefix.Length..];
        if (!version.SequenceEqual(Version))
        {
            reason =
                $"it has version '{version}' of the format and this tool reads version {Version}.  "
                + "The SqlSource package and the sqlsource tool are out of step: update the older one";
            return false;
        }

        reason = "";
        return true;
    }

    // The next line, without its line break: "\n", or "\r\n" as MSBuild writes it on Windows.
    private static bool TryReadLine(ref ReadOnlySpan<char> rest, out ReadOnlySpan<char> line)
    {
        if (rest.IsEmpty)
        {
            line = default;
            return false;
        }

        var end = rest.IndexOf('\n');
        if (end < 0)
        {
            line = rest;
            rest = default;
        }
        else
        {
            line = rest[..end];
            rest = rest[(end + 1)..];
        }

        if (!line.IsEmpty && line[^1] == '\r')
        {
            line = line[..^1];
        }

        return true;
    }
}
