using System;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using SqlSource.Generation.Emitting;
using SqlSource.Parsing.Tokens;
using SqlSource.Settings;
using SqlSource.Testing.Generator;
using SqlSource.Testing.Snapshot;
using Xunit;

namespace SqlSource.Tests.Generation.Emitting;

public sealed class MethodWriterTests
{
    [Fact]
    public void Append_SeveralTokensWithOneRepeated_WritesTheDocumentationAndTheMethod()
    {
        var builder = new StringBuilder("before\n");

        MethodWriter.Append(
            builder,
            "    ",
            "Lists <c>rows</c>.",
            "ListFrom",
            TestSidecars.Of(
                TestModels.Literal("SELECT id FROM "),
                Token("table"),
                TestModels.Literal(" WHERE "),
                Token("filter"),
                TestModels.Literal(" ORDER BY "),
                Token("table"),
                TestModels.Literal(".id;")
            ),
            validate: true,
            accessibility: Visibility.Public
        );

        builder
            .ToString()
            .ShouldBe(
                """
                before
                    /// <summary>
                    /// Lists <c>rows</c>.
                    /// </summary>
                    /// <remarks>
                    /// <code>
                    /// SELECT id FROM {{table}} WHERE {{filter}} ORDER BY {{table}}.id;
                    /// </code>
                    /// </remarks>
                    /// <param name="table">The text that replaces <c>{{table}}</c>.</param>
                    /// <param name="filter">The text that replaces <c>{{filter}}</c>.</param>
                    /// <returns>The SQL with each token replaced by its argument.</returns>
                    public static string ListFrom(string table, string filter)
                    {
                        global::System.ArgumentException.ThrowIfNullOrWhiteSpace(table);
                        global::System.ArgumentException.ThrowIfNullOrWhiteSpace(filter);
                        return string.Create(
                            checked(36 + table.Length * 2 + filter.Length),
                            (table, filter),
                            static (span, state) =>
                            {
                                "SELECT id FROM ".CopyTo(span);
                                span = span.Slice(15);
                                state.Item1.CopyTo(span);
                                span = span.Slice(state.Item1.Length);
                                " WHERE ".CopyTo(span);
                                span = span.Slice(7);
                                state.Item2.CopyTo(span);
                                span = span.Slice(state.Item2.Length);
                                " ORDER BY ".CopyTo(span);
                                span = span.Slice(10);
                                state.Item1.CopyTo(span);
                                span = span.Slice(state.Item1.Length);
                                ".id;".CopyTo(span);
                            }
                        );
                    }

                """
            );
    }

    [Fact]
    public void Append_ValidationOff_WritesNoCheckAndTheSameMethodOtherwise()
    {
        SqlSegment[] segments =
        [
            TestModels.Literal("SELECT * FROM "),
            Token("table"),
            TestModels.Literal(" WHERE "),
            Token("filter"),
        ];

        var validated = Write(validate: true, segments);
        var unvalidated = Write(validate: false, segments);

        unvalidated.ShouldNotContain("Throw");
        validated.ShouldBe(
            unvalidated.Replace(
                "{\n    return",
                "{\n    global::System.ArgumentException.ThrowIfNullOrWhiteSpace(table);\n"
                    + "    global::System.ArgumentException.ThrowIfNullOrWhiteSpace(filter);\n    return",
                StringComparison.Ordinal
            )
        );
    }

    [Fact]
    public void Append_OneToken_PassesTheParameterItselfAsTheState() =>
        Body(TestModels.Literal("SELECT * FROM "), Token("table"), TestModels.Literal(";"))
            .ShouldBe(
                """
                public static string Q(string table)
                {
                    return string.Create(
                        checked(15 + table.Length),
                        table,
                        static (span, state) =>
                        {
                            "SELECT * FROM ".CopyTo(span);
                            span = span.Slice(14);
                            state.CopyTo(span);
                            span = span.Slice(state.Length);
                            ";".CopyTo(span);
                        }
                    );
                }

                """
            );

    [Fact]
    public void Append_TokenAlone_HasNoLiteralLengthAndNoSlice() =>
        Body(Token("sql"))
            .ShouldBe(
                """
                public static string Q(string sql)
                {
                    return string.Create(
                        sql.Length,
                        sql,
                        static (span, state) =>
                        {
                            state.CopyTo(span);
                        }
                    );
                }

                """
            );

    [Fact]
    public void Append_TokensFirstLastAndAdjacent_CopiesEachSegmentInOrder() =>
        Body(Token("a"), Token("b"), TestModels.Literal(" x "), Token("a"), Token("a"))
            .ShouldBe(
                """
                public static string Q(string a, string b)
                {
                    return string.Create(
                        checked(3 + a.Length * 3 + b.Length),
                        (a, b),
                        static (span, state) =>
                        {
                            state.Item1.CopyTo(span);
                            span = span.Slice(state.Item1.Length);
                            state.Item2.CopyTo(span);
                            span = span.Slice(state.Item2.Length);
                            " x ".CopyTo(span);
                            span = span.Slice(3);
                            state.Item1.CopyTo(span);
                            span = span.Slice(state.Item1.Length);
                            state.Item1.CopyTo(span);
                        }
                    );
                }

                """
            );

    // A sum or a product is checked, so that a result too long for a string is an OverflowException and never a
    // shorter string.  One length by itself cannot overflow.
    [Fact]
    public void Append_OneTokenUsedTwice_ChecksTheProduct() =>
        Body(Token("a"), Token("a")).ShouldContain("        checked(a.Length * 2),\n");

    [Fact]
    public void Append_OnlyTokens_SumsTheirLengthsWithoutALeadingNumber() =>
        Body(Token("a"), Token("b")).ShouldContain("        checked(a.Length + b.Length),\n");

    [Fact]
    public void Append_EightTokens_ReadsTheEighthByPosition()
    {
        string[] names = ["a", "b", "c", "d", "e", "f", "g", "h"];

        var body = Body([.. names.Select(Token)]);

        body.ShouldStartWith(
            "public static string Q(string a, string b, string c, string d, string e, string f, string g, string h)\n"
        );
        body.ShouldContain("        (a, b, c, d, e, f, g, h),\n");
        body.ShouldContain(
            "            state.Item7.CopyTo(span);\n            span = span.Slice(state.Item7.Length);\n"
        );
        body.ShouldContain("            state.Item8.CopyTo(span);\n        }\n");
    }

    [Fact]
    public void Append_TokensNamedLikeTheLambdaParameters_GivesTheLambdaParametersOtherNames() =>
        Body(Token("span"), Token("state"), Token("span1"))
            .ShouldBe(
                """
                public static string Q(string span, string state, string span1)
                {
                    return string.Create(
                        checked(span.Length + state.Length + span1.Length),
                        (span, state, span1),
                        static (span2, state1) =>
                        {
                            state1.Item1.CopyTo(span2);
                            span2 = span2.Slice(state1.Item1.Length);
                            state1.Item2.CopyTo(span2);
                            span2 = span2.Slice(state1.Item2.Length);
                            state1.Item3.CopyTo(span2);
                        }
                    );
                }

                """
            );

    // The token method is not asynchronous, so await is an identifier there as it is written.
    [Fact]
    public void Append_TokenNamedAwait_WritesItAsItIs() =>
        Body(Token("await"), TestModels.Literal(";"))
            .ShouldStartWith(
                "public static string Q(string await)\n{\n    return string.Create(\n"
                    + "        checked(1 + await.Length),\n        await,\n"
            );

    [Fact]
    public void Append_OneTokenNamedState_ReadsTheStateByItsOtherName()
    {
        var body = Body(Token("state"), TestModels.Literal(";"));

        body.ShouldContain("        state,\n        static (span, state1) =>\n");
        body.ShouldContain("            state1.CopyTo(span);\n            span = span.Slice(state1.Length);\n");
    }

    [Fact]
    public void Append_TokenNamedLikeATupleElement_IsStillReadByItsOwnPosition()
    {
        // "Item2" is the name of the second element of every tuple, so it cannot name the first.
        var body = Body(Token("Item2"), Token("Rest"));

        body.ShouldContain("        (Item2, Rest),\n");
        body.ShouldContain(
            "            state.Item1.CopyTo(span);\n            span = span.Slice(state.Item1.Length);\n"
        );
        body.ShouldContain("            state.Item2.CopyTo(span);\n        }\n");
    }

    [Fact]
    public void Append_LiteralThatNeedsEscaping_EscapesItAndCountsItsCharacters()
    {
        // 23 characters: the line feed, the tab, the backslash and each quote are one character each.
        var body = Body(TestModels.Literal("SELECT \"a\",\n'\t', '\\' < "), Token("max"));

        body.ShouldContain("        checked(23 + max.Length),\n");
        body.ShouldContain("            \"SELECT \\\"a\\\",\\n'\\t', '\\\\' < \".CopyTo(span);\n");
        body.ShouldContain("            span = span.Slice(23);\n");
    }

    [Fact]
    public void Append_SqlOverSeveralLinesWithCharactersXmlReserves_DocumentsItLineByLineAndEscaped()
    {
        var text = Write(
            validate: false,
            TestModels.Literal("SELECT id\nFROM "),
            Token("table"),
            TestModels.Literal("\nWHERE id < @max;")
        );

        text.ShouldContain(
            "/// <code>\n/// SELECT id\n/// FROM {{table}}\n/// WHERE id &lt; @max;\n/// </code>\n/// </remarks>\n"
                + "/// <param name=\"table\">The text that replaces <c>{{table}}</c>.</param>\n"
                + "/// <returns>The SQL with each token replaced by its argument.</returns>\n"
                + "public static string Q(string table)\n"
        );
    }

    // The names of Run_TokenWithAnAwkwardName_Compiles of GeneratedSourceMethodTests, and extension, at the newest C#.
    // This is not in Generator/: that folder also compiles on Roslyn 4.14.0 and hands the compiler C# 12 at most, and
    // a consumer on .NET 10 compiles the generated code as C# 14, where field and extension are contextual keywords.
    // The original theory stays there as the Roslyn floor's check.
    [Theory]
    [InlineData("span")]
    [InlineData("state")]
    [InlineData("span1")]
    [InlineData("Item1")]
    [InlineData("Item2")]
    [InlineData("Rest")]
    [InlineData("System")]
    [InlineData("String")]
    [InlineData("ArgumentException")]
    [InlineData("Sql")]
    [InlineData("Sample")]
    [InlineData("Probe")]
    [InlineData("T")]
    [InlineData("var")]
    [InlineData("dynamic")]
    [InlineData("await")]
    [InlineData("nameof")]
    [InlineData("global")]
    [InlineData("value")]
    [InlineData("scoped")]
    [InlineData("field")]
    [InlineData("_")]
    [InlineData("from")]
    [InlineData("extension")]
    [InlineData("sql")]
    [InlineData("command")]
    [InlineData("reader")]
    [InlineData("rows")]
    [InlineData("row")]
    [InlineData("wasClosed")]
    [InlineData("parameter")]
    [InlineData("App")]
    [InlineData("commandScope")]
    [InlineData("readerScope")]
    [InlineData("value0")]
    [InlineData("element")]
    [InlineData("item")]
    [InlineData("atRow")]
    [InlineData("exception")]
    [InlineData("raisedLater")]
    [InlineData("hasRow")]
    [InlineData("list0")]
    [InlineData("count0")]
    [InlineData("size0")]
    [InlineData("padded0")]
    [InlineData("total")]
    [InlineData("index")]
    [InlineData("end")]
    [InlineData("written")]
    [InlineData("CountOf")]
    [InlineData("PaddedSize")]
    [InlineData("DigitsUpTo")]
    [InlineData("TElement")]
    [InlineData("values")]
    [InlineData("collection")]
    [InlineData("array")]
    [InlineData("size")]
    [InlineData("digits")]
    [InlineData("power")]
    [InlineData("items")]
    [InlineData("itemIndex")]
    [InlineData("first")]
    [InlineData("more")]
    [InlineData("batch")]
    [InlineData("batchScope")]
    [InlineData("result")]
    [InlineData("affected")]
    [InlineData("ownsTransaction")]
    [InlineData("ownTransaction")]
    [InlineData("error")]
    [InlineData("failed")]
    [InlineData("isolationLevel")]
    [InlineData("isolationCommand")]
    [InlineData("isolationScope")]
    public void Run_TokenWithAnAwkwardName_CompilesOnTheNewestCSharp(string name)
    {
        var source = """
            using SqlSource;

            namespace App;

            [SqlSourceGenerate(Source = ".")]
            public partial class Sample<T>
            {
                public static string One() => Sql.Probe("a");

                public static string Two() => Sql.Pair("a", "b");
            }
            """;
        var run = GeneratorHarness.Run(
            OutputKind.Sql,
            [new SourceFile(GeneratorHarness.SourcePath, source)],
            [
                new SqlFile(
                    GeneratorHarness.UsersPath,
                    "-- name: Probe\nSELECT {{"
                        + name
                        + "}}, {{"
                        + name
                        + "}};\n"
                        + "-- name: Pair\nSELECT {{"
                        + name
                        + "}} FROM {{second}};\n"
                ),
            ],
            languageVersion: LanguageVersion.Latest,
            settings: GeneratorHarness.InNestedClass
        );

        run.ShouldBeClean();
    }

    // The names of the token of a query's method under Methods that
    // Run_TokenWithAnAwkwardNameInAQueryMethod_Compiles of GeneratedSourceMethodTests runs at C# 12, and extension, at
    // the newest C#, under method-type=async and sync.
    [Theory]
    [InlineData("span")]
    [InlineData("state")]
    [InlineData("span1")]
    [InlineData("Item1")]
    [InlineData("Item2")]
    [InlineData("Rest")]
    [InlineData("System")]
    [InlineData("String")]
    [InlineData("ArgumentException")]
    [InlineData("Sql")]
    [InlineData("Sample")]
    [InlineData("Probe")]
    [InlineData("T")]
    [InlineData("var")]
    [InlineData("dynamic")]
    [InlineData("await")]
    [InlineData("nameof")]
    [InlineData("global")]
    [InlineData("value")]
    [InlineData("scoped")]
    [InlineData("field")]
    [InlineData("_")]
    [InlineData("from")]
    [InlineData("extension")]
    [InlineData("sql")]
    [InlineData("command")]
    [InlineData("reader")]
    [InlineData("rows")]
    [InlineData("row")]
    [InlineData("wasClosed")]
    [InlineData("parameter")]
    [InlineData("App")]
    [InlineData("commandScope")]
    [InlineData("readerScope")]
    [InlineData("value0")]
    [InlineData("element")]
    [InlineData("item")]
    [InlineData("ReadRows")]
    [InlineData("yield")]
    [InlineData("atRow")]
    [InlineData("exception")]
    [InlineData("raisedLater")]
    [InlineData("hasRow")]
    [InlineData("list0")]
    [InlineData("count0")]
    [InlineData("size0")]
    [InlineData("padded0")]
    [InlineData("total")]
    [InlineData("index")]
    [InlineData("end")]
    [InlineData("written")]
    [InlineData("CountOf")]
    [InlineData("PaddedSize")]
    [InlineData("DigitsUpTo")]
    [InlineData("TElement")]
    [InlineData("values")]
    [InlineData("collection")]
    [InlineData("array")]
    [InlineData("size")]
    [InlineData("digits")]
    [InlineData("power")]
    [InlineData("items")]
    [InlineData("itemIndex")]
    [InlineData("first")]
    [InlineData("more")]
    [InlineData("batch")]
    [InlineData("batchScope")]
    [InlineData("result")]
    [InlineData("affected")]
    [InlineData("ownsTransaction")]
    [InlineData("ownTransaction")]
    [InlineData("error")]
    [InlineData("failed")]
    [InlineData("isolationLevel")]
    [InlineData("isolationCommand")]
    [InlineData("isolationScope")]
    public void Run_TokenWithAnAwkwardNameInAQueryMethod_CompilesOnTheNewestCSharp(string name)
    {
        ShouldCompileWithTokenNamed(name, "async");
        ShouldCompileWithTokenNamed(name, "sync");
    }

    // The runs of RunTokenNamed and RunSqlServerTokenNamed under the method-type, with the names the token leaves the
    // locals.
    private static void ShouldCompileWithTokenNamed(string name, string methodType)
    {
        var run = MethodRuns.RunTokenNamed(name, LanguageVersion.Latest, methodType);

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(" ProbeOne(\n");
        methods.ShouldContain(" ProbeStream(\n");
        methods.ShouldContain("yield return ");
        // The iterator takes the name ReadRows unless a token has it, and then ReadRows1.
        methods.ShouldContain(name == "ReadRows" ? "return ReadRows1(" : "return ReadRows(");
        methods.ShouldContain(" ? global::App.UserId.ToDatabase(");
        methods.ShouldContain("global::App.UserId.FromDatabase(");
        methods.ShouldContain("global::System.Array.ConvertAll<int?, global::App.UserId>(");
        methods.ShouldContain("global::System.Array.ConvertAll<global::App.UserId, int>(");
        // C# is case-sensitive, and a collection method's pattern variable is item1, which Item1 does not hide.
        methods.ShouldNotContain("static " + name + " =>", Case.Sensitive);
        methods.ShouldNotContain("is { } " + name + " ?", Case.Sensitive);
        // A list's local takes the name list0 unless a token has it, and then list01.
        methods.ShouldContain(name == "list0" ? "var list01 = parameters.Members;" : "var list0 = parameters.Members;");
        methods.ShouldContain(".ParameterName = \"members_\" + ");
        // Each query has its collection method, whose enumerator takes the name items unless a token has it, and then
        // items1.
        methods.ShouldContain(" ProbeCount(\n");
        methods.Split(".CreateBatch();\n").Length.ShouldBe(5);
        var items = name == "items" ? "items1" : "items";
        methods.ShouldContain("using var " + items + " = parameters.GetEnumerator();");

        var sqlServer = MethodRuns.RunSqlServerTokenNamed(name, LanguageVersion.Latest, methodType);

        sqlServer.ShouldBeClean();
        // The flag of a row being yielded takes the name atRow unless a token has it, and then atRow1.
        sqlServer
            .Sources[MethodRuns.MethodsFile]
            .ShouldContain(name == "atRow" ? "var atRow1 = false;" : "var atRow = false;");
        // The exception the check catches takes the name exception unless a token has it, and then exception1.
        sqlServer
            .Sources[MethodRuns.MethodsFile]
            .ShouldContain(
                name == "exception"
                    ? "catch (global::System.Exception exception1) when (transaction is not null && exception1 is not"
                    : "catch (global::System.Exception exception) when (transaction is not null && exception is not"
            );
        // The flag of a later error takes the name raisedLater unless a token has it, and then raisedLater1.
        sqlServer
            .Sources[MethodRuns.MethodsFile]
            .ShouldContain(name == "raisedLater" ? "var raisedLater1 = false;" : "var raisedLater = false;");
        // The local of a read takes the name hasRow unless a token has it, and then hasRow1.
        sqlServer.Sources[MethodRuns.MethodsFile].ShouldContain(name == "hasRow" ? "bool hasRow1;" : "bool hasRow;");
        // The collection method at a level keeps the session's level in isolationLevel, and reads and restores it by
        // isolationCommand in isolationScope, each unless a token has the name, and then with a 1.
        sqlServer
            .Sources[MethodRuns.MethodsFile]
            .ShouldContain(name == "isolationLevel" ? "var isolationLevel1 = 0;" : "var isolationLevel = 0;");
        sqlServer
            .Sources[MethodRuns.MethodsFile]
            .ShouldContain(
                name == "isolationCommand"
                    ? "var isolationCommand1 = connection.CreateCommand();"
                    : "var isolationCommand = connection.CreateCommand();"
            );
        sqlServer
            .Sources[MethodRuns.MethodsFile]
            .ShouldContain(name == "isolationScope" ? "using var isolationScope1 =" : "using var isolationScope =");
        // Under sync each query method but the stream is synchronous, and so is every collection method: the query
        // method and the collection method of ProbeCount and ProbeLevel, each.
        var synchronousCount = methodType == "sync" ? 2 : 0;
        methods.Split(" static int ProbeCount(\n").Length.ShouldBe(synchronousCount + 1);
        sqlServer
            .Sources[MethodRuns.MethodsFile]
            .Split(" static int ProbeLevel(\n")
            .Length.ShouldBe(synchronousCount + 1);
    }

    private static SqlSegment Token(string name) => new(SqlSegmentKind.Token, name);

    private static string Write(bool validate, params SqlSegment[] segments)
    {
        var builder = new StringBuilder();
        MethodWriter.Append(builder, string.Empty, "S", "Q", TestSidecars.Of(segments), validate, Visibility.Public);
        return builder.ToString();
    }

    // The method without its documentation comment, written with no validation.
    private static string Body(params SqlSegment[] segments)
    {
        var text = Write(validate: false, segments);
        return text[text.IndexOf("public static", StringComparison.Ordinal)..];
    }
}
