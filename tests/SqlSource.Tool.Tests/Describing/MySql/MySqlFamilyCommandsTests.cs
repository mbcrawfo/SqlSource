using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Shouldly;
using SqlSource.Repository;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The one maker of a command: a text reaches the server only through MySqlFamilyConnection, which prepares a user's
// text and every own command that carries a value.  A command made elsewhere in the describer would go around it.
public sealed partial class MySqlFamilyCommandsTests
{
    [GeneratedRegex(@"\bMySqlCommand\b", RegexOptions.CultureInvariant)]
    private static partial Regex Command();

    [Fact]
    public void Files_OfTheDescriber_NameMySqlCommandOnlyInTheConnection()
    {
        var folder = Path.Combine(RepositoryRoot.Path(), "src", "SqlSource.Tool", "Describing", "MySql");
        var files = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories);
        files.ShouldContain(file => Path.GetFileName(file) == "MySqlFamilyConnection.cs");

        files
            .Where(file => Command().IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ShouldBe(["MySqlFamilyConnection.cs"]);
    }
}
