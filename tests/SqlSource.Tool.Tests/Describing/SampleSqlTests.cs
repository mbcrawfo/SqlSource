using System;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Testing;
using SqlSource.Tool.Describing;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing;

// The SQL a database is asked to describe: the query with each token's default in the token's place.
public sealed class SampleSqlTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private string Sample(string sql) => SampleSql.Build(Plans.Query(_folder, sql).Query, SqlDialect.PostgreSql);

    private string SqlServerSample(string sql) =>
        SampleSql.Build(Plans.Query(_folder, sql, "mssql").Query, SqlDialect.SqlServer);

    // The request carries its file's whole choice, which a describer that lexes reads the SQL by.
    [Fact]
    public void RequestOf_Choice_IsTheRequestsChoice()
    {
        var choice = new SqlDialectChoice(SqlDialect.MySql, SqlDialectOptions.AnsiQuotes);
        var query = Plans.Query(_folder, "-- name: A\nSELECT 1;\n", "mysql,ansi-quotes").Query;

        SampleSql.RequestOf(query, choice).DialectChoice.ShouldBe(choice);
    }

    // A dialect with no engine of its own, which no gate lets through, is built as PostgreSQL's.
    [Fact]
    public void Build_QueryOfADialectWithNoEngine_IsBuiltAsPostgresBuildsIt()
    {
        const string Sql = "-- name: A\nSELECT 1 FROM t WHERE (@ids IS NULL OR id IN @ids);\n";

        SampleSql.Build(Plans.Query(_folder, Sql, "ansi").Query, SqlDialect.Ansi).ShouldBe(Sample(Sql));
    }

    // MySQL and MariaDB take SQL Server's text, NULL for a list's null test, since no plan is read and the server is
    // asked nothing of the list; the select-list-null-test cases of both engines hold it.
    [Theory]
    [InlineData("mysql", (int)SqlDialect.MySql)]
    [InlineData("mariadb", (int)SqlDialect.MariaDb)]
    public void Build_QueryOfMySqlOrMariaDb_HasNullForAListsNullTest(string name, int dialect)
    {
        const string Sql = "-- name: A\nSELECT 1 FROM t WHERE (@ids IS NULL OR id IN @ids);\n";

        SampleSql
            .Build(Plans.Query(_folder, Sql, name).Query, (SqlDialect)dialect)
            .ShouldBe("SELECT 1 FROM t WHERE (NULL IS NULL OR id IN (@ids));");
    }

    [Fact]
    public void Build_QueryWithoutTokens_IsItsSql() =>
        Sample("-- name: A\nSELECT 1 FROM t;\n").ShouldBe("SELECT 1 FROM t;");

    [Fact]
    public void Build_TokenWithADefault_HasTheDefaultInItsPlace() =>
        Sample("-- name: A\nSELECT 1 FROM t {{where:WHERE x = 1}};\n").ShouldBe("SELECT 1 FROM t WHERE x = 1;");

    [Fact]
    public void Build_TokenWithAnEmptyDefault_HasNothingInItsPlace() =>
        Sample("-- name: A\nSELECT 1 FROM t {{where:}};\n").ShouldBe("SELECT 1 FROM t ;");

    [Fact]
    public void Build_OneTokenTwice_HasItsDefaultInBothPlaces() =>
        Sample("-- name: A\nSELECT {{col:id}} FROM t ORDER BY {{col}};\n").ShouldBe("SELECT id FROM t ORDER BY id;");

    [Fact]
    public void Build_DefaultFromAMarker_HasTheDefaultInTheTokensPlace() =>
        Sample("-- name: A\n-- token: {{where:WHERE x = 1}}\nSELECT 1 FROM t {{where}};\n")
            .ShouldBe("SELECT 1 FROM t WHERE x = 1;");

    // A list is described as one value of its element, so a use after IN is a list of one.
    [Fact]
    public void Build_ListUse_IsParenthesised() =>
        Sample("-- name: A\nSELECT 1 FROM t WHERE id IN @ids;\n").ShouldBe("SELECT 1 FROM t WHERE id IN (@ids);");

    // The test of a list for NULL is no use of the parameter: the server is told nothing about it.  On PostgreSQL it
    // is a value the planner cannot fold, so that the condition's other side stays a condition, as the running query's
    // boolean parameter keeps it.
    [Fact]
    public void Build_NullTest_IsASubqueryOfNull() =>
        Sample("-- name: A\nSELECT 1 FROM t WHERE (@ids IS NULL OR id IN @ids);\n")
            .ShouldBe("SELECT 1 FROM t WHERE ((SELECT NULL) IS NULL OR id IN (@ids));");

    // PostgreSQL refuses a subquery in the index predicate of ON CONFLICT, which reduces no join, so the test there is
    // NULL.  The predicate ends at its own end whether or not it is parenthesised, and a parenthesis closed inside it
    // does not end it.
    [Theory]
    [InlineData(
        "INSERT INTO t (id, kind) VALUES (1, 'a') ON CONFLICT (id) WHERE (@kinds IS NULL OR kind IN @kinds) DO NOTHING",
        "INSERT INTO t (id, kind) VALUES (1, 'a') ON CONFLICT (id) WHERE (NULL IS NULL OR kind IN (@kinds)) DO NOTHING"
    )]
    [InlineData(
        "insert into t (id, kind) values (1, 'a') "
            + "on conflict ((id + 0), kind) where @kinds is null or kind in @kinds do nothing",
        "insert into t (id, kind) values (1, 'a') "
            + "on conflict ((id + 0), kind) where NULL is null or kind in (@kinds) do nothing"
    )]
    [InlineData(
        "INSERT INTO t (id, kind) VALUES (1, 'a') "
            + "ON CONFLICT (id) WHERE (lower(kind) <> '' AND (@kinds IS NULL OR kind IN @kinds)) DO NOTHING",
        "INSERT INTO t (id, kind) VALUES (1, 'a') "
            + "ON CONFLICT (id) WHERE (lower(kind) <> '' AND (NULL IS NULL OR kind IN (@kinds))) DO NOTHING"
    )]
    public void Build_NullTestInAnIndexPredicate_IsNull(string sql, string sample) =>
        Sample("-- name: A\n" + sql + ";\n").ShouldBe(sample + ";");

    // A join ON a function named conflict, and the WHERE after it, is no conflict target: no DO ends its WHERE, and
    // NULL there would let the planner make the LEFT JOIN inner.
    [Theory]
    [InlineData(
        "SELECT b.total FROM a LEFT JOIN b ON conflict(a.id, b.id) WHERE (@ids IS NULL OR a.id IN @ids)",
        "SELECT b.total FROM a LEFT JOIN b ON conflict(a.id, b.id) WHERE ((SELECT NULL) IS NULL OR a.id IN (@ids))"
    )]
    [InlineData(
        "SELECT s.total FROM (SELECT b.total FROM a LEFT JOIN b ON conflict(a.id, b.id) "
            + "WHERE (@ids IS NULL OR a.id IN @ids)) s",
        "SELECT s.total FROM (SELECT b.total FROM a LEFT JOIN b ON conflict(a.id, b.id) "
            + "WHERE ((SELECT NULL) IS NULL OR a.id IN (@ids))) s"
    )]
    [InlineData(
        "INSERT INTO t SELECT a.id FROM a JOIN b ON conflict(a.id, b.id) WHERE (@ids IS NULL OR b.id IN @ids) "
            + "ON CONFLICT DO NOTHING",
        "INSERT INTO t SELECT a.id FROM a JOIN b ON conflict(a.id, b.id) "
            + "WHERE ((SELECT NULL) IS NULL OR b.id IN (@ids)) ON CONFLICT DO NOTHING"
    )]
    public void Build_NullTestAfterAJoinOnAFunctionNamedConflict_IsASubqueryOfNull(string sql, string sample) =>
        Sample("-- name: A\n" + sql + ";\n").ShouldBe(sample + ";");

    // A conflict target without a predicate leaves the WHERE of DO UPDATE a condition like any other, and so does a
    // conflict on a constraint, which names no index and has no predicate.  Where there is a predicate, it ends at the
    // DO of the action.
    [Theory]
    [InlineData(
        "INSERT INTO t (id, kind) VALUES (1, 'a') "
            + "ON CONFLICT (id) DO UPDATE SET kind = 'b' WHERE (@kinds IS NULL OR t.kind IN @kinds)",
        "INSERT INTO t (id, kind) VALUES (1, 'a') "
            + "ON CONFLICT (id) DO UPDATE SET kind = 'b' WHERE ((SELECT NULL) IS NULL OR t.kind IN (@kinds))"
    )]
    [InlineData(
        "INSERT INTO t (id, kind) VALUES (1, 'a') "
            + "ON CONFLICT (id) WHERE (@kinds IS NULL OR kind IN @kinds) "
            + "DO UPDATE SET kind = 'b' WHERE (@kinds IS NULL OR t.kind IN @kinds)",
        "INSERT INTO t (id, kind) VALUES (1, 'a') "
            + "ON CONFLICT (id) WHERE (NULL IS NULL OR kind IN (@kinds)) "
            + "DO UPDATE SET kind = 'b' WHERE ((SELECT NULL) IS NULL OR t.kind IN (@kinds))"
    )]
    [InlineData(
        "INSERT INTO t (id, kind) VALUES (1, 'a') ON CONFLICT ON CONSTRAINT t_pkey "
            + "DO UPDATE SET kind = 'b' WHERE (@kinds IS NULL OR t.kind IN @kinds)",
        "INSERT INTO t (id, kind) VALUES (1, 'a') ON CONFLICT ON CONSTRAINT t_pkey "
            + "DO UPDATE SET kind = 'b' WHERE ((SELECT NULL) IS NULL OR t.kind IN (@kinds))"
    )]
    public void Build_NullTestInTheWhereOfDoUpdate_IsASubqueryOfNull(string sql, string sample) =>
        Sample("-- name: A\n" + sql + ";\n").ShouldBe(sample + ";");

    // Words in a string or a quoted name are no clause, a DO among them included.
    [Theory]
    [InlineData(
        "SELECT 1 FROM t WHERE name <> 'on conflict (id) where' AND (@ids IS NULL OR id IN @ids) AND kind <> 'do'",
        "SELECT 1 FROM t WHERE name <> 'on conflict (id) where' AND ((SELECT NULL) IS NULL OR id IN (@ids)) "
            + "AND kind <> 'do'"
    )]
    [InlineData(
        "SELECT 1 AS \"on conflict (id) where\" FROM t WHERE (@ids IS NULL OR id IN @ids) AND \"do\" > 0",
        "SELECT 1 AS \"on conflict (id) where\" FROM t WHERE ((SELECT NULL) IS NULL OR id IN (@ids)) AND \"do\" > 0"
    )]
    public void Build_NullTestBetweenQuotedRegionsOfTheWords_IsASubqueryOfNull(string sql, string sample) =>
        Sample("-- name: A\n" + sql + ";\n").ShouldBe(sample + ";");

    // The predicate of an INSERT inside a WITH query ends at its DO, so the outer query's test is the subquery.
    [Fact]
    public void Build_NullTestsInAndAfterAWithQuerysIndexPredicate_EachHasItsOwn() =>
        Sample(
                "-- name: A\nWITH i AS (INSERT INTO t (id) VALUES (1) "
                    + "ON CONFLICT (id) WHERE (@ids IS NULL OR id IN @ids) DO NOTHING RETURNING id) "
                    + "SELECT id FROM i WHERE (@ids IS NULL OR id IN @ids);\n"
            )
            .ShouldBe(
                "WITH i AS (INSERT INTO t (id) VALUES (1) "
                    + "ON CONFLICT (id) WHERE (NULL IS NULL OR id IN (@ids)) DO NOTHING RETURNING id) "
                    + "SELECT id FROM i WHERE ((SELECT NULL) IS NULL OR id IN (@ids));"
            );

    // SQL Server refuses a subquery in an aggregate, a GROUP BY and an OUTPUT clause, and folds nothing it describes.
    [Fact]
    public void Build_NullTestOnSqlServer_IsNull() =>
        SqlServerSample("-- name: A\nSELECT 1 FROM t WHERE (@ids IS NULL OR id IN @ids);\n")
            .ShouldBe("SELECT 1 FROM t WHERE (NULL IS NULL OR id IN (@ids));");

    // A parameter that is no list is described as written, its test for NULL too, beside a list.
    [Fact]
    public void Build_NullTestOfAValueBesideAList_IsAsWritten() =>
        Sample("-- name: A\nSELECT 1 FROM t WHERE (@name IS NULL OR name = @name) AND id IN @ids;\n")
            .ShouldBe("SELECT 1 FROM t WHERE (@name IS NULL OR name = @name) AND id IN (@ids);");

    // The plan gives such a query a problem and the run never builds its sample.
    [Fact]
    public void Build_TokenWithoutADefault_Throws() =>
        Should
            .Throw<InvalidOperationException>(() => Sample("-- name: A\nSELECT 1 FROM t {{where}};\n"))
            .Message.ShouldBe("The token 'where' of the query 'A' has no default.");
}
