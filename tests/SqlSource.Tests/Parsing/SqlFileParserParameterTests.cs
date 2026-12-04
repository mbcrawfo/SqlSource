using System;
using System.Linq;
using Microsoft.CodeAnalysis.Text;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Parsing.Tokens;
using Xunit;
using static SqlSource.Tests.Parsing.ParseOf;

namespace SqlSource.Tests.Parsing;

// The parser's parameters: those of the SQL, declared variables and param markers.
public sealed class SqlFileParserParameterTests
{
    [Theory]
    [InlineData("SELECT @a, @b, @a", new[] { "a", "b" })]
    [InlineData("SELECT @Id, @ID, @id", new[] { "Id" })]
    [InlineData("SELECT '@x', @y -- @z", new[] { "y" })]
    [InlineData("SELECT @@ROWCOUNT, a @> b", new string[0])]
    public void Parse_Parameters_AreThoseOfTheSqlInOrderOfFirstAppearance(string sql, string[] expected)
    {
        var block = Blocks("-- name: Q\n" + sql + "\n").ShouldHaveSingleItem();

        block.Parameters.Select(static parameter => parameter.Name).ShouldBe(expected);
        block.Parameters.ShouldAllBe(static parameter =>
            parameter.Type == null && parameter.Nullable == null && !parameter.IsDeclared
        );
        Sql(block).ShouldBe(sql.Replace(" -- @z", string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_KeptComment_HoldsNoParameter() =>
        Blocks("-- name: Q\n-- generator: keep-comments\nSELECT @a -- @b\n")
            .ShouldHaveSingleItem()
            .Parameters.Select(static parameter => parameter.Name)
            .ShouldBe(["a"]);

    // SQL Server rejects a parameter with the name of a variable that the batch declares, so the name is never both.
    [Fact]
    public void Parse_VariableThatSqlServerSqlDeclares_IsNotAParameterWhereverItIsWritten()
    {
        const string Sql = "DECLARE @n int = @start, @m int;\nSELECT @N + @m, @end WHERE x > @n";

        var block = Blocks("-- name: Q\n" + Sql + "\n", dialect: SqlDialect.SqlServer).ShouldHaveSingleItem();

        Parameters(block).ShouldBe(["start:<none>:<unsaid>", "end:<none>:<unsaid>"]);
        ParseOf.Sql(block).ShouldBe(Sql);
    }

    // A query's method sends no parameter by a declared name, so the block carries each, as written, of its own query.
    [Fact]
    public void Parse_VariablesThatSqlServerSqlDeclares_AreTheBlocksDeclaredVariables()
    {
        var blocks = Blocks(
            "-- name: A\nDECLARE @n int = @start, @M int;\nSELECT @n + @m\n-- name: B\nSELECT @n\n",
            dialect: SqlDialect.SqlServer
        );

        blocks
            .Select(static block => block.DeclaredVariables.ToArray())
            .ShouldBe([
                ["n", "M"],
                [],
            ]);
    }

    // A query is one batch.
    [Fact]
    public void Parse_VariableThatAnotherQueryOfTheFileDeclares_IsAParameter()
    {
        var blocks = Blocks(
            "-- name: A\nDECLARE @n int = 1;\nSELECT @n\n-- name: B\nSELECT @n\n",
            dialect: SqlDialect.SqlServer
        );

        blocks
            .Select(Parameters)
            .ShouldBe([
                [],
                ["n:<none>:<unsaid>"],
            ]);
    }

    // The comments of a query are no part of its SQL, and a marker is a comment.
    [Fact]
    public void Parse_DeclarationWithCommentsAndAMarkerInside_IsStillRead() =>
        Blocks(
                "-- name: Q\nDECLARE /* first */ @n int, -- then\n-- summary: S.\n    @m int;\nSELECT @n, @m, @p\n",
                dialect: SqlDialect.SqlServer
            )
            .ShouldHaveSingleItem()
            .Parameters.Select(static parameter => parameter.Name)
            .ShouldBe(["p"]);

    [Theory]
    [InlineData(nameof(SqlDialect.Ansi))]
    [InlineData(nameof(SqlDialect.PostgreSql))]
    [InlineData(nameof(SqlDialect.CockroachDb))]
    [InlineData(nameof(SqlDialect.MySql))]
    [InlineData(nameof(SqlDialect.MariaDb))]
    [InlineData(nameof(SqlDialect.Sqlite))]
    [InlineData(nameof(SqlDialect.Oracle))]
    public void Parse_DeclareUnderADialectWithoutDeclaredVariables_LeavesTheNameAParameter(string dialect)
    {
        var block = Blocks(
                "-- name: Q\nDECLARE @n int = @start;\nSELECT @n\n",
                dialect: Enum.Parse<SqlDialect>(dialect)
            )
            .ShouldHaveSingleItem();

        block.DeclaredVariables.ShouldBeEmpty();
        block.Parameters.Select(static parameter => parameter.Name).ShouldBe(["n", "start"]);
    }

    // A variable in a default is not a parameter that a token brings, so it needs no declaration.
    [Fact]
    public void Parse_DeclaredVariableInADefault_NeedsNoParamMarker() =>
        Blocks(
                "-- name: Q\n-- token: {{g:OFFSET @n}}\nDECLARE @n int = 1;\nSELECT 1 {{f:LIMIT @N}} {{g}}\n",
                dialect: SqlDialect.SqlServer
            )
            .ShouldHaveSingleItem()
            .Parameters.ShouldBeEmpty();

    [Fact]
    public void Parse_ParameterInADefaultBesideADeclaredVariable_MustStillBeDeclared()
    {
        const string Text = "-- name: Q\nDECLARE @n int = 1;\nSELECT 1 {{f:LIMIT @n OFFSET @b}}\n";

        Errors(Text, dialect: SqlDialect.SqlServer)
            .ShouldBe([SqlParseError.Create(SqlParseErrorKind.UndeclaredParameter, TextSpans.Of(Text, "@b"), "@b")]);
    }

    [Fact]
    public void Parse_InputModelOnAQueryWhoseOnlyNamesAreDeclaredVariables_IsAnError()
    {
        const string Text = "-- name: Q\n-- input-model: FindArgs\nDECLARE @n int = 1;\nSELECT @n\n";

        Errors(Text, dialect: SqlDialect.SqlServer)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.InputModelWithoutParameters,
                    TextSpans.Of(Text, "-- input-model: FindArgs")
                ),
            ]);
    }

    // The way back for a name that is read as a variable and is not one.
    [Fact]
    public void Parse_ParamMarkerWithATypeForADeclaredVariable_MakesItAParameter() =>
        Parameters(
                Blocks("-- name: Q\n-- param: @n int\nDECLARE @n int;\nSELECT @n, @a\n", dialect: SqlDialect.SqlServer)
                    .ShouldHaveSingleItem()
            )
            .ShouldBe(["a:<none>:<unsaid>", "n:int:<unsaid>:declared"]);

    // A -- variable: marker names a variable in every dialect, such as a user variable of MySQL, which no DECLARE
    // finds.
    [Theory]
    [InlineData(nameof(SqlDialect.Ansi))]
    [InlineData(nameof(SqlDialect.SqlServer))]
    [InlineData(nameof(SqlDialect.PostgreSql))]
    [InlineData(nameof(SqlDialect.CockroachDb))]
    [InlineData(nameof(SqlDialect.MySql))]
    [InlineData(nameof(SqlDialect.MariaDb))]
    [InlineData(nameof(SqlDialect.Sqlite))]
    [InlineData(nameof(SqlDialect.Oracle))]
    public void Parse_NameAVariableMarkerGives_IsNotAParameterWhereverItIsWritten(string dialect)
    {
        const string Sql = "SET @n = @start;\nSELECT @N, @end WHERE x > @n";

        var block = Blocks("-- name: Q\n-- variable: @n\n" + Sql + "\n", dialect: Enum.Parse<SqlDialect>(dialect))
            .ShouldHaveSingleItem();

        Parameters(block).ShouldBe(["start:<none>:<unsaid>", "end:<none>:<unsaid>"]);
        block.DeclaredVariables.ShouldBe(["n"]);
        ParseOf.Sql(block).ShouldBe(Sql);
    }

    [Fact]
    public void Parse_VariableMarkersBesideADeclare_AreDeclaredVariablesAfterTheDeclaredOnes() =>
        Blocks(
                "-- name: Q\n-- variable: @p\nDECLARE @n int = 1;\nCREATE PROCEDURE x @p int AS SELECT @n, @p, @a\n",
                dialect: SqlDialect.SqlServer
            )
            .ShouldHaveSingleItem()
            .DeclaredVariables.ShouldBe(["n", "p"]);

    [Fact]
    public void Parse_VariableMarkerOfAQuery_LeavesTheNameAParameterOfAnotherQuery()
    {
        var blocks = Blocks(
            "-- name: A\n-- variable: @n\nSELECT @n\n-- name: B\nSELECT @n\n",
            dialect: SqlDialect.MySql
        );

        blocks
            .Select(Parameters)
            .ShouldBe([
                [],
                ["n:<none>:<unsaid>"],
            ]);
    }

    [Fact]
    public void Parse_VariableInATokensDefault_NeedsNoParamMarker() =>
        Blocks("-- name: Q\n-- variable: @n\n-- token: {{g:LIMIT @n}}\nSELECT @n {{f:OFFSET @N}} {{g}}\n")
            .ShouldHaveSingleItem()
            .Parameters.ShouldBeEmpty();

    [Fact]
    public void Parse_VariableMarkerInAFileWithoutNameMarker_IsAllowed() =>
        Blocks("-- variable: @n\nSELECT @n, @a\n")
            .ShouldHaveSingleItem()
            .Parameters.Select(static p => p.Name)
            .ShouldBe(["a"]);

    [Theory]
    [InlineData("q1")]
    [InlineData("@")]
    [InlineData("@ n")]
    [InlineData("@n int")]
    [InlineData("@n @m")]
    [InlineData("@n,")]
    [InlineData("@n,,@m")]
    [InlineData(",@n")]
    [InlineData("@n;@m")]
    [InlineData("@n, m")]
    [InlineData("@n -- c")]
    [InlineData("@@n")]
    public void Parse_VariableMarkerWithAnItemThatIsNotOnePrefixedName_IsInvalid(string value)
    {
        var text = "-- name: Q\n-- variable: " + value + "\nSELECT @n\n";

        Errors(text)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.InvalidMarkerValue,
                    TextSpans.Of(text, value),
                    "variable: " + value,
                    ""
                ),
            ]);
    }

    [Theory]
    [InlineData("-- variable: @a, @b")]
    [InlineData("-- variable:@a,@b")]
    [InlineData("-- variable:  @a ,\t@b  ")]
    [InlineData("-- variable: @a\n-- variable: @b")]
    public void Parse_VariableMarkerWithAList_NamesEachVariable(string markers)
    {
        var block = Blocks("-- name: Q\n" + markers + "\nSET @a = @b + @c;\n").ShouldHaveSingleItem();

        Parameters(block).ShouldBe(["c:<none>:<unsaid>"]);
        block.DeclaredVariables.ShouldBe(["a", "b"]);
    }

    // A name given twice, in one marker or in two, in any spelling, changes nothing and is reported nothing.
    [Theory]
    [InlineData("-- variable: @a, @a")]
    [InlineData("-- variable: @a\n-- variable: @A")]
    public void Parse_VariableGivenTwice_IsNotReported(string markers)
    {
        var text = "-- name: Q\n" + markers + "\nSET @a = 1;\n";

        Warnings(text).ShouldBeEmpty();
    }

    // A name given twice that the query does not write, or that a -- param: marker declares, is reported once, at its
    // first place.
    [Theory]
    [InlineData("-- variable: @m, @m")]
    [InlineData("-- variable: @m\n-- variable: @M")]
    public void Parse_VariableGivenTwiceThatIsNotWritten_IsWarnedOnceAtItsFirstPlace(string markers)
    {
        var text = "-- name: Q\n" + markers + "\nSELECT 1\n";
        var at = text.IndexOf("@m", StringComparison.Ordinal);

        Warnings(text)
            .ShouldBe([SqlParseError.Create(SqlParseErrorKind.VariableNotWritten, new TextSpan(at, 2), "@m")]);
    }

    [Theory]
    [InlineData("-- variable: @m, @m\n-- param: @m int")]
    [InlineData("-- variable: @m\n-- variable: @M\n-- param: @m int")]
    public void Parse_VariableGivenTwiceThatAParamMarkerDeclares_IsReportedOnceAtItsFirstPlace(string markers)
    {
        var text = "-- name: Q\n" + markers + "\nSELECT @m\n";
        var at = text.IndexOf("@m", StringComparison.Ordinal);

        Errors(text)
            .ShouldBe([SqlParseError.Create(SqlParseErrorKind.VariableDeclaredAsParameter, new TextSpan(at, 2), "@m")]);
    }

    [Theory]
    [InlineData("-- variable: @n\n-- param: @N int")]
    [InlineData("-- param: @n int\n-- variable: @m, @n")]
    public void Parse_VariableThatAParamMarkerDeclares_IsSqlsrc128(string markers)
    {
        var text = "-- name: Q\n" + markers + "\nSELECT @n, @m\n";
        var at = text.IndexOf("@n", text.IndexOf("variable:", StringComparison.Ordinal), StringComparison.Ordinal);

        Errors(text)
            .ShouldBe([SqlParseError.Create(SqlParseErrorKind.VariableDeclaredAsParameter, new TextSpan(at, 2), "@n")]);
    }

    // A -- param: marker without a type of a name the query writes is no SQLSRC117: SQLSRC128 alone says what is wrong.
    [Fact]
    public void Parse_VariableThatAParamMarkerWithoutATypeDeclares_IsSqlsrc128Alone()
    {
        const string Text = "-- name: Q\n-- variable: @n\n-- param: @n\nSELECT @n\n";

        Errors(Text)
            .ShouldBe([
                SqlParseError.Create(SqlParseErrorKind.VariableDeclaredAsParameter, TextSpans.Of(Text, "@n"), "@n"),
            ]);
    }

    [Fact]
    public void Parse_VariableThatTheQueryDoesNotWrite_IsTheWarningSqlsrc129()
    {
        const string Text = "-- name: Q\n-- variable: @n, @Missing\nSELECT @n\n";

        Warnings(Text)
            .ShouldBe([
                SqlParseError.Create(SqlParseErrorKind.VariableNotWritten, TextSpans.Of(Text, "@Missing"), "@Missing"),
            ]);
    }

    // A variable is written where the query writes it in any spelling: in its SQL, an inline default included, or in
    // the default of a -- token: marker of one of its tokens.  A comment, and a marker's default of another token, are
    // no place it is written.
    [Theory]
    [InlineData("SELECT @N\n", true)]
    [InlineData("SELECT {{f:LIMIT @n}}\n", true)]
    [InlineData("-- token: {{g:LIMIT @n}}\nSELECT {{g}}\n", true)]
    [InlineData("-- token: {{g:LIMIT @n}}\nSELECT 1\n", false)]
    [InlineData("SELECT 1 -- @n\n", false)]
    [InlineData("SELECT '@n'\n", false)]
    public void Parse_VariableWrittenSomewhere_IsNotWarned(string rest, bool written)
    {
        var text = "-- name: Q\n-- variable: @n\n" + rest;

        Warnings(text).Length.ShouldBe(written ? 0 : 1);
    }

    // A marker with an item that is not a name gives none of its names, so a name before that item is no variable that
    // a -- param: marker could also declare.
    [Fact]
    public void Parse_VariableMarkerWithAnItemThatIsNotAName_GivesNoneOfItsNames()
    {
        const string Text = "-- name: Q\n-- variable: @n, m\n-- param: @n int\nSELECT @n\n";

        Errors(Text)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.InvalidMarkerValue,
                    TextSpans.Of(Text, "@n, m"),
                    "variable: @n, m",
                    ""
                ),
            ]);
    }

    [Fact]
    public void Parse_VariableMarkerWithoutAValue_IsInvalid()
    {
        const string Text = "-- name: Q\n-- variable:\nSELECT @n\n";

        Errors(Text)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.InvalidMarkerValue,
                    TextSpans.Of(Text, "-- variable:"),
                    "variable:",
                    ""
                ),
            ]);
    }

    private static string[] Parameters(SqlBlock block) =>
        [
            .. block.Parameters.Select(static parameter =>
                parameter.Name
                + ":"
                + (parameter.Type ?? "<none>")
                + ":"
                + Nullability(parameter.Nullable)
                + (parameter.IsDeclared ? ":declared" : string.Empty)
            ),
        ];

    private static string Nullability(bool? nullable)
    {
        if (nullable is not { } value)
        {
            return "<unsaid>";
        }

        return value ? "null" : "not null";
    }

    [Theory]
    [InlineData("@a", "a:<none>:<unsaid>:declared")]
    [InlineData("@a int", "a:int:<unsaid>:declared")]
    [InlineData("@a null", "a:<none>:null:declared")]
    [InlineData("@a not null", "a:<none>:not null:declared")]
    [InlineData("@a timestamptz null", "a:timestamptz:null:declared")]
    [InlineData("@a decimal(18, 2) not null", "a:decimal(18, 2):not null:declared")]
    [InlineData("@a double precision", "a:double precision:<unsaid>:declared")]
    // As people type it.
    [InlineData("@a\tint\tNULL", "a:int:null:declared")]
    [InlineData("@a int NOT  NULL", "a:int:not null:declared")]
    [InlineData("@A int", "a:int:<unsaid>:declared")]
    // A type that only ends in the letters of the word.
    [InlineData("@a mynull", "a:mynull:<unsaid>:declared")]
    [InlineData("@a knot null", "a:knot:null:declared")]
    public void Parse_ParamMarker_GivesItsParameterATypeAndNullability(string value, string expected) =>
        Parameters(Blocks("-- name: Q\n-- param: " + value + "\nSELECT @a\n").ShouldHaveSingleItem())
            .ShouldBe([expected]);

    // The marker reads a name as the SQL does: under mssql, as SQL Server reads a variable's name.
    [Fact]
    public void Parse_ParamMarkerOfAnMssqlFileWithALetterNumber_DeclaresItsName() =>
        Parameters(Blocks("-- dialect: mssql\n-- name: Q\n-- param: @xⅠ int\nSELECT @xⅠ\n").ShouldHaveSingleItem())
            .ShouldBe(["xⅠ:int:<unsaid>:declared"]);

    // A name never starts with the prefix, though SQL Server takes "@" inside one.
    [Fact]
    public void Parse_ParamMarkerOfAnMssqlFileWithTwoPrefixes_IsSqlsrc111()
    {
        const string Value = "@@x int";
        const string Text = "-- dialect: mssql\n-- name: Q\n-- param: " + Value + "\nSELECT 1\n";

        Errors(Text)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.InvalidMarkerValue,
                    TextSpans.Of(Text, Value),
                    "param: " + Value,
                    ""
                ),
            ]);
    }

    [Fact]
    public void Parse_ParamMarkerWithWindowsLineEndings_IsRead() =>
        Parameters(Blocks("-- name: Q\r\n-- param: @a int null  \r\nSELECT @a\r\n").ShouldHaveSingleItem())
            .ShouldBe(["a:int:null:declared"]);

    [Fact]
    public void Parse_ParameterList_IsTheSqlsParametersThenTheDeclaredOnesInMarkerOrder()
    {
        const string Text =
            "-- name: Q\n-- param: @z int\n-- param: @b text null\n-- param: @y int\nSELECT @a, @b {{f}}\n";

        Parameters(Blocks(Text).ShouldHaveSingleItem())
            .ShouldBe([
                "a:<none>:<unsaid>",
                "b:text:null:declared",
                "z:int:<unsaid>:declared",
                "y:int:<unsaid>:declared",
            ]);
    }

    [Fact]
    public void Parse_TheSameDeclarationTwice_IsNotAConflict() =>
        Parameters(
                Blocks("-- name: Q\n-- param: @a int null\n-- param: @A int null\nSELECT @a\n").ShouldHaveSingleItem()
            )
            .ShouldBe(["a:int:null:declared"]);

    [Theory]
    [InlineData("@a text")]
    [InlineData("@a int null")]
    [InlineData("@a INT")]
    [InlineData("@a")]
    public void Parse_TwoDeclarationsOfOneParameterThatDiffer_Conflict(string second)
    {
        var text = "-- name: Q\n-- param: @a int\n-- param: " + second + "\nSELECT @a\n";

        Errors(text)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.ConflictingSettings,
                    new TextSpan(
                        text.IndexOf("-- param: " + second + "\n", StringComparison.Ordinal) + 10,
                        second.Length
                    ),
                    "param: " + second
                ),
            ]);
    }

    [Theory]
    [InlineData("-- param: @a -> UserId", null, null, "UserId")]
    [InlineData("-- param: @a null -> UserId", null, true, "UserId")]
    [InlineData("-- param: @a int4 not null -> App.UserId", "int4", false, "global::App.UserId")]
    [InlineData(
        "-- param: @a double precision -> System.Collections.Generic.List<UserId>",
        "double precision",
        null,
        "global::System.Collections.Generic.List<UserId>"
    )]
    // As people type it.
    [InlineData("-- param: @a\t->\tUserId  ", null, null, "UserId")]
    [InlineData("-- param: @a int4 ->UserId", "int4", null, "UserId")]
    [InlineData("-- param: @a->UserId", null, null, "UserId")]
    [InlineData("-- param: @a NOT NULL -> global::UserId", null, false, "global::UserId")]
    // A -> inside quotes, or that does not stand after white space, is part of the type.
    [InlineData("-- param: @a \"odd -> name\" -> UserId", "\"odd -> name\"", null, "UserId")]
    [InlineData("-- param: @a my->type", "my->type", null, null)]
    // The word json alone is a type of that name: the opt-in needs a type after it.
    [InlineData("-- param: @a -> json", null, null, "json")]
    public void Parse_ParamMarkerWithACSharpType_GivesItsParameterThatType(
        string marker,
        string? type,
        bool? nullable,
        string? clrType
    )
    {
        var parameter = Blocks("-- name: Q\n" + marker + "\nSELECT @a\n")
            .ShouldHaveSingleItem()
            .Parameters.ShouldHaveSingleItem();

        parameter.ShouldBe(new SqlQueryParameter("a", type, nullable, true, clrType));
    }

    // The word json and white space before the C# type is the JSON opt-in.
    [Theory]
    [InlineData("-- param: @a -> json OrderMetadata", null, null, "OrderMetadata")]
    [InlineData("-- param: @a jsonb null -> json OrderMetadata", "jsonb", true, "OrderMetadata")]
    [InlineData("-- param: @a text not null ->JSON\tApp.OrderMetadata", "text", false, "global::App.OrderMetadata")]
    [InlineData("-- param: @a -> json json", null, null, "json")]
    public void Parse_ParamMarkerWithTheJsonOptIn_GivesItsParameterTheTypeAndTheOptIn(
        string marker,
        string? type,
        bool? nullable,
        string clrType
    )
    {
        var parameter = Blocks("-- name: Q\n" + marker + "\nSELECT @a\n")
            .ShouldHaveSingleItem()
            .Parameters.ShouldHaveSingleItem();

        parameter.ShouldBe(new SqlQueryParameter("a", type, nullable, true, clrType, IsJson: true));
    }

    // A parameter that only the marker declares keeps its C# type too.
    [Fact]
    public void Parse_DeclaredOnlyParameterWithACSharpType_KeepsIt() =>
        Blocks("-- name: Q\n-- param: @page int4 -> PageNumber\nSELECT 1 {{tail:LIMIT @page}}\n")
            .ShouldHaveSingleItem()
            .Parameters.ShouldBe([new SqlQueryParameter("page", "int4", null, true, "PageNumber")]);

    [Theory]
    [InlineData("-- param: @a -> default")]
    [InlineData("-- param: @a -> Default")]
    [InlineData("-- param: @a -> int?")]
    [InlineData("-- param: @a ->")]
    [InlineData("-- param: @a int4 -> UserId more")]
    [InlineData("-- param: @a -> -> UserId")]
    [InlineData("-- param: @a -> json default")]
    [InlineData("-- param: @a -> json int?")]
    [InlineData("-- param: @a -> json UserId more")]
    public void Parse_ParamMarkerOfABadCSharpType_IsSqlsrc111(string marker)
    {
        var text = "-- name: Q\n" + marker + "\nSELECT @a\n";
        var value = marker["-- param: ".Length..];

        Errors(text)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.InvalidMarkerValue,
                    TextSpans.Of(text, value),
                    "param: " + value,
                    ""
                ),
            ]);
    }

    [Theory]
    [InlineData("@a -> OtherId")]
    [InlineData("@a -> App.UserId")]
    [InlineData("@a -> json UserId")]
    [InlineData("@a")]
    public void Parse_TwoParamMarkersOfDifferentCSharpTypes_IsSqlsrc112(string second)
    {
        var text = "-- name: Q\n-- param: @a -> UserId\n-- param: " + second + "\nSELECT @a\n";

        Errors(text)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.ConflictingSettings,
                    new TextSpan(
                        text.IndexOf("-- param: " + second + "\n", StringComparison.Ordinal) + 10,
                        second.Length
                    ),
                    "param: " + second
                ),
            ]);
    }

    [Fact]
    public void Parse_TwoParamMarkersOfTheSameJsonOptIn_IsNotAConflict() =>
        Blocks("-- name: Q\n-- param: @a -> json UserId\n-- param: @A -> JSON UserId\nSELECT @a\n")
            .ShouldHaveSingleItem()
            .Parameters.ShouldBe([new SqlQueryParameter("a", null, null, true, "UserId", IsJson: true)]);

    [Fact]
    public void Parse_TwoParamMarkersOfTheSameCSharpType_IsNotAConflict() =>
        Blocks("-- name: Q\n-- param: @a -> UserId\n-- param: @A  ->  UserId\nSELECT @a\n")
            .ShouldHaveSingleItem()
            .Parameters.ShouldBe([new SqlQueryParameter("a", null, null, true, "UserId")]);

    [Theory]
    [InlineData("a int")]
    [InlineData("@")]
    [InlineData("@ a")]
    [InlineData("@a-b int")]
    [InlineData("@a,@b")]
    [InlineData(":a int")]
    public void Parse_ParamMarkerWithoutAPrefixedNameOnItsOwn_IsInvalid(string value)
    {
        var text = "-- name: Q\n-- param: " + value + "\nSELECT 1\n";

        Errors(text)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.InvalidMarkerValue,
                    TextSpans.Of(text, value),
                    "param: " + value,
                    ""
                ),
            ]);
    }

    [Theory]
    [InlineData("@page")]
    [InlineData("@page null")]
    [InlineData("@page not null")]
    [InlineData("@page -> PageNumber")]
    public void Parse_DeclaredOnlyParameterWithoutAType_IsAnError(string value)
    {
        var text = "-- name: Q\n-- param: " + value + "\nSELECT 1 {{tail:LIMIT @page}}\n";

        Errors(text)
            .ShouldBe([
                SqlParseError.Create(SqlParseErrorKind.MissingParameterType, TextSpans.Of(text, value), "@page"),
            ]);
    }

    // A marker's default is compared without its comment, and the parameter is still found in the default as written.
    [Theory]
    [InlineData("-- name: Q\nSELECT @a {{f:AND x = @b AND y = @a}}\n", "@b")]
    [InlineData("-- name: Q\n-- token: {{f:AND x = @b AND y = '@c'}}\nSELECT 1 {{f}}\n", "@b")]
    [InlineData("-- name: Q\n-- token: {{f:/* c */ @p}}\nSELECT {{f}}\n", "@p")]
    public void Parse_ParameterOnlyInADefault_MustBeDeclaredWhereItIsWritten(string text, string parameter) =>
        Errors(text)
            .ShouldBe([
                SqlParseError.Create(SqlParseErrorKind.UndeclaredParameter, TextSpans.Of(text, parameter), parameter),
            ]);

    [Fact]
    public void Parse_ParameterInADefaultThatIsDeclaredWithAType_IsADeclaredOnlyParameter() =>
        Parameters(
                Blocks("-- name: Q\n-- param: @b int\n-- token: {{g:OFFSET @b}}\nSELECT @a {{f:LIMIT @b}} {{g}}\n")
                    .ShouldHaveSingleItem()
            )
            .ShouldBe(["a:<none>:<unsaid>", "b:int:<unsaid>:declared"]);

    // The query does not hold the token, so its marker's default is not the query's.
    [Fact]
    public void Parse_ParameterInTheDefaultOfATokenTheQueryLacks_IsNotChecked() =>
        Blocks("-- name: Q\n-- token: {{other:@x}}\nSELECT 1\n").ShouldHaveSingleItem().Parameters.ShouldBeEmpty();

    // A fragment passed at run time may use it.
    [Fact]
    public void Parse_DeclaredParameterThatNothingHolds_IsKept() =>
        Parameters(Blocks("-- name: Q\n-- param: @later int\nSELECT 1 {{f}}\n").ShouldHaveSingleItem())
            .ShouldBe(["later:int:<unsaid>:declared"]);

    [Fact]
    public void Parse_ParamMarkerInAFileWithoutNameMarker_IsAllowed() =>
        Parameters(Blocks("-- param: @a int\nSELECT @a\n").ShouldHaveSingleItem())
            .ShouldBe(["a:int:<unsaid>:declared"]);

    [Fact]
    public void Parse_ParameterInsideAToken_IsNotAParameterOfTheSql()
    {
        var block = Blocks("-- name: Q\n-- param: @b int\nSELECT @a {{f:AND x = @b}} {{t}}@c\n").ShouldHaveSingleItem();

        block.Parameters.Select(static parameter => parameter.Name).ShouldBe(["a", "c", "b"]);
    }

    [Fact]
    public void Parse_ParameterInsideAnIgnoredToken_IsAParameterOfTheSql() =>
        Blocks("-- name: Q\n-- token-ignore: f\nSELECT {{f:@b}}\n")
            .ShouldHaveSingleItem()
            .Parameters.Select(static parameter => parameter.Name)
            .ShouldBe(["b"]);

    [Fact]
    public void Parse_SqlServerParameterInASecondSpelling_IsAWarningAtThatSpelling()
    {
        const string Text = "-- name: Q\nUPDATE dbo.t SET a = @Id WHERE b = @id\n";

        Warnings(Text, SqlDialect.SqlServer)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.ParameterInTwoSpellings,
                    TextSpans.Of(Text, "@id"),
                    "@id",
                    "@Id"
                ),
            ]);
        Parameters(Blocks(Text, dialect: SqlDialect.SqlServer).ShouldHaveSingleItem()).ShouldBe(["Id:<none>:<unsaid>"]);
    }

    [Fact]
    public void Parse_EachExtraSpelling_IsWarnedOnceAtItsFirstPlace()
    {
        const string Text = "-- name: Q\nSELECT @Id, @id, @ID, @id\n";

        Warnings(Text, SqlDialect.SqlServer)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.ParameterInTwoSpellings,
                    TextSpans.Of(Text, "@id"),
                    "@id",
                    "@Id"
                ),
                SqlParseError.Create(
                    SqlParseErrorKind.ParameterInTwoSpellings,
                    TextSpans.Of(Text, "@ID"),
                    "@ID",
                    "@Id"
                ),
            ]);
    }

    [Fact]
    public void Parse_SpellingInATokenDefault_IsWarned()
    {
        const string InSql = "-- name: Q\nSELECT a FROM t WHERE a = @Id {{f:AND b = @id}}\n";
        const string InMarker =
            "-- name: Q\n-- param: @Id int\n-- token: {{f:AND b = @id}}\nSELECT a FROM t WHERE 1 = 1 {{f}}\n";

        Warnings(InSql, SqlDialect.SqlServer)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.ParameterInTwoSpellings,
                    TextSpans.Of(InSql, "@id"),
                    "@id",
                    "@Id"
                ),
            ]);
        Warnings(InMarker, SqlDialect.SqlServer)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.ParameterInTwoSpellings,
                    TextSpans.Of(InMarker, "@id"),
                    "@id",
                    "@Id"
                ),
            ]);
    }

    // A parameter that only the marker brings keeps the marker's spelling, and the defaults' spellings are compared
    // against it.
    [Theory]
    [InlineData("-- name: Q\n-- param: @Id int\nSELECT 1 {{f:AND b = @id}}\n")]
    [InlineData("-- name: Q\n-- param: @Id int\n-- token: {{f:AND b = @id}}\nSELECT 1 {{f}}\n")]
    public void Parse_ParameterOnlyAMarkerBrings_KeepsTheMarkersSpelling(string text)
    {
        Warnings(text, SqlDialect.SqlServer)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.ParameterInTwoSpellings,
                    TextSpans.Of(text, "@id"),
                    "@id",
                    "@Id"
                ),
            ]);
        Parameters(Blocks(text, dialect: SqlDialect.SqlServer).ShouldHaveSingleItem())
            .ShouldBe(["Id:int:<unsaid>:declared"]);
    }

    // The marker names the parameter by its own spelling, and the list keeps the SQL's.
    [Fact]
    public void Parse_ParamMarkerInAnotherSpelling_IsNotWarned()
    {
        const string Text = "-- name: Q\n-- param: @Id int\nSELECT @id\n";

        Warnings(Text, SqlDialect.SqlServer).ShouldBeEmpty();
        Parameters(Blocks(Text, dialect: SqlDialect.SqlServer).ShouldHaveSingleItem())
            .ShouldBe(["id:int:<unsaid>:declared"]);
    }

    [Theory]
    [InlineData("-- name: Q\nSELECT @Id, @id\n", "postgres")]
    [InlineData("-- name: Q\nSELECT @Id, @id\n", "ansi")]
    [InlineData("-- name: Q\nSELECT @Id {{f:@id}}\n", "postgres")]
    [InlineData("-- name: Q\nSELECT @Id {{f:@id}}\n", "ansi")]
    [InlineData("-- name: Q\n-- token: {{f:@id}}\nSELECT @Id {{f}}\n", "postgres")]
    [InlineData("-- name: Q\n-- token: {{f:@id}}\nSELECT @Id {{f}}\n", "ansi")]
    [InlineData("-- name: Q\nSELECT @Id, @Id\n", "mssql")]
    [InlineData("-- name: Q\nSELECT @Id {{f:@Id}}\n", "mssql")]
    [InlineData("-- name: Q\n-- token: {{f:@Id}}\nSELECT @Id {{f}}\n", "mssql")]
    [InlineData("-- name: Q\nDECLARE @n int = 1; SELECT @N\n", "mssql")]
    [InlineData("-- name: Q\nSELECT @Id, '@id' -- @id\n", "mssql")]
    [InlineData("-- name: Q\n-- generator: keep-comments\nSELECT @Id, '@id' -- @id\n", "mssql")]
    [InlineData("-- name: A\nSELECT @Id\n-- name: B\nSELECT @id\n", "mssql")]
    public void Parse_NoSecondSpellingOfAParameter_IsNotWarned(string text, string dialect)
    {
        var choice = dialect switch
        {
            "postgres" => SqlDialect.PostgreSql,
            "mssql" => SqlDialect.SqlServer,
            _ => SqlDialect.Ansi,
        };

        Warnings(text, choice).ShouldBeEmpty();
    }

    // The places are found in the order of the SQL, then the inline defaults, then the markers' defaults.
    [Theory]
    [InlineData("-- name: Q\nSELECT a FROM t WHERE 1 = 1 {{f:AND b = @id}} AND c = @Id AND d = @id\n")]
    [InlineData("-- name: Q\n-- token: {{f:AND b = @id}}\nSELECT a FROM t WHERE c = @Id {{f}} {{g:AND d = @id}}\n")]
    public void Parse_ExtraSpellingAtSeveralPlaces_IsWarnedAtItsFirstInTheFile(string text)
    {
        Warnings(text, SqlDialect.SqlServer)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.ParameterInTwoSpellings,
                    TextSpans.Of(text, "@id"),
                    "@id",
                    "@Id"
                ),
            ]);
    }

    // The first row is an error of the lexer, which stops the parse before the parser runs; the second is the
    // parser's own, found after the query holding the spelling has been read.
    [Theory]
    [InlineData("-- name: Q\nSELECT @Id, @id\n-- name: R\nSELECT 'open\n")]
    [InlineData("-- name: Q\nSELECT @Id, @id\n-- name: Q\nSELECT 1\n")]
    public void Parse_FileWithAnErrorAndASecondSpelling_HasNoWarnings(string text)
    {
        var result = SqlFileParser.Parse(text, "Query.sql", UnreleasedEngines.Off, SqlDialect.SqlServer);

        result.Errors.ShouldNotBeEmpty();
        result.Warnings.ShouldBeEmpty();
    }

    // The two are found in the order of the places in the SQL and the defaults, which is not the file's.
    [Fact]
    public void Parse_ExtraSpellingsFoundOutOfOrder_AreWarnedInFileOrder()
    {
        const string Text = "-- name: Q\nSELECT @Id {{f:@ID}}, @id\n";

        Warnings(Text, SqlDialect.SqlServer)
            .ShouldBe([
                SqlParseError.Create(
                    SqlParseErrorKind.ParameterInTwoSpellings,
                    TextSpans.Of(Text, "@ID"),
                    "@ID",
                    "@Id"
                ),
                SqlParseError.Create(
                    SqlParseErrorKind.ParameterInTwoSpellings,
                    TextSpans.Of(Text, "@id"),
                    "@id",
                    "@Id"
                ),
            ]);
    }

    private const string AsOneValue = "is used here as one value";

    private const string InATokensDefault = "stands here in a token's default, which the method cannot expand";

    private const string WithJson = "has a -- param: marker that says json, which a list cannot hold";

    private static SqlParseError ListMisused(TextSpan span, string parameter, string reason) =>
        SqlParseError.Create(SqlParseErrorKind.ListParameterMisused, span, parameter, reason);

    // A list that a NOT negates, or whose truth is used as a value, in any of its uses says so, for PostgreSQL's
    // describer.
    [Theory]
    [InlineData("SELECT id FROM t WHERE a = @a AND id IN @ids", false)]
    [InlineData("SELECT id FROM t WHERE a = @a AND id NOT IN @ids", true)]
    [InlineData("SELECT id FROM t WHERE a = @a AND (id in @ids OR parent_id IN /* any */ @ids)", false)]
    [InlineData("SELECT id FROM t WHERE a = @a AND (id IN @ids OR NOT (parent_id IN @ids))", true)]
    [InlineData("SELECT id FROM t WHERE NOT a = @a AND id IN @ids", false)]
    [InlineData("SELECT id FROM t WHERE a = @a AND (id IN @ids) IS FALSE", true)]
    public void Parse_ParameterAfterIn_IsAList(string sql, bool negated) =>
        Blocks("-- name: Q\n" + sql + "\n")
            .ShouldHaveSingleItem()
            .Parameters.ShouldBe([
                new SqlQueryParameter("a", null, null, false),
                new SqlQueryParameter("ids", null, null, false, IsList: true, HasNegatedUse: negated),
            ]);

    [Theory]
    [InlineData("SELECT id FROM t WHERE (@ids IS NULL OR id IN @ids)", false)]
    [InlineData("SELECT id FROM t WHERE @ids IS NOT NULL AND id NOT IN @ids", true)]
    [InlineData("SELECT id FROM t WHERE id IN @ids OR @ids is null", false)]
    public void Parse_ListWithANullTest_HasNullTest(string sql, bool negated) =>
        Blocks("-- name: Q\n" + sql + "\n")
            .ShouldHaveSingleItem()
            .Parameters.ShouldBe([
                new SqlQueryParameter(
                    "ids",
                    null,
                    null,
                    false,
                    IsList: true,
                    HasNullTest: true,
                    HasNegatedUse: negated
                ),
            ]);

    // A null test matters only of a list, so a parameter that has only null tests is one value.
    [Theory]
    [InlineData("SELECT id FROM t WHERE @a IS NULL")]
    [InlineData("SELECT id FROM t WHERE @a IS NOT NULL AND id IN @ids")]
    public void Parse_ParameterWithOnlyANullTest_IsNotAList(string sql) =>
        Blocks("-- name: Q\n" + sql + "\n")
            .ShouldHaveSingleItem()
            .Parameters[0]
            .ShouldBe(new SqlQueryParameter("a", null, null, false));

    // Each use as a value is reported where it is written, wherever it stands in the SQL.
    [Theory]
    [InlineData("SELECT @ids FROM t WHERE id IN @ids", false)]
    [InlineData("SELECT id FROM t WHERE id IN @ids OR parent_id = @ids", true)]
    [InlineData("SELECT id FROM t WHERE id IN @ids OR parent_id IN (@ids)", true)]
    public void Parse_ListUsedAsAValue_IsSqlsrc126(string sql, bool last)
    {
        var text = "-- name: Q\n" + sql + "\n";

        Errors(text).ShouldBe([ListMisused(TextSpans.Of(text, "@ids", last), "@ids", AsOneValue)]);
    }

    [Fact]
    public void Parse_ListUsedAsAValueTwice_IsReportedAtEachUse()
    {
        const string Text = "-- name: Q\nSELECT @ids, @ids + 1 FROM t WHERE id IN @ids\n";
        var first = Text.IndexOf("@ids", StringComparison.Ordinal);
        var second = Text.IndexOf("@ids", first + 1, StringComparison.Ordinal);

        Errors(Text)
            .ShouldBe([
                ListMisused(new TextSpan(first, 4), "@ids", AsOneValue),
                ListMisused(new TextSpan(second, 4), "@ids", AsOneValue),
            ]);
    }

    // The error names the parameter as it is written where it is used.
    [Fact]
    public void Parse_ListUsedAsAValueInAnotherSpelling_NamesThatSpelling()
    {
        const string Text = "-- name: Q\nSELECT id FROM t WHERE id IN @IDS OR parent_id = @ids\n";

        Errors(Text).ShouldBe([ListMisused(TextSpans.Of(Text, "@ids"), "@ids", AsOneValue)]);
    }

    // A token's default is the caller's text at run time, so any use of a list there is reported, at that use.
    [Theory]
    [InlineData("-- name: Q\nSELECT id FROM t WHERE id IN @ids {{f:AND parent_id IN @ids}}\n", true)]
    [InlineData("-- name: Q\nSELECT id FROM t WHERE id IN @ids {{f:AND parent_id = @ids}}\n", true)]
    [InlineData("-- name: Q\nSELECT id FROM t WHERE id IN @ids {{f:OR @ids IS NULL}}\n", true)]
    [InlineData("-- name: Q\n-- token: {{f:AND parent_id = @ids}}\nSELECT id FROM t WHERE id IN @ids {{f}}\n", false)]
    [InlineData("-- name: Q\n-- token: {{f:AND parent_id IN @ids}}\nSELECT id FROM t WHERE id IN @ids {{f}}\n", false)]
    [InlineData("-- name: Q\n-- token: {{f:OR @ids IS NOT NULL}}\nSELECT id FROM t WHERE id IN @ids {{f}}\n", false)]
    public void Parse_ListInATokenDefault_IsSqlsrc126(string text, bool last) =>
        Errors(text).ShouldBe([ListMisused(TextSpans.Of(text, "@ids", last), "@ids", InATokensDefault)]);

    // Even when the parameter is no list outside the default, the method cannot expand one in it.
    [Theory]
    [InlineData("-- name: Q\n-- param: @x int\nSELECT id FROM t {{f:WHERE id IN @x}}\n")]
    [InlineData("-- name: Q\n-- param: @x int\n-- token: {{f:WHERE id IN @x}}\nSELECT id FROM t {{f}}\n")]
    [InlineData("-- name: Q\nSELECT id FROM t WHERE a = @x {{f:AND id IN @x}}\n")]
    public void Parse_BareInInATokenDefault_IsSqlsrc126(string text) =>
        Errors(text).ShouldBe([ListMisused(TextSpans.Of(text, "@x", last: true), "@x", InATokensDefault)]);

    // Declaring the parameter would not make the default one that the method can expand, nor would rewriting the IN
    // declare it, so both are reported.
    [Fact]
    public void Parse_BareInInATokenDefaultOfAnUndeclaredParameter_IsBothErrors()
    {
        const string Text = "-- name: Q\nSELECT id FROM t {{f:WHERE id IN @x}}\n";

        Errors(Text)
            .ShouldBe([
                SqlParseError.Create(SqlParseErrorKind.UndeclaredParameter, TextSpans.Of(Text, "@x"), "@x"),
                ListMisused(TextSpans.Of(Text, "@x"), "@x", InATokensDefault),
            ]);
    }

    [Theory]
    [InlineData("@ids -> json Tag")]
    [InlineData("@ids jsonb null -> json App.Tag")]
    public void Parse_ListWithJsonMarker_IsSqlsrc126(string value)
    {
        var text = "-- name: Q\n-- param: " + value + "\nSELECT id FROM t WHERE id IN @ids\n";

        Errors(text).ShouldBe([ListMisused(TextSpans.Of(text, value), "@ids", WithJson)]);
    }

    // A json opt-in on a parameter that is no list is the JSON opt-in.
    [Fact]
    public void Parse_JsonMarkerOnAParameterInParentheses_IsNotAList() =>
        Blocks("-- name: Q\n-- param: @a -> json Tag\nSELECT id FROM t WHERE id IN (@a)\n")
            .ShouldHaveSingleItem()
            .Parameters.ShouldBe([new SqlQueryParameter("a", null, null, true, "Tag", IsJson: true)]);

    // The marker describes each element, and its null says the list itself may be null.
    [Theory]
    [InlineData("SELECT id FROM t WHERE category IN @ids", false)]
    [InlineData("SELECT id FROM t WHERE @ids IS NULL OR category NOT IN @ids", true)]
    public void Parse_ListMarker_GivesTheElementsTypeAndTheListsNullability(string sql, bool hasNullTest) =>
        Blocks("-- name: Q\n-- param: @ids text null -> Category\n" + sql + "\n")
            .ShouldHaveSingleItem()
            .Parameters.ShouldBe([
                new SqlQueryParameter(
                    "ids",
                    "text",
                    true,
                    true,
                    "Category",
                    IsList: true,
                    HasNullTest: hasNullTest,
                    HasNegatedUse: hasNullTest
                ),
            ]);

    [Fact]
    public void Parse_ListSpelledTwoWays_IsOneList()
    {
        const string Text = "-- name: Q\nSELECT id FROM t WHERE (@ids IS NULL OR id IN @IDS)\n";

        var result = SqlFileParser.Parse(Text, "Query.sql", UnreleasedEngines.Off, SqlDialect.PostgreSql);

        result.Errors.ShouldBeEmpty();
        result.Warnings.ShouldBeEmpty();
        result
            .Blocks.ShouldHaveSingleItem()
            .Parameters.ShouldBe([new SqlQueryParameter("ids", null, null, false, IsList: true, HasNullTest: true)]);
    }

    // SQL Server may compare names by case, so the second spelling is still warned of.
    [Fact]
    public void Parse_SqlServerListSpelledTwoWays_IsOneListAndAWarning()
    {
        const string Text = "-- name: Q\nSELECT id FROM t WHERE (@ids IS NULL OR id IN @IDS)\n";

        var result = SqlFileParser.Parse(Text, "Query.sql", UnreleasedEngines.Off, SqlDialect.SqlServer);

        result.Warnings.ShouldBe([
            SqlParseError.Create(SqlParseErrorKind.ParameterInTwoSpellings, TextSpans.Of(Text, "@IDS"), "@IDS", "@ids"),
        ]);
        result
            .Blocks.ShouldHaveSingleItem()
            .Parameters.ShouldBe([new SqlQueryParameter("ids", null, null, false, IsList: true, HasNullTest: true)]);
    }

    private static SqlParseError RefusedEmpty(TextSpan span, string parameter, string place) =>
        SqlParseError.Create(SqlParseErrorKind.NegatedListRefusedEmpty, span, parameter, place);

    // A list that a NOT reaches is sent empty as a subquery, which SQL Server refuses inside an aggregate.  Only a
    // method sends a list, so the error is the method's, and the file still parses.
    [Fact]
    public void Parse_SqlServerNegatedListInAnAggregateTwice_IsReportedAtEachUseAsWritten()
    {
        const string Text =
            "-- name: Q\nSELECT SUM(IIF(id NOT IN @ids, 1, 0)) AS a, SUM(IIF(id + 1 NOT IN @IDS, 1, 0)) AS b FROM t\n";

        Blocks(Text, dialect: SqlDialect.SqlServer)
            .ShouldHaveSingleItem()
            .MethodErrors.ShouldBe([
                RefusedEmpty(TextSpans.Of(Text, "@ids"), "@ids", "inside an aggregate"),
                RefusedEmpty(TextSpans.Of(Text, "@IDS"), "@IDS", "inside an aggregate"),
            ]);
    }

    // The error names where the list stands, and an aggregate before the clause around it.
    [Theory]
    [InlineData("SELECT COUNT(*) AS c FROM t GROUP BY CASE WHEN id NOT IN @ids THEN 1 END", "in a GROUP BY")]
    [InlineData("SELECT COUNT(*) AS c FROM t GROUP BY ROLLUP (CASE WHEN NOT (id IN @ids) THEN 1 END)", "in a GROUP BY")]
    [InlineData(
        "UPDATE t SET s = 'x' OUTPUT CASE WHEN inserted.id NOT IN @ids THEN 1 END AS f WHERE id = 1",
        "in an OUTPUT clause"
    )]
    [InlineData("SELECT g FROM t GROUP BY g, (SELECT SUM(IIF(id NOT IN @ids, 1, 0)) FROM u)", "inside an aggregate")]
    public void Parse_SqlServerNegatedListWhereAnEmptyListIsRefused_NamesThePlace(string sql, string place)
    {
        var text = "-- name: Q\n" + sql + "\n";

        Blocks(text, dialect: SqlDialect.SqlServer)
            .ShouldHaveSingleItem()
            .MethodErrors.ShouldBe([RefusedEmpty(TextSpans.Of(text, "@ids"), "@ids", place)]);
    }

    // SQL Server takes the subquery in a windowed aggregate.
    [Theory]
    [InlineData("SELECT SUM(CASE WHEN s NOT IN @ids THEN 1 END) OVER (PARTITION BY g) AS c FROM t")]
    [InlineData("SELECT SUM(x) OVER (PARTITION BY CASE WHEN s NOT IN @ids THEN 1 END) AS c FROM t")]
    public void Parse_SqlServerNegatedListInAWindowedAggregate_HasNone(string sql) =>
        Blocks("-- name: Q\n" + sql + "\n", dialect: SqlDialect.SqlServer)
            .ShouldHaveSingleItem()
            .MethodErrors.ShouldBeEmpty();

    // SQL Server takes the one NULL of a list that no NOT reaches anywhere, and the subquery outside an aggregate, a
    // GROUP BY or an OUTPUT clause.
    [Theory]
    [InlineData("SELECT COUNT(IIF(id IN @ids, 1, NULL)) AS c FROM t")]
    [InlineData("SELECT COUNT(*) AS c FROM t GROUP BY CASE WHEN id IN @ids THEN 1 END")]
    [InlineData("SELECT COUNT(*) AS c FROM t WHERE id NOT IN @ids")]
    public void Parse_SqlServerListThatTakesAnEmptyForm_HasNone(string sql) =>
        Blocks("-- name: Q\n" + sql + "\n", dialect: SqlDialect.SqlServer)
            .ShouldHaveSingleItem()
            .MethodErrors.ShouldBeEmpty();

    // A NOT ends at the clause after it, so the NOT of a WHERE never reaches a list in the HAVING after it.
    [Fact]
    public void Parse_SqlServerNotInAWhereBeforeAnAggregate_HasNone() =>
        Blocks(
                "-- name: Q\nSELECT g, COUNT(*) AS c FROM t WHERE NOT EXISTS (SELECT 1 FROM u WHERE u.id = t.id)"
                    + " GROUP BY g HAVING SUM(CASE WHEN s IN @ids THEN 1 END) > 0\n",
                dialect: SqlDialect.SqlServer
            )
            .ShouldHaveSingleItem()
            .MethodErrors.ShouldBeEmpty();

    // A name the query declares is a variable of the batch, and no list.
    [Fact]
    public void Parse_DeclaredVariableNegatedInAnAggregate_HasNone() =>
        Blocks(
                "-- name: Q\nDECLARE @ids int = 1;\nSELECT COUNT(IIF(id NOT IN @ids, 1, NULL)) AS c FROM t\n",
                dialect: SqlDialect.SqlServer
            )
            .ShouldHaveSingleItem()
            .MethodErrors.ShouldBeEmpty();

    [Fact]
    public void Parse_PostgresNegatedListInAnAggregate_HasNone() =>
        Blocks(
                "-- name: Q\nSELECT COUNT(CASE WHEN id NOT IN @ids THEN 1 END) AS c FROM t\n",
                dialect: SqlDialect.PostgreSql
            )
            .ShouldHaveSingleItem()
            .MethodErrors.ShouldBeEmpty();

    // MySQL reads where each list stands for neither rule: a list under a NOT inside COUNT has no error, and no list is
    // sent empty as one NULL.
    [Fact]
    public void Parse_MySqlNegatedListInAnAggregate_HasNoErrorAndKeepsTheSubquery()
    {
        var block = Blocks(
                "-- name: Q\nSELECT COUNT(CASE WHEN id NOT IN @ids THEN 1 END) AS c FROM t WHERE a IN @ids\n",
                dialect: new SqlDialectChoice(SqlDialect.MySql, SqlDialectOptions.None)
            )
            .ShouldHaveSingleItem();

        block.MethodErrors.ShouldBeEmpty();
        block
            .Segments.Where(static segment => segment.Kind == SqlSegmentKind.List)
            .ShouldAllBe(static segment => !segment.EmptyIsNull);
    }
}
