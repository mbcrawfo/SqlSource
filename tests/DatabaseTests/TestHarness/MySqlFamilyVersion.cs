using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SqlSource.DatabaseTests.TestHarness;

// A MySQL or MariaDB server's version, read from the text it reports, and the check that a server is the one its
// image's tag names.  The harness's own reading, apart from the describer's, since the harness references nothing of
// the tool.  MySQL's hotfix part, the fourth number of `mysql:9.7.4.1`, is in `@@version_with_update`, which
// EngineImage.MySql.VersionSql reads and the registry records, and not in VERSION() or the handshake.
internal readonly partial record struct MySqlFamilyVersion(int Major, int Minor, int Patch, bool IsMariaDb)
{
    // The tag of a MySQL image names its patch, and its hotfix part where the build has one.
    public const string MySqlTag = @"^\d+\.\d+\.\d+(\.\d+)?$";

    // The tag of a MariaDB image names its patch.
    public const string MariaDbTag = @"^\d+\.\d+\.\d+$";

    // MariaDB's handshake before 11.0 reports `5.5.5-10.11.20-MariaDB-ubu2204`.
    private const string HandshakePrefix = "5.5.5-";

    // The text of the engine's VersionSql or the handshake's.  Whether the server is MariaDB is whether the rest of
    // the text holds `MariaDB`; the rest is otherwise ignored.
    public static MySqlFamilyVersion Parse(string serverText)
    {
        var text =
            serverText.StartsWith(HandshakePrefix, StringComparison.Ordinal)
            && serverText.Length > HandshakePrefix.Length
            && char.IsAsciiDigit(serverText[HandshakePrefix.Length])
                ? serverText[HandshakePrefix.Length..]
                : serverText;

        var match = LeadingVersion().Match(text);
        if (!match.Success)
        {
            throw new FormatException(
                $"The server's version '{serverText}' does not start with <major>.<minor>.<patch>."
            );
        }

        return new MySqlFamilyVersion(
            Number(match.Groups[1]),
            Number(match.Groups[2]),
            Number(match.Groups[3]),
            text[match.Length..].Contains("MariaDB", StringComparison.Ordinal)
        );
    }

    // The first three numbers of the image's tag; a fourth, MySQL's hotfix part, is ignored.
    public static (int Major, int Minor, int Patch) OfTag(string image)
    {
        var match = LeadingVersion().Match(EngineImage.TagOf(image));
        return match.Success
            ? (Number(match.Groups[1]), Number(match.Groups[2]), Number(match.Groups[3]))
            : throw new FormatException($"The tag of '{image}' does not start with <major>.<minor>.<patch>.");
    }

    // Each way the server of the image is not the one its tag names, one line each; none for the right server.
    public static IReadOnlyList<string> ProblemsOf(
        EngineImage engine,
        string image,
        string serverText,
        string pinnedTag,
        bool servesMariaDb
    )
    {
        var problems = new List<string>();
        if (!Regex.IsMatch(EngineImage.TagOf(image), pinnedTag, RegexOptions.CultureInvariant))
        {
            problems.Add($"The tag of '{image}' is not of the form {pinnedTag}.");
        }

        var recorded = engine.VersionOf(image);
        if (recorded is null)
        {
            problems.Add($"The registry names no {engine.Product} image '{image}'.");
        }
        else if (!string.Equals(serverText, recorded, StringComparison.Ordinal))
        {
            problems.Add($"The server of '{image}' reports '{serverText}', and the registry records '{recorded}'.");
        }

        MySqlFamilyVersion server;
        try
        {
            server = Parse(serverText);
        }
        catch (FormatException exception)
        {
            problems.Add(exception.Message);
            return problems;
        }

        if (LeadingVersion().IsMatch(EngineImage.TagOf(image)))
        {
            var tag = OfTag(image);
            if ((server.Major, server.Minor, server.Patch) != tag)
            {
                problems.Add(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"The server of '{image}' is {server.Major}.{server.Minor}.{server.Patch}, and its tag names "
                            + $"{tag.Major}.{tag.Minor}.{tag.Patch}."
                    )
                );
            }
        }

        if (server.IsMariaDb != servesMariaDb)
        {
            problems.Add(
                servesMariaDb
                    ? $"The server of '{image}' is not MariaDB, and the image is MariaDB's."
                    : $"The server of '{image}' is MariaDB, and the image is MySQL's."
            );
        }

        return problems;
    }

    // Whether the server is older than that major and minor: MariaDB's lines differ within a major, as 11.4 and 11.8.
    public bool IsBelow(int major, int minor) => Major < major || (Major == major && Minor < minor);

    private static int Number(Group group) => int.Parse(group.Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^(\d+)\.(\d+)\.(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingVersion();
}
