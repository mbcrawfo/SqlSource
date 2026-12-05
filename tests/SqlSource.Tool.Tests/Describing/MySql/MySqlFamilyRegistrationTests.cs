using System;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The released host registers the family's describer for each of its dialects, whatever the switch: the host is made
// before a project, which holds the switch, is read.  With the switch off the plan gives no query of the two dialects
// a describer, so a run over such a file is what it was before the describers were registered: SQLSRC209, since a
// repository needs each query described and the dialect has no database to ask.
public sealed class MySqlFamilyRegistrationTests
{
    [Theory]
    [InlineData("mysql")]
    [InlineData("mariadb")]
    public void CreateDescribers_DialectOfTheFamily_FindsTheFamilysDescriber(string name)
    {
        SqlDialectName.TryParse(name, out var choice).ShouldBeTrue();
        var dialect = choice.Dialect;

        ToolHost.CreateDescribers().Find(dialect).ShouldBeOfType<MySqlFamilyDescriber>().Dialect.ShouldBe(dialect);
    }

    [Theory]
    [InlineData("mysql")]
    [InlineData("mariadb")]
    public async Task Describe_FileOfTheFamilyUnderModelsWithTheSwitchOff_IsTheRunOfAHostWithNoDescriberAndOpensNothing(
        string dialect
    )
    {
        using var released = new CliRun { ReleasedDescribers = true };
        using var none = new CliRun();

        var withThem = await DescribeAsync(released, dialect);
        var without = await DescribeAsync(none, dialect);

        withThem.ShouldBe(without);
        released.Capture.Calls.ShouldBeEmpty();
        // What a run over such a file has always reported: the dialect has no database to ask.
        withThem.Error.ShouldContain("error SQLSRC209: ", Case.Sensitive);
    }

    // A run of "describe" over one file of the dialect in the folder Models, claimed by a type beside it, with a
    // connection for the run's one database.
    private static async Task<CliResult> DescribeAsync(CliRun run, string dialect)
    {
        var project = new TestProject(run.Folder, directory: "");
        project.Settings["dialect"] = dialect;
        _ = project.AddSource("Models/Queries.cs", Plans.Type);
        _ = project.AddSql("Models/Users.sql", "-- name: GetUsers\nSELECT id FROM users;\n");
        _ = project.AnsweredBy(run.Processes);
        run.Environment["SQLSOURCE_CONNECTION"] = Secrets.Connection;
        var result = await run.RunAsync("describe");
        return result with
        {
            Out = result.Out.Replace(run.Folder.Path, "<folder>", StringComparison.Ordinal),
            Error = result.Error.Replace(run.Folder.Path, "<folder>", StringComparison.Ordinal),
        };
    }
}
