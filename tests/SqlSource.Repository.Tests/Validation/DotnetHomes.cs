using System;
using System.Collections.Generic;
using System.Linq;

namespace SqlSource.Repository.Tests.Validation;

/// <summary>
/// What lets the first run of <c>dotnet</c> in a home of a script's own write outside that home.  Only
/// <c>use_dotnet_home</c> of <c>tools/platform.sh</c> sets a home, with the writes turned off before it, so any other
/// line of a script that names a home, comments aside, is a violation, and so is another text of the function.
/// </summary>
internal static class DotnetHomes
{
    private const string Helper = "tools/platform.sh";

    // USERPROFILE is the home on Windows when DOTNET_CLI_HOME is not set.
    private static readonly string[] Homes = ["DOTNET_CLI_HOME", "USERPROFILE"];
    private static readonly string[] Function =
    [
        "use_dotnet_home() {",
        "    export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=0",
        "    export DOTNET_GENERATE_ASPNET_CERTIFICATE=0",
        "    DOTNET_CLI_HOME=\"$(native_path \"$1\")\" && export DOTNET_CLI_HOME",
        "}",
    ];

    public static IReadOnlyList<string> Violations(string path, string text)
    {
        var violations = new List<string>();
        var lines = text.Split('\n')
            .Select((line, index) => (Number: index + 1, Text: line.TrimEnd('\r')))
            .Where(line => !line.Text.TrimStart().StartsWith('#'))
            .ToList();
        if (path == Helper)
        {
            var start = lines.FindIndex(line => line.Text == Function[0]);
            if (lines.Skip(start).Take(Function.Length).Select(line => line.Text).SequenceEqual(Function))
            {
                lines.RemoveRange(start, Function.Length);
            }
            else
            {
                violations.Add($"{path}: use_dotnet_home is not the function that turns off the writes of a first run");
            }
        }

        violations.AddRange(
            lines
                .Where(line => Homes.Any(home => line.Text.Contains(home, StringComparison.Ordinal)))
                .Select(line =>
                    $"{path}:{line.Number}: a home of dotnet not set by use_dotnet_home: {line.Text.Trim()}"
                )
        );
        return violations;
    }
}
