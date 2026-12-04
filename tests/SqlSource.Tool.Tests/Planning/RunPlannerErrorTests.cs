using System;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis.Text;
using Shouldly;
using SqlSource.Diagnostics;
using SqlSource.Parsing;
using SqlSource.Testing;
using SqlSource.Tool.Planning;
using SqlSource.Tool.Reporting;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Planning;

// What is wrong with a plan: each error the planner reports of a project and its files, with its id, its place and
// what it does to the plan.
public sealed class RunPlannerErrorTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    // A project whose settings file gives the dialect, postgres unless a test names another, with one type that claims
    // the folder "Q".
    private TestProject Project(string name = "App", string dialect = "postgres")
    {
        var project = new TestProject(_folder, name);
        project.Settings["dialect"] = dialect;
        _ = project.AddSource("Queries.cs", Plans.TypeNamed("Queries", "Source = \"Q\""));
        return project;
    }

    [Fact]
    public void Plan_FileWithAParseError_ReportsItWhereTheGeneratorDoesAndPlansNoQuery()
    {
        var project = Project();
        var sql = project.AddSql("Q/Broken.sql", "-- name: One\nSELECT 'open\n");

        var result = Plans.Result(project);

        var error = result.Errors.ShouldHaveSingleItem();
        error.Descriptor.Id.ShouldBe("SQLSRC101");
        error.Path.ShouldBe(sql);
        error.Position.ShouldBe(new LinePosition(1, 7));
        var file = result.Plan.Files.ShouldHaveSingleItem();
        file.State.ShouldBe(PlannedFileState.HasParseErrors);
        file.Queries.ShouldBeEmpty();
    }

    // The tool describes the form without comments, so a keyword in braces in a kept comment, an error only for a
    // type that emits the form with comments, is not one of the plan: the file is planned and its query described.
    [Fact]
    public void Plan_ReservedTokenInAKeptComment_IsNoErrorAndTheFileIsPlanned()
    {
        var project = Project();
        _ = project.AddSql("Q/Kept.sql", "-- name: One\n-- generator: keep-comments\nSELECT 1; -- {{class}}\n");

        var result = Plans.Result(project);

        result.Errors.ShouldBeEmpty();
        var file = result.Plan.Files.ShouldHaveSingleItem();
        file.State.ShouldBe(PlannedFileState.Ready);
        var query = file.Queries.ShouldHaveSingleItem();
        query.Query.Name.ShouldBe("One");
        query.NeedsEntry.ShouldBeTrue();
    }

    // The generator parses a file it cannot read as empty.
    [Fact]
    public void Plan_ClaimedFileThatIsNotOnTheDisk_IsReportedAsAFileWithoutSql()
    {
        var project = Project();
        var gone = project.PathOf("Q/Gone.sql");
        project.ListSql(gone);

        var result = Plans.Result(project);

        var error = result.Errors.ShouldHaveSingleItem();
        error.Descriptor.Id.ShouldStartWith("SQLSRC1");
        error.Path.ShouldBe(gone);
        result.Plan.Files.ShouldHaveSingleItem().State.ShouldBe(PlannedFileState.HasParseErrors);
    }

    [Fact]
    public void Plan_AttributeArgumentThatIsNoLiteral_IsSqlsrc208AndItsTypeClaimsNothing()
    {
        var project = new TestProject(_folder);
        project.Settings["dialect"] = "postgres";
        _ = project.AddSource("A.cs", Plans.TypeNamed("A", "Source = Folder"));
        _ = project.AddSource("B.cs", Plans.TypeNamed("B", "Source = \"Other\""));
        _ = project.AddSql("One.sql", "SELECT 1;");
        var other = project.AddSql("Other/Two.sql", "SELECT 1;");

        var result = Plans.Result(project);

        result.Errors.ShouldHaveSingleItem().Descriptor.ShouldBe(ToolDiagnostics.AttributeArgumentNotLiteral);
        result.Plan.Files.Select(file => file.Path).ShouldBe([other]);
    }

    // The errors of a project come in one order, and before the errors of its files: the claims, then the settings
    // files, then the file, which is read as ansi and cannot be described.
    [Fact]
    public void Plan_ProjectWithEveryKindOfError_ReportsThemInOrder()
    {
        var project = Project(dialect: "ansi");
        _ = project.AddSource("Other.cs", Plans.TypeNamed("Other", "Source = Folder"));
        _ = project.AddSettings(
            "Q/sqlsource.json", /*lang=json,strict*/
            """{"unknown": 1}"""
        );
        _ = project.AddSql("Q/One.sql", "SELECT 1;");

        var result = Plans.Result(project);

        result.Errors.Select(error => error.Descriptor.Id).ShouldBe(["SQLSRC208", "SQLSRC016", "SQLSRC209"]);
    }

    private const string Name = "-- name: ";

    [Theory]
    [InlineData("ansi", "ansi")]
    [InlineData("sqlite", "sqlite")]
    [InlineData("cockroach", "cockroachdb")]
    public void Plan_QueryThatNeedsAnEntryUnderADialectThatCannotBeDescribed_IsSqlsrc209OnceForItsFile(
        string dialect,
        string canonical
    )
    {
        var project = Project(dialect: dialect);
        var sql = project.AddSql(
            "Q/Three.sql",
            "-- name: Plain\n-- output: sql\nSELECT 0;\n\n-- name: One\nSELECT 1;\n\n-- name: Two\nSELECT 2;\n"
        );

        var result = Plans.Result(project);

        // At the name of the first query that needs an entry, which is the second of the file.
        result.Errors.ShouldBe([
            ToolDiagnostic.At(
                ToolDiagnostics.OutputNeedsDescribableDialect,
                sql,
                new LinePosition(4, Name.Length),
                "repository",
                canonical
            ),
        ]);
        var file = result.Plan.Files.ShouldHaveSingleItem();
        file.State.ShouldBe(PlannedFileState.NotDescribable);
        file.Queries.Select(query => query.NeedsEntry).ShouldBe([false, true, true]);
    }

    // A pin for the unit that releases MySQL: it must not change before that unit's switch is on.  The dialect is
    // read, and the file is not describable.
    [Fact]
    public void Plan_QueryThatNeedsAnEntryUnderMysql_IsSqlsrc209WhileMysqlIsUnreleased()
    {
        var project = Project(dialect: "mysql");
        _ = project.AddSql("Q/One.sql", "-- name: One\nSELECT 1;\n");

        var result = Plans.Result(project);

        result.Errors.Select(error => error.Descriptor.Id).ShouldBe(["SQLSRC209"]);
        result.Plan.Files.ShouldHaveSingleItem().State.ShouldBe(PlannedFileState.NotDescribable);
    }

    // Under a manifest with the switch's line, a mysql or mariadb file is its own engine's, and is planned as a
    // postgres file is: Ready, with no SQLSRC209.
    [Theory]
    [InlineData("mysql")]
    [InlineData("mariadb")]
    public void Plan_QueryThatNeedsAnEntryUnderAnUnreleasedEngineWithTheSwitchOn_IsReady(string dialect)
    {
        var project = Project(dialect: dialect);
        project.Unreleased = true;
        _ = project.AddSql("Q/One.sql", "-- name: One\nSELECT 1;\n");

        var result = Plans.Result(project);

        result.Errors.ShouldBeEmpty();
        var file = result.Plan.Files.ShouldHaveSingleItem();
        file.State.ShouldBe(PlannedFileState.Ready);
        file.DialectChoice.Dialect.ShouldBe(Enum.Parse<SqlDialect>(dialect, ignoreCase: true));
    }

    [Fact]
    public void Plan_FileUnderADialectThatCannotBeDescribedWhoseQueriesAreAllSql_IsReady()
    {
        var project = Project(dialect: "ansi");
        _ = project.AddSql("Q/One.sql", "-- output: sql\n-- name: One\nSELECT 1;\n");

        var result = Plans.Result(project);

        result.Errors.ShouldBeEmpty();
        result.Plan.Files.ShouldHaveSingleItem().State.ShouldBe(PlannedFileState.Ready);
    }

    [Fact]
    public void Plan_FileNotUtf8WithAQueryThatNeedsAnEntry_IsSqlsrc271AtTheFileAndKeepsItsQueries()
    {
        var project = Project();
        var sql = project.AddSqlBytes("Q/One.sql", Encoding.Latin1.GetBytes("-- name: One\nSELECT 'café';\n"));

        var result = Plans.Result(project);

        result.Errors.ShouldBe([ToolDiagnostic.ForFile(ToolDiagnostics.FileNotUtf8, sql)]);
        var file = result.Plan.Files.ShouldHaveSingleItem();
        file.State.ShouldBe(PlannedFileState.NotUtf8);
        file.Queries.ShouldHaveSingleItem().NeedsEntry.ShouldBeTrue();
    }

    [Fact]
    public void Plan_FileNotUtf8WhoseQueriesNeedNoEntry_IsReadyWithNoError()
    {
        var project = Project();
        project.Settings["output"] = "sql";
        _ = project.AddSqlBytes("Q/One.sql", Encoding.Latin1.GetBytes("-- name: One\nSELECT 'café';\n"));

        var result = Plans.Result(project);

        result.Errors.ShouldBeEmpty();
        result.Plan.Files.ShouldHaveSingleItem().State.ShouldBe(PlannedFileState.Ready);
    }

    [Fact]
    public void Plan_FileNotUtf8WithAParseError_IsSqlsrc271AloneWithNoQuery()
    {
        var project = Project();
        var sql = project.AddSqlBytes("Q/One.sql", Encoding.Latin1.GetBytes("-- name: One\nSELECT 'café\n"));

        var result = Plans.Result(project);

        result.Errors.ShouldBe([ToolDiagnostic.ForFile(ToolDiagnostics.FileNotUtf8, sql)]);
        var file = result.Plan.Files.ShouldHaveSingleItem();
        file.State.ShouldBe(PlannedFileState.NotUtf8);
        file.Queries.ShouldBeEmpty();
    }

    [Fact]
    public void Plan_FileNotUtf8UnderADialectThatCannotBeDescribed_IsSqlsrc271Alone()
    {
        var project = Project(dialect: "ansi");
        var sql = project.AddSqlBytes("Q/One.sql", Encoding.Latin1.GetBytes("-- name: One\nSELECT 'café';\n"));

        var result = Plans.Result(project);

        result.Errors.ShouldBe([ToolDiagnostic.ForFile(ToolDiagnostics.FileNotUtf8, sql)]);
        result.Plan.Files.ShouldHaveSingleItem().State.ShouldBe(PlannedFileState.NotUtf8);
    }

    [Fact]
    public void Plan_FileNotUtf8WithTwoQueriesThatNeedAnEntry_IsSqlsrc271Once()
    {
        var project = Project();
        var sql = project.AddSqlBytes(
            "Q/Two.sql",
            Encoding.Latin1.GetBytes("-- name: One\nSELECT 'café';\n\n-- name: Two\nSELECT 'thé';\n")
        );

        var result = Plans.Result(project);

        result.Errors.ShouldBe([ToolDiagnostic.ForFile(ToolDiagnostics.FileNotUtf8, sql)]);
        result.Plan.Files.ShouldHaveSingleItem().Queries.Count.ShouldBe(2);
    }

    [Fact]
    public void Plan_FileNotUtf8WithATokenWithoutADefault_IsSqlsrc271ThenSqlsrc210()
    {
        var project = Project();
        var sql = project.AddSqlBytes(
            "Q/Find.sql",
            Encoding.Latin1.GetBytes("-- name: Find\nSELECT 'café' FROM users {{where}};\n")
        );

        var result = Plans.Result(project);

        result
            .Errors.Select(error => (error.Descriptor.Id, error.Path, error.Position))
            .ShouldBe([("SQLSRC271", sql, null), ("SQLSRC210", sql, new LinePosition(0, Name.Length))]);
        result.Plan.Files.ShouldHaveSingleItem().State.ShouldBe(PlannedFileState.NotUtf8);
    }

    [Fact]
    public void Plan_TokensWithoutADefault_AreSqlsrc210ForEachAtTheNameOfTheirQuery()
    {
        var project = Project();
        var sql = project.AddSql(
            "Q/Find.sql",
            "-- name: Find\nSELECT id FROM users {{where}} {{order}} {{limit:LIMIT 10}} {{tail:}};\n"
        );

        var result = Plans.Result(project);

        result
            .Errors.Select(error => (error.Descriptor.Id, error.Path, error.Position, error.Arguments[0]))
            .ShouldBe([
                ("SQLSRC210", sql, new LinePosition(0, Name.Length), "where"),
                ("SQLSRC210", sql, new LinePosition(0, Name.Length), "order"),
            ]);
        result.Errors[0].Arguments[1].ShouldBe("repository");
        var help = result.Errors[0].Lines.ShouldHaveSingleItem();
        help.Label.ShouldBe("help");
        help.Text.ShouldContain("{{where:default}}");
        help.Text.ShouldContain("-- token:");
        var file = result.Plan.Files.ShouldHaveSingleItem();
        file.State.ShouldBe(PlannedFileState.Ready);
        file.Queries.ShouldHaveSingleItem().Problems.ShouldBe(QueryProblems.TokenWithoutDefault);
    }

    [Fact]
    public void Plan_TokenWithoutADefaultInAQueryWhoseOutputIsSql_IsNoError()
    {
        var project = Project();
        _ = project.AddSql("Q/Find.sql", "-- name: Find\n-- output: sql\nSELECT id FROM users {{where}};\n");

        var result = Plans.Result(project);

        result.Errors.ShouldBeEmpty();
        result.Plan.Files.ShouldHaveSingleItem().Queries.ShouldHaveSingleItem().Problems.ShouldBe(QueryProblems.None);
    }

    [Fact]
    public void Plan_TokenWithoutADefaultInAFileThatCannotBeDescribed_IsReportedBesideSqlsrc209()
    {
        var project = Project(dialect: "ansi");
        _ = project.AddSql("Q/Find.sql", "-- name: Find\nSELECT id FROM users {{where}};\n");

        Plans.Result(project).Errors.Select(error => error.Descriptor.Id).ShouldBe(["SQLSRC209", "SQLSRC210"]);
    }

    // Two projects claim the file with two outputs, each from its own chain: both list the farther settings file, and
    // only the second the nearer one.  A message names the greater.
    [Theory]
    [InlineData("models", "methods", "methods")]
    [InlineData("models", "sql", "models")]
    [InlineData("methods", "repository", "repository")]
    public void Plan_TwoClaimsWithTwoOutputs_NameTheGreaterInAMessage(string first, string second, string named)
    {
        var farther = _folder.WriteFile("sqlsource.json", $$"""{"dialect": "ansi", "output": "{{first}}"}""");
        var nearer = _folder.WriteFile("Shared/sqlsource.json", $$"""{"output": "{{second}}"}""");
        var shared = _folder.WriteFile("Shared/Find.sql", "-- name: Find\nSELECT id FROM users {{where}};\n");
        var a = new TestProject(_folder, "A");
        a.ListSettings(farther);
        _ = a.AddSource("Queries.cs", Plans.TypeNamed("Queries", "Source = \"../Shared\""));
        a.ListSql(shared);
        var b = new TestProject(_folder, "B");
        b.ListSettings(farther);
        b.ListSettings(nearer);
        _ = b.AddSource("Queries.cs", Plans.TypeNamed("Queries", "Source = \"../Shared\""));
        b.ListSql(shared);

        var errors = Plans.Result(a, b).Errors;

        // Two errors, SQLSRC209 and SQLSRC210, and each names the output.
        errors.Select(error => error.Descriptor.Id).ShouldBe(["SQLSRC209", "SQLSRC210"]);
        errors.Count.ShouldBe(2);
        errors.Select(error => error.Arguments).ShouldAllBe(arguments => arguments.Contains(named));
    }

    private const string InMain = "-- database: main\n";

    [Fact]
    public void Plan_DatabaseWithTwoDialectsInTwoFiles_IsSqlsrc211AtTheFirstQueryOfTheSecondFile()
    {
        var project = Project();
        var first = project.AddSql("Q/A.sql", InMain + "-- name: One\nSELECT 1;\n");
        var second = project.AddSql(
            "Q/B.sql",
            InMain
                + "-- dialect: mssql\n"
                + "-- name: Plain\n-- output: sql\nSELECT 0;\n\n-- name: Two\nSELECT 2;\n\n-- name: Three\nSELECT 3;\n"
        );

        var result = Plans.Result(project);

        result.Errors.ShouldBe([
            ToolDiagnostic.At(
                ToolDiagnostics.DatabaseHasTwoDialects,
                second,
                new LinePosition(6, Name.Length),
                "main",
                "mssql",
                "postgres",
                first
            ),
        ]);
        result.Plan.Databases.ShouldBe([new PlannedDatabase("main", SqlDialect.PostgreSql)]);
        result.Plan.Files[0].Queries.Select(query => query.Problems).ShouldBe([QueryProblems.None]);
        result.Plan.Files[1].State.ShouldBe(PlannedFileState.Ready);
        result
            .Plan.Files[1]
            .Queries.Select(query => query.Problems)
            .ShouldBe([
                QueryProblems.None,
                QueryProblems.DatabaseDialectConflict,
                QueryProblems.DatabaseDialectConflict,
            ]);
    }

    [Fact]
    public void Plan_DatabaseWithTwoDialectsInTwoProjects_IsSqlsrc211InTheSecond()
    {
        var first = Project("A");
        var firstFile = first.AddSql("Q/A.sql", InMain + "-- name: One\nSELECT 1;\n");
        var second = Project("B", dialect: "mssql");
        var secondFile = second.AddSql("Q/B.sql", InMain + "-- name: Two\nSELECT 2;\n");

        var error = Plans.Result(first, second).Errors.ShouldHaveSingleItem();

        error.Descriptor.ShouldBe(ToolDiagnostics.DatabaseHasTwoDialects);
        error.Path.ShouldBe(secondFile);
        error.Arguments.ShouldBe(["main", "mssql", "postgres", firstFile]);
    }

    [Fact]
    public void Plan_FileOfAnotherDialectWhoseQueriesAreAllSql_GivesItsDatabaseNoSecondDialect()
    {
        var project = Project();
        _ = project.AddSql("Q/A.sql", InMain + "-- name: One\nSELECT 1;\n");
        _ = project.AddSql("Q/B.sql", InMain + "-- dialect: mssql\n-- output: sql\n-- name: Two\nSELECT 2;\n");

        Plans.Result(project).Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Plan_FileThatCannotBeDescribed_GivesItsDatabaseNoDialectAndGetsSqlsrc209Alone()
    {
        var project = Project();
        // The first file of the database in the plan's order is the one that cannot be described.
        _ = project.AddSql("Q/A.sql", InMain + "-- dialect: ansi\n-- name: One\nSELECT 1;\n");
        _ = project.AddSql("Q/B.sql", InMain + "-- name: Two\nSELECT 2;\n");

        var result = Plans.Result(project);

        result.Errors.Select(error => error.Descriptor.Id).ShouldBe(["SQLSRC209"]);
        result.Plan.Databases.ShouldBe([new PlannedDatabase("main", SqlDialect.PostgreSql)]);
        result.Plan.Files.SelectMany(file => file.Queries).ShouldAllBe(query => query.Problems == QueryProblems.None);
    }

    [Fact]
    public void Plan_DatabaseWhoseFilesCanNoneBeDescribed_HasTheDialectOfItsFirstQuery()
    {
        var project = Project(dialect: "ansi");
        _ = project.AddSql("Q/A.sql", "-- name: One\nSELECT 1;\n");

        Plans.Result(project).Plan.Databases.ShouldBe([new PlannedDatabase("ansi", SqlDialect.Ansi)]);
    }

    [Fact]
    public void Plan_QueryWithATokenWithoutADefaultInADatabaseOfAnotherDialect_HasBothProblems()
    {
        var project = Project();
        _ = project.AddSql("Q/A.sql", InMain + "-- name: One\nSELECT 1;\n");
        _ = project.AddSql("Q/B.sql", InMain + "-- dialect: mssql\n-- name: Two\nSELECT 2 {{tail}};\n");

        var result = Plans.Result(project);

        result.Errors.Select(error => error.Descriptor.Id).ShouldBe(["SQLSRC210", "SQLSRC211"]);
        result
            .Plan.Files[1]
            .Queries.ShouldHaveSingleItem()
            .Problems.ShouldBe(QueryProblems.TokenWithoutDefault | QueryProblems.DatabaseDialectConflict);
    }

    [Fact]
    public void Plan_FileWithQueriesOfTwoDatabasesOfAnotherDialect_IsSqlsrc211ForEachDatabase()
    {
        var project = Project();
        _ = project.AddSql(
            "Q/A.sql",
            "-- name: One\n-- database: one\nSELECT 1;\n\n-- name: Two\n-- database: two\nSELECT 2;\n"
        );
        _ = project.AddSql(
            "Q/B.sql",
            "-- dialect: mssql\n"
                + "-- name: Three\n-- database: ONE\nSELECT 3;\n\n-- name: Four\n-- database: two\nSELECT 4;\n\n"
                + "-- name: Five\n-- database: one\nSELECT 5;\n"
        );

        Plans.Result(project).Errors.Select(error => error.Arguments[0]).ShouldBe(["one", "two"]);
    }
}
