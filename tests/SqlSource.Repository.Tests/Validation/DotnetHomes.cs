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
internal static partial class DotnetHomes
{
    // Both are on unless their variable says otherwise, which is exported, since any later run may be the home's first.
    private static readonly string[] MustBeOff =
    [
        "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH",
        "DOTNET_GENERATE_ASPNET_CERTIFICATE",
    ];

    public static IReadOnlyList<string> Violations(string path, string text)
    {
        var violations = new List<string>();
        var off = new HashSet<string>(StringComparer.Ordinal);
        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (line.StartsWith('#'))
            {
                continue;
            }

            if (ExportedOff().Match(line) is { Success: true } exported)
            {
                _ = off.Add(exported.Groups["name"].Value);
            }

            if (!SetsHome().IsMatch(line))
            {
                continue;
            }

            violations.AddRange(
                MustBeOff
                    .Where(name => !off.Contains(name))
                    .Select(name => $"{path}:{index + 1}: no 'export {name}=0' before it: {line}")
            );
        }

        return violations;
    }

    [GeneratedRegex(@"^export\s+(?<name>[A-Za-z_]\w*)=(?<quote>['""]?)(?:0|false)\k<quote>(?:\s|$)")]
    private static partial Regex ExportedOff();

    // USERPROFILE is the home on Windows when DOTNET_CLI_HOME is not set.
    [GeneratedRegex(@"(?:^|[\s;&|(])(?:DOTNET_CLI_HOME|USERPROFILE)=")]
    private static partial Regex SetsHome();
}
