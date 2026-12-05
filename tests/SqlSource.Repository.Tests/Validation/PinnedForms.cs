using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SqlSource.Repository.Tests.Validation;

// The pinned form of each engine's tags, as rule 5 of the root AGENTS.md states it: PostgreSQL's names a major and a
// minor, SQL Server's its cumulative update, with its GDR when the build has one, and its Ubuntu.  A pattern finds a
// tag inside prose, so it is bounded by what may not touch a tag: a name, a path or another version part.  A MySQL tag
// names its patch, and its hotfix part where the build has one, and a MariaDB tag its patch.  An engine of the registry
// adds its form here.
internal static partial class PinnedForms
{
    public static IReadOnlyDictionary<string, Regex> ByEngine { get; } =
        new Dictionary<string, Regex>
        {
            ["postgres"] = Postgres(),
            ["sqlserver"] = SqlServer(),
            ["mysql"] = MySql(),
            ["mariadb"] = MariaDb(),
        };

    // Whether the image is a whole tag of the engine's form.
    public static bool IsPinned(string engine, string image) =>
        ByEngine.TryGetValue(engine, out var form)
        && form.Match(image) is { Success: true, Index: 0 } match
        && match.Length == image.Length;

    // Every tag of any engine's form in the text, in order.
    public static IEnumerable<string> Find(string text) =>
        ByEngine
            .Values.SelectMany(form => form.Matches(text))
            .OrderBy(match => match.Index)
            .Select(match => match.Value);

    [GeneratedRegex(@"(?<![\w./:-])postgres:\d+\.\d+(?![\w-]|\.\d)")]
    private static partial Regex Postgres();

    [GeneratedRegex(
        @"(?<![\w./:-])mcr\.microsoft\.com/mssql/server:\d{4}-CU\d+(?:-GDR\d+)?-ubuntu-\d+\.\d+(?![\w-]|\.\d)"
    )]
    private static partial Regex SqlServer();

    [GeneratedRegex(@"(?<![\w./:-])mysql:\d+\.\d+\.\d+(?:\.\d+)?(?![\w-]|\.\d)")]
    private static partial Regex MySql();

    [GeneratedRegex(@"(?<![\w./:-])mariadb:\d+\.\d+\.\d+(?![\w-]|\.\d)")]
    private static partial Regex MariaDb();
}
