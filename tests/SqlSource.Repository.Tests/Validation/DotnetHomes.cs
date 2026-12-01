using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SqlSource.Repository.Tests.Validation;

/// <summary>
/// The lines of a shell script, read one by one, that give <c>dotnet</c> a home of its own before the script turned
/// off what the first run of <c>dotnet</c> in a home writes outside it: it adds the home's tools folder to the user's
/// <c>Path</c> on Windows, and creates the HTTPS development certificate of a user who has none.
/// </summary>
/// <remarks>
/// A variable is off from an <c>export</c> of it that is a whole line at the left margin, where <c>shfmt</c> leaves
/// nothing of an <c>if</c>, a function or a subshell, to the next line that names it in any other way.
/// </remarks>
internal static partial class DotnetHomes
{
    // Both are on unless their variable says otherwise, and exported, since any later run may be the home's first.
    private static readonly string[] MustBeOff =
    [
        "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH",
        "DOTNET_GENERATE_ASPNET_CERTIFICATE",
    ];

    public static IReadOnlyList<string> Violations(string path, string text)
    {
        var violations = new List<string>();
        var off = new HashSet<string>(StringComparer.Ordinal);
        string? heredocEnd = null;
        foreach (var (number, line) in LogicalLines(text))
        {
            if (heredocEnd is not null && line.Trim() == heredocEnd)
            {
                heredocEnd = null;
                continue;
            }

            if (line.TrimStart().StartsWith('#'))
            {
                continue;
            }

            if (heredocEnd is null && ExportedOff().Match(line) is { Success: true } exported)
            {
                _ = off.Add(exported.Groups["name"].Value);
            }
            else
            {
                _ = off.RemoveWhere(name => line.Contains(name, StringComparison.Ordinal));
            }

            // A heredoc's text may be a script that is run, so a home is looked for there too.
            if (SetsHome().IsMatch(line))
            {
                var empty = EmptyEnvironment().IsMatch(line);
                violations.AddRange(
                    MustBeOff
                        .Where(name => empty || !off.Contains(name))
                        .Select(name => $"{path}:{number}: no 'export {name}=0' before it: {line.Trim()}")
                );
            }

            if (heredocEnd is null && HeredocStart().Match(line) is { Success: true } heredoc)
            {
                heredocEnd = heredoc.Groups["end"].Value;
            }
        }

        return violations;
    }

    // The lines of a script, those that end in a backslash joined with the next, each with the number of its first.
    private static IEnumerable<(int Number, string Line)> LogicalLines(string text)
    {
        var lines = text.Split('\n');
        var index = 0;
        while (index < lines.Length)
        {
            var number = index + 1;
            var line = lines[index++].TrimEnd('\r');
            while (line.EndsWith('\\') && !line.TrimStart().StartsWith('#') && index < lines.Length)
            {
                line = line[..^1] + lines[index++].TrimEnd('\r');
            }

            yield return (number, line);
        }
    }

    [GeneratedRegex(@"^export (?<name>[A-Za-z_]\w*)=(?<quote>['""]?)(?:0|false)\k<quote>$")]
    private static partial Regex ExportedOff();

    // USERPROFILE is the home on Windows when DOTNET_CLI_HOME is not set.  The forms are an assignment, one that is
    // quoted whole, as in env "X=$y", the default of an expansion, as in ${X:=$y}, and printf -v, read and for.
    [GeneratedRegex(
        @"(?:^|[\s;&|(`""'])(?:DOTNET_CLI_HOME|USERPROFILE)\+?=|\$\{(?:DOTNET_CLI_HOME|USERPROFILE):?="
            + @"|\b(?:printf\s+-v|read\b.*?|for)\s+(?:DOTNET_CLI_HOME|USERPROFILE)\b"
    )]
    private static partial Regex SetsHome();

    // env with the option that leaves out the variables the script exported.
    [GeneratedRegex(@"\benv\s(?:.*\s)?(?:-|-[A-Za-z]*i[A-Za-z]*|--ignore-environment)\s")]
    private static partial Regex EmptyEnvironment();

    // Not the here-string <<<, which has no lines of its own.
    [GeneratedRegex(@"(?<!<)<<-?\s*['""]?(?<end>[A-Za-z_]\w*)")]
    private static partial Regex HeredocStart();
}
