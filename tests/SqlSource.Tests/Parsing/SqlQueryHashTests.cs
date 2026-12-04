using Shouldly;
using SqlSource.Parsing;
using SqlSource.Parsing.Tokens;
using Xunit;

namespace SqlSource.Tests.Parsing;

// The hash ties a query to its entry in a sidecar.  Its input is fixed: the file's dialect and options, as
// SqlDialectName.Format writes them, a line feed, the SQL without comments and with each token as {{name:default}},
// {{name:}} or {{name}}, a line feed, a line for each parameter that a marker declares with a type or a
// nullability, and a line for each name that a -- variable: marker gives.
public sealed class SqlQueryHashTests
{
    private const string Simple = "-- name: Q\nSELECT 1;\n";

    // printf 'postgres\nSELECT 1;\n' | shasum -a 256
    [Fact]
    public void Compute_SimpleQuery_IsTheSha256OfItsInput() =>
        Hash(Simple).ShouldBe("3a2a9df518545e35e03bfdafb532ac9ee2b87ba74fbd0805047634d82b7c8cac");

    // printf 'mssql\nSELECT 1;\n' | shasum -a 256
    [Fact]
    public void Compute_AnotherEngine_StartsFromItsCanonicalName() =>
        Hash(Simple, SqlDialect.SqlServer).ShouldBe("5b37670f9fd87ce771169402163baa1ec54b97293d4fa4454897400defac7cf9");

    // printf 'postgres\nSELECT id FROM users WHERE id = @id {{filter:AND x = 1}} ORDER BY {{orderBy}}{{tail:}}\n
    // since timestamptz not null\npage int\nq text null\n' | shasum -a 256, on one line.  The bare @id adds no line.
    [Fact]
    public void Compute_QueryWithTokensAndDeclarations_RendersEachAsTheDefinitionSays()
    {
        const string Text =
            "-- name: Q\n-- param: @since timestamptz not null\n-- param: @page int\n-- param: @q text null\n"
            + "-- param: @id\n-- token: {{filter:AND x = 1}}\n"
            + "SELECT id FROM users WHERE id = @id {{filter}} ORDER BY {{orderBy}}{{tail:}}\n";

        Hash(Text).ShouldBe("7ce509523c09f8150953aa1222e35feff3e8f1e7c7e82611241aed9b6c4a34c8");
    }

    // printf 'postgres\nSET @a = 1; SELECT @B;\n@a\n@B\n' | shasum -a 256.  A -- variable: name is a line of its own
    // after the declarations, once, as first written, in marker order.
    [Theory]
    [InlineData("-- variable: @a, @B")]
    [InlineData("-- variable: @a, @B, @A")]
    [InlineData("-- variable: @a\n-- variable: @B\n-- variable: @b")]
    public void Compute_QueryWithVariableMarkers_AddsALineForEachName(string markers) =>
        Hash("-- name: Q\n" + markers + "\nSET @a = 1; SELECT @B;\n")
            .ShouldBe("c378d8e638dba7c65f0e5ae9351cb0119fe3fbf0c1908a8b1c92c16626faa88c");

    // A variable takes a name out of the parameters, so adding or removing one, or changing its order or spelling,
    // makes the entry stale.
    [Theory]
    [InlineData("-- variable: @a", "")]
    [InlineData("-- variable: @a, @b", "-- variable: @b, @a")]
    [InlineData("-- variable: @a", "-- variable: @A")]
    public void Compute_ChangeToTheVariables_GivesAnotherHash(string first, string second) =>
        Hash("-- name: Q\n" + first + "\nSELECT @a, @b;\n")
            .ShouldNotBe(Hash("-- name: Q\n" + second + "\nSELECT @a, @b;\n"));

    [Theory]
    [InlineData("-- name: Q\r\nSELECT 1;\r\n")]
    [InlineData("-- name: Q\n-- summary: Text.\nSELECT 1; -- a comment\n")]
    [InlineData("-- name: Q\n-- generator: keep-comments\nSELECT 1; -- kept\n")]
    [InlineData("-- name: Q\n\n  /* a comment */\nSELECT 1;\n\n")]
    [InlineData("-- name: Other\nSELECT 1;\n")]
    public void Compute_ChangeThatLeavesTheSqlAlone_GivesTheSameHash(string text) => Hash(text).ShouldBe(Hash(Simple));

    [Theory]
    // A default, an empty default, and none.
    [InlineData("SELECT {{a}}", "SELECT {{a:x}}")]
    [InlineData("SELECT {{a}}", "SELECT {{a:}}")]
    [InlineData("SELECT {{a:x}}", "SELECT {{a:y}}")]
    // A token's name.
    [InlineData("SELECT {{a}}", "SELECT {{b}}")]
    // A parameter's name, and its case.
    [InlineData("SELECT @a", "SELECT @b")]
    [InlineData("SELECT @a", "SELECT @A")]
    // A declaration's type and its nullability.
    [InlineData("-- param: @a\nSELECT @a", "-- param: @a int\nSELECT @a")]
    [InlineData("-- param: @a int\nSELECT @a", "-- param: @a bigint\nSELECT @a")]
    [InlineData("-- param: @a int\nSELECT @a", "-- param: @a int null\nSELECT @a")]
    [InlineData("-- param: @a int\nSELECT @a", "-- param: @a int not null\nSELECT @a")]
    [InlineData("-- param: @a int null\nSELECT @a", "-- param: @a int not null\nSELECT @a")]
    public void Compute_ChangeToWhatIsDescribed_GivesAnotherHash(string first, string second) =>
        Hash("-- name: Q\n" + first + "\n").ShouldNotBe(Hash("-- name: Q\n" + second + "\n"));

    // A marker that types a parameter of the SQL can move without changing what is described.
    [Fact]
    public void Compute_MarkersOfSqlParametersInAnotherOrder_GivesTheSameHash() =>
        Hash("-- name: Q\n-- param: @a int\n-- param: @b text\nSELECT @a, @b\n")
            .ShouldBe(Hash("-- name: Q\n-- param: @b text\n-- param: @a int\nSELECT @a, @b\n"));

    // A marker's default is hashed without its comments, as an inline one is.
    [Fact]
    public void Compute_MarkerDefaultsThatDifferOnlyInAComment_AreEqual() =>
        Hash("-- name: Q\n-- token: {{f:a /* x */ b}}\nSELECT {{f}}\n")
            .ShouldBe(Hash("-- name: Q\n-- token: {{f:a /* y */ b}}\nSELECT {{f}}\n"));

    // A marker that gives no type and no nullability describes nothing.
    [Fact]
    public void Compute_BareParamMarker_IsTheHashWithoutIt() =>
        Hash("-- name: Q\n-- param: @id\nSELECT @id;").ShouldBe(Hash("-- name: Q\nSELECT @id;"));

    // A C# type describes nothing either: the database never sees it.
    [Fact]
    public void Compute_ParamMarkerOfACSharpTypeAlone_IsTheHashWithoutIt() =>
        Hash("-- name: Q\n-- param: @id -> UserId\nSELECT @id;").ShouldBe(Hash("-- name: Q\nSELECT @id;"));

    [Fact]
    public void Compute_ParamMarkerGainingACSharpType_KeepsTheHash() =>
        Hash("-- name: Q\n-- param: @id int4 -> UserId\nSELECT @id;")
            .ShouldBe(Hash("-- name: Q\n-- param: @id int4\nSELECT @id;"));

    // The JSON opt-in says how a value is converted in C#, not what the database describes.
    [Theory]
    [InlineData("-- param: @a jsonb -> json Meta\n", "-- param: @a jsonb -> Meta\n")]
    [InlineData("-- param: @a jsonb null -> json Meta\n", "-- param: @a jsonb null\n")]
    [InlineData("-- column: m -> json Meta\n", "-- column: m -> Meta\n")]
    [InlineData("-- column: m not null -> json Meta\n", "")]
    public void Compute_JsonOptIn_KeepsTheHash(string withJson, string without) =>
        Hash("-- name: Q\n" + withJson + "SELECT @a AS m;\n")
            .ShouldBe(Hash("-- name: Q\n" + without + "SELECT @a AS m;\n"));

    [Fact]
    public void Compute_HeaderColumnTypeWithJsonOptIn_KeepsTheHash() =>
        Hash("-- column: orders.metadata -> json Meta\n-- name: Q\nSELECT 1;\n").ShouldBe(Hash(Simple));

    // A library switch changes the C# types of a query, not the SQL the database describes.
    [Fact]
    public void Hash_ALibraryTypesMarker_IsIgnored() =>
        Hash("-- library-types: nodatime=on\n-- name: Q\n-- library-types: nodatime=off\nSELECT 1;\n")
            .ShouldBe(Hash(Simple));

    // A list's uses are segments of their own, and are hashed as the text they were, so a list adds nothing to the
    // hash's input.
    [Fact]
    public void Hash_QueryWithAList_IsTheHashOfItsText()
    {
        const string Sql = "SELECT id FROM t WHERE (@ids IS NULL OR id IN @ids) AND a = @a;";
        var result = SqlFileParser.Parse(
            "-- name: Q\n" + Sql + "\n",
            "Query.sql",
            UnreleasedEngines.Off,
            SqlDialect.PostgreSql
        );
        result.Errors.ShouldBeEmpty();
        var block = result.Blocks.ShouldHaveSingleItem();
        block.Segments.Count.ShouldBeGreaterThan(1);

        SqlQueryHash
            .Compute(result.DialectChoice, block.Segments, block.Tokens, block.Parameters, block.MarkedVariables)
            .ShouldBe(
                SqlQueryHash.Compute(
                    result.DialectChoice,
                    new EquatableArray<SqlSegment>([new SqlSegment(SqlSegmentKind.Literal, Sql)]),
                    block.Tokens,
                    block.Parameters,
                    block.MarkedVariables
                )
            );
    }

    // printf 'mssql\nSELECT id FROM t WHERE a IN @ids;\n' | shasum -a 256.  The form a list is sent in when it is empty
    // is no part of what is described, so it changes no hash.
    [Fact]
    public void Compute_SqlServerQueryWithAList_IsTheSha256OfItsText() =>
        Hash("-- name: Q\nSELECT id FROM t WHERE a IN @ids;\n", SqlDialect.SqlServer)
            .ShouldBe("dcca5cffdc7117122bff92a3f4d101d042e283ecd8fe7b79ca9a16d73a54ecd6");

    // printf '<marker>\nSELECT 1;\n' | shasum -a 256.  The first line is the file's whole choice, as
    // SqlDialectName.Format writes it, so a file with no option hashes as before and each option gives another hash.
    [Theory]
    [InlineData("mysql", "4939d4eaaee5f8cba545d82748c4afe341162b6cc40b2e417e3032b500b1bf26")]
    [InlineData("mysql,ansi-quotes", "fa6cd187e42553cba593ba1eb10b53c7dcba722acff30269635d1b7cac8c42fb")]
    [InlineData("mysql,no-backslash-escapes", "1d8e44fc3609d30ec193d3836da7a55e2ac0374dc5f9ecf420c57a8a1bb832b3")]
    [InlineData("mysql,version=8.4.3", "57b04d2ee9f5d87a1aa738e977d05710fdb421193b7e6a01bd0f57d8d3e5e746")]
    public void Compute_DialectOptions_AreItsFirstLine(string marker, string expected) =>
        Hash("-- dialect: " + marker + "\n" + Simple).ShouldBe(expected);

    private static string Hash(string text, SqlDialect dialect = SqlDialect.PostgreSql)
    {
        var result = SqlFileParser.Parse(
            text,
            "Query.sql",
            UnreleasedEngines.Off,
            new SqlDialectChoice(dialect, SqlDialectOptions.None)
        );
        result.Errors.ShouldBeEmpty();
        var block = result.Blocks.ShouldHaveSingleItem();
        return SqlQueryHash.Compute(
            result.DialectChoice,
            block.Segments,
            block.Tokens,
            block.Parameters,
            block.MarkedVariables
        );
    }
}
