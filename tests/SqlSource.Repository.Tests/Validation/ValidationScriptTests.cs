using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests.Validation;

// pre-commit-validation.sh reads the engines from tools/test-scopes.txt, so an engine is added by a line of that file
// alone.  A name of an engine in the script's code would be a decision the file cannot change.
public sealed class ValidationScriptTests
{
    [Fact]
    public void Named_RepositoryEngines_AreNotInTheScript()
    {
        var script = File.ReadAllText(RepositoryRoot.Path("pre-commit-validation.sh"));

        TestScopes.Repository.Engines.Where(engine => Named(engine, script)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("first mysql_trigger", true)]
    [InlineData("step 'mysql tests'", true)]
    [InlineData("case tests/DatabaseTests/MySql/mysql/x.sql", false)]
    [InlineData("mysqlx=1", false)]
    [InlineData("# decides mysql", false)]
    public void Named_Line_IsTheNameStandingAlone(string line, bool named) => Named("mysql", line).ShouldBe(named);

    // Whether a line that is not a comment holds the name with no letter, digit or `/` on either side, so that a
    // variable such as mysql_trigger counts and a path does not.
    private static bool Named(string engine, string script) =>
        script
            .Split('\n')
            .Where(line => !line.TrimStart().StartsWith('#'))
            .Any(line => Regex.IsMatch(line, $"(?<![A-Za-z0-9/]){Regex.Escape(engine)}(?![A-Za-z0-9/])"));
}
