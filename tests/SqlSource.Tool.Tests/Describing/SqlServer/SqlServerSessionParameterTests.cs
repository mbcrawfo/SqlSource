using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.SqlServer;
using Xunit;
using static SqlSource.Tool.Testing.DescribeRequests;
using static SqlSource.Tool.Tests.SqlServerScript;
using static SqlSource.Tool.Tests.SqlServerSessionCases;
using Calls = SqlSource.Tool.Describing.SqlServer.SqlServerCallNames;

namespace SqlSource.Tool.Tests.Describing.SqlServer;

// The session over a capture the test writes: the calls a describe asks for its parameters, "parameters", the probe of
// each copy and "declared", in order, and what it makes of their answers.  No driver runs: the connection is a word
// that SqlClient could not open.
public sealed class SqlServerSessionParameterTests
{
    [Fact]
    public async Task DescribeAsync_TwoInferredParameters_AsksParametersOnceWithNoDeclarations()
    {
        const string Sql = "SELECT id FROM dbo.users WHERE id = @id AND name = @name";
        var parameters = new SqlServerParametersRequest(Sql, null, null);
        var columns = new SqlServerColumnsRequest(Sql, "@id int, @name nvarchar(100)");
        var script = new SqlServerScript()
            .Parameters(
                parameters,
                new SqlServerParametersAnswer([IntRow with { Name = "@id" }, Name100Row with { Name = "@name" }], null)
            )
            .Columns(columns, NoRows);

        var (described, asked) = await script.DescribeAsync(Of(SqlDialectRules.SqlServer, Sql));

        asked.ShouldBe([Call(Calls.Parameters, parameters), Call(Calls.Columns, columns)]);
        var description = described.Value.ShouldNotBeNull();
        description.ResultKind.ShouldBe(SidecarResultKind.None);
        description.Columns.ShouldBeNull();
        description.Parameters.ShouldBe([
            new DescribedParameter("id", Int, SidecarValues.TypeSource.Inferred),
            new DescribedParameter("name", Name100, SidecarValues.TypeSource.Inferred),
        ]);
    }

    // The optional filter: the copy in "IS NULL" binds as xml and as int, so it types nothing and is ignored; the copy
    // compared with the column fails as xml, and is not probed as int.
    [Fact]
    public async Task DescribeAsync_OptionalFilter_ProbesEachCopyAndTakesTheTypeOfTheOneThatConstrains()
    {
        const string Sql = "SELECT id FROM dbo.users WHERE (@name IS NULL OR name = @name)";
        const string Renamed = "SELECT id FROM dbo.users WHERE (@name_1 IS NULL OR name = @name_2)";
        var parameters = new SqlServerParametersRequest(
            Renamed,
            null,
            [new SqlServerReusedParameter("name", ["name_1", "name_2"])]
        );
        var xmlFirst = new SqlServerProbeRequest(Renamed, "@name_1 xml, @name_2 nvarchar(100)");
        var intFirst = new SqlServerProbeRequest(Renamed, "@name_1 int, @name_2 nvarchar(100)");
        var xmlSecond = new SqlServerProbeRequest(Renamed, "@name_1 int, @name_2 xml");
        var columns = new SqlServerColumnsRequest(Sql, "@name nvarchar(100)");
        var script = new SqlServerScript()
            .Parameters(
                parameters,
                new SqlServerParametersAnswer(
                    [IntRow with { Name = "@name_1" }, Name100Row with { Name = "@name_2" }],
                    null
                )
            )
            .Probe(xmlFirst, new SqlServerProbeAnswer(true, null))
            .Probe(intFirst, new SqlServerProbeAnswer(true, null))
            .Probe(xmlSecond, new SqlServerProbeAnswer(false, null))
            .Columns(columns, NoRows);

        var (described, asked) = await script.DescribeAsync(Of(SqlDialectRules.SqlServer, Sql));

        asked.ShouldBe([
            Call(Calls.Parameters, parameters),
            Call(Calls.Probe, xmlFirst),
            Call(Calls.Probe, intFirst),
            Call(Calls.Probe, xmlSecond),
            Call(Calls.Columns, columns),
        ]);
        described
            .Value.ShouldNotBeNull()
            .Parameters.ShouldBe([
                new DescribedParameter("name", Name100, SidecarValues.TypeSource.InferredFromCopies),
            ]);
    }

    [Fact]
    public async Task DescribeAsync_CopiesAgree_AsksNoProbe()
    {
        const string Sql = "SELECT id FROM dbo.orders WHERE id = @p OR user_id = @p";
        const string Renamed = "SELECT id FROM dbo.orders WHERE id = @p_1 OR user_id = @p_2";
        var parameters = new SqlServerParametersRequest(
            Renamed,
            null,
            [new SqlServerReusedParameter("p", ["p_1", "p_2"])]
        );
        var columns = new SqlServerColumnsRequest(Sql, "@p int");
        var script = new SqlServerScript()
            .Parameters(
                parameters,
                new SqlServerParametersAnswer([IntRow with { Name = "@p_1" }, IntRow with { Name = "@p_2" }], null)
            )
            .Columns(columns, NoRows);

        var (described, asked) = await script.DescribeAsync(Of(SqlDialectRules.SqlServer, Sql));

        asked.ShouldBe([Call(Calls.Parameters, parameters), Call(Calls.Columns, columns)]);
        described
            .Value.ShouldNotBeNull()
            .Parameters.ShouldBe([new DescribedParameter("p", Int, SidecarValues.TypeSource.InferredFromCopies)]);
    }

    // The declared type is the server's reading of the declaration, asked before "parameters", which then leaves the
    // declared parameter out of its answer.
    [Fact]
    public async Task DescribeAsync_DeclaredParameter_AsksDeclaredFirstThenParametersUnderItsDeclaration()
    {
        const string Sql = "SELECT id FROM dbo.orders WHERE user_id = @tenant AND id = @id";
        var declared = new SqlServerDeclaredRequest("SELECT @tenant AS [1]", "@tenant int");
        var parameters = new SqlServerParametersRequest(Sql, "@tenant int", null);
        var columns = new SqlServerColumnsRequest(Sql, "@tenant int, @id int");
        var script = new SqlServerScript()
            .Declared(
                declared,
                new SqlServerDeclaredAnswer(
                    [new SqlServerDeclaredRow(1, "int", 4, 10, 0, null, null, null)],
                    null,
                    null
                )
            )
            .Parameters(parameters, new SqlServerParametersAnswer([IntRow with { Name = "@id" }], null))
            .Columns(columns, NoRows);

        var (described, asked) = await script.DescribeAsync(Of(SqlDialectRules.SqlServer, Sql, ("tenant", " int ")));

        asked.ShouldBe([
            Call(Calls.Declared, declared),
            Call(Calls.Parameters, parameters),
            Call(Calls.Columns, columns),
        ]);
        described
            .Value.ShouldNotBeNull()
            .Parameters.ShouldBe([
                new DescribedParameter("tenant", Int, SidecarValues.TypeSource.Declared),
                new DescribedParameter("id", Int, SidecarValues.TypeSource.Inferred),
            ]);
    }

    // A typed xml is sent as the xml its method sends: "declared" alone is asked with the declaration as written, so
    // that a collection the database lacks fails there, and "parameters" and "columns" with xml.  "(max)" is a
    // collection's name when the server reads the type as xml.
    [Theory]
    [InlineData("xml(dbo.S)")]
    [InlineData("xml(CONTENT dbo.S)")]
    [InlineData("xml(DOCUMENT dbo.S)")]
    [InlineData("xml(document dbo.S)")]
    [InlineData("xml([dbo].[S])")]
    [InlineData("xml(\"dbo\".\"S\")")]
    [InlineData("xml(dbo . S)")]
    [InlineData("xml( CONTENT [dbo] . [S] )")]
    [InlineData("XML(S)")]
    [InlineData("sys.xml(dbo.S)")]
    [InlineData("[xml](dbo.S)")]
    [InlineData("xml(max)")]
    public async Task DescribeAsync_XmlOfACollection_AsksDeclaredWithItAndTheOtherCallsWithXml(string type)
    {
        const string Sql = "SELECT @doc AS v WHERE @id = 1";
        var declared = new SqlServerDeclaredRequest("SELECT @doc AS [1]", "@doc " + type);
        var parameters = new SqlServerParametersRequest(Sql, "@doc xml", null);
        var columns = new SqlServerColumnsRequest(Sql, "@doc xml, @id int");
        var script = new SqlServerScript()
            .Declared(declared, DeclaredAs("xml", -1))
            .Parameters(parameters, new SqlServerParametersAnswer([IntRow with { Name = "@id" }], null))
            .Columns(columns, NoRows);

        var (described, asked) = await script.DescribeAsync(Of(SqlDialectRules.SqlServer, Sql, ("doc", type)));

        asked.ShouldBe([
            Call(Calls.Declared, declared),
            Call(Calls.Parameters, parameters),
            Call(Calls.Columns, columns),
        ]);
        described
            .Value.ShouldNotBeNull()
            .Parameters[0]
            .ShouldBe(
                new DescribedParameter(
                    "doc",
                    new SqlServerType("xml", -1, 0, 0, null),
                    SidecarValues.TypeSource.Declared
                )
            );
    }

    // A declaration with no collection is sent to every call as written: plain xml in any case, a "(max)" of a type
    // the server does not read as xml, and an alias type.
    [Theory]
    [InlineData("xml", "xml", -1, null)]
    [InlineData("XML", "xml", -1, null)]
    [InlineData("nvarchar(max)", "nvarchar(max)", -1, null)]
    [InlineData("NVARCHAR( MAX )", "nvarchar(max)", -1, null)]
    [InlineData("dbo.Email", "nvarchar(320)", 640, "Email")]
    public async Task DescribeAsync_DeclarationOfNoCollection_AsksEveryCallWithItAsWritten(
        string type,
        string systemType,
        int maxLength,
        string? userType
    )
    {
        const string Sql = "SELECT @doc AS v WHERE @id = 1";
        var declared = new SqlServerDeclaredRequest("SELECT @doc AS [1]", "@doc " + type);
        var parameters = new SqlServerParametersRequest(Sql, "@doc " + type, null);
        var columns = new SqlServerColumnsRequest(Sql, "@doc " + type + ", @id int");
        var script = new SqlServerScript()
            .Declared(
                declared,
                new SqlServerDeclaredAnswer(
                    [
                        new SqlServerDeclaredRow(
                            1,
                            systemType,
                            maxLength,
                            0,
                            0,
                            userType is null ? null : "dbo",
                            userType,
                            null
                        ),
                    ],
                    null,
                    null
                )
            )
            .Parameters(parameters, new SqlServerParametersAnswer([IntRow with { Name = "@id" }], null))
            .Columns(columns, NoRows);

        var (described, asked) = await script.DescribeAsync(Of(SqlDialectRules.SqlServer, Sql, ("doc", type)));

        asked.ShouldBe([
            Call(Calls.Declared, declared),
            Call(Calls.Parameters, parameters),
            Call(Calls.Columns, columns),
        ]);
        described.Failure.ShouldBeNull();
    }

    // A probe declares a typed xml as xml too.
    [Fact]
    public async Task DescribeAsync_XmlOfACollectionBesideCopiesThatDisagree_ProbesWithXml()
    {
        const string Sql = "SELECT @doc AS v WHERE (@name IS NULL OR name = @name)";
        const string Renamed = "SELECT @doc AS v WHERE (@name_1 IS NULL OR name = @name_2)";
        var declared = new SqlServerDeclaredRequest("SELECT @doc AS [1]", "@doc xml(DOCUMENT dbo.S)");
        var parameters = new SqlServerParametersRequest(
            Renamed,
            "@doc xml",
            [new SqlServerReusedParameter("name", ["name_1", "name_2"])]
        );
        var xmlFirst = new SqlServerProbeRequest(Renamed, "@doc xml, @name_1 xml, @name_2 nvarchar(100)");
        var intFirst = new SqlServerProbeRequest(Renamed, "@doc xml, @name_1 int, @name_2 nvarchar(100)");
        var xmlSecond = new SqlServerProbeRequest(Renamed, "@doc xml, @name_1 int, @name_2 xml");
        var columns = new SqlServerColumnsRequest(Sql, "@doc xml, @name nvarchar(100)");
        var script = new SqlServerScript()
            .Declared(declared, DeclaredAs("xml", -1))
            .Parameters(
                parameters,
                new SqlServerParametersAnswer(
                    [IntRow with { Name = "@name_1" }, Name100Row with { Name = "@name_2" }],
                    null
                )
            )
            .Probe(xmlFirst, new SqlServerProbeAnswer(true, null))
            .Probe(intFirst, new SqlServerProbeAnswer(true, null))
            .Probe(xmlSecond, new SqlServerProbeAnswer(false, null))
            .Columns(columns, NoRows);

        var (described, asked) = await script.DescribeAsync(
            Of(SqlDialectRules.SqlServer, Sql, ("doc", "xml(DOCUMENT dbo.S)"))
        );

        asked.ShouldBe([
            Call(Calls.Declared, declared),
            Call(Calls.Parameters, parameters),
            Call(Calls.Probe, xmlFirst),
            Call(Calls.Probe, intFirst),
            Call(Calls.Probe, xmlSecond),
            Call(Calls.Columns, columns),
        ]);
        described.Failure.ShouldBeNull();
    }

    // A batch that did not compile asks "columns" for its cause with the declarations "parameters" was asked with.
    [Fact]
    public async Task DescribeAsync_XmlOfACollectionInABatchThatDidNotCompile_AsksColumnsWithXml()
    {
        const string Sql = "SELECT @doc.value('/a', 'nvarchar(10)') AS v";
        var declared = new SqlServerDeclaredRequest("SELECT @doc AS [1]", "@doc xml(dbo.S)");
        var parameters = new SqlServerParametersRequest(Sql, "@doc xml", null);
        var columns = new SqlServerColumnsRequest(Sql, "@doc xml");
        var script = new SqlServerScript()
            .Declared(declared, DeclaredAs("xml", -1))
            .Parameters(
                parameters,
                new SqlServerParametersAnswer(
                    null,
                    new SqlServerServerError([
                        new SqlServerErrorRow(102, 15, 1, "Incorrect syntax."),
                        new SqlServerErrorRow(
                            11501,
                            16,
                            1,
                            "The batch could not be analyzed because of compile errors."
                        ),
                    ])
                )
            )
            .Columns(columns, NoRows);

        var (described, asked) = await script.DescribeAsync(Of(SqlDialectRules.SqlServer, Sql, ("doc", "xml(dbo.S)")));

        asked.ShouldBe([
            Call(Calls.Declared, declared),
            Call(Calls.Parameters, parameters),
            Call(Calls.Columns, columns),
        ]);
        described.Failure.ShouldNotBeNull().Descriptor.Id.ShouldBe("SQLSRC225");
    }

    [Fact]
    public async Task DescribeAsync_DeclaredTypeTheGrammarRefuses_IsSqlsrc228AndAsksNothing()
    {
        var (described, asked) = await new SqlServerScript().DescribeAsync(
            Of(SqlDialectRules.SqlServer, "SELECT id FROM dbo.users WHERE id = @p", ("p", "int; DROP TABLE dbo.victim"))
        );

        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC228");
        failure.Arguments[0].ShouldBe("int; DROP TABLE dbo.victim");
        failure.Arguments[3].ShouldBe(DescribeFailures.NotATypeName + ": " + DescribeFailures.TypeNameFound.Semicolon);
        asked.ShouldBeEmpty();
    }

    // A list that lacks a parameter the server reports, as SqlSource's reading of a DECLARE can make one: the list is
    // the test's.
    [Fact]
    public async Task DescribeAsync_ServerReportsAParameterTheListLacks_IsSqlsrc231()
    {
        const string Sql = "SELECT TOP (@n) id, @p + 1 AS q FROM dbo.users";
        var parameters = new SqlServerParametersRequest(Sql, null, null);
        var script = new SqlServerScript().Parameters(
            parameters,
            new SqlServerParametersAnswer(
                [new SqlServerParameterRow("@n", "bigint", 8, 19, 0, null, null, null), IntRow with { Name = "@p" }],
                null
            )
        );

        var (described, asked) = await script.DescribeAsync(Listed(SqlDialect.SqlServer, Sql, Inferred("n")));

        asked.ShouldBe([Call(Calls.Parameters, parameters)]);
        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC231");
        failure.Arguments.ShouldBe([
            "SQL Server",
            Query,
            "SQL Server reads '@p' as a parameter and SqlSource does not",
        ]);
    }

    // The lists are compared before any probe: a text the two read differently is not probed.
    [Fact]
    public async Task DescribeAsync_ListsDifferAndCopiesDisagree_IsSqlsrc231AndAsksNoProbe()
    {
        const string Renamed = "SELECT id FROM dbo.users WHERE id = @p_1 AND name = @p_2 AND id = @q";
        var parameters = new SqlServerParametersRequest(
            Renamed,
            null,
            [new SqlServerReusedParameter("p", ["p_1", "p_2"])]
        );
        var script = new SqlServerScript().Parameters(
            parameters,
            new SqlServerParametersAnswer(
                [IntRow with { Name = "@p_1" }, Name100Row with { Name = "@p_2" }, IntRow with { Name = "@q" }],
                null
            )
        );

        var (described, asked) = await script.DescribeAsync(
            Listed(
                SqlDialect.SqlServer,
                "SELECT id FROM dbo.users WHERE id = @p AND name = @p AND id = @q",
                Inferred("p")
            )
        );

        asked.ShouldBe([Call(Calls.Parameters, parameters)]);
        described.Failure.ShouldNotBeNull().Descriptor.Id.ShouldBe("SQLSRC231");
    }

    [Fact]
    public async Task DescribeAsync_CopiesThatConstrainDisagree_IsSqlsrc262()
    {
        const string Renamed = "SELECT id FROM dbo.users WHERE id = @p_1 AND name = @p_2";
        var parameters = new SqlServerParametersRequest(
            Renamed,
            null,
            [new SqlServerReusedParameter("p", ["p_1", "p_2"])]
        );
        var script = new SqlServerScript()
            .Parameters(
                parameters,
                new SqlServerParametersAnswer([IntRow with { Name = "@p_1" }, Name100Row with { Name = "@p_2" }], null)
            )
            .Probe(
                new SqlServerProbeRequest(Renamed, "@p_1 xml, @p_2 nvarchar(100)"),
                new SqlServerProbeAnswer(false, null)
            )
            .Probe(new SqlServerProbeRequest(Renamed, "@p_1 int, @p_2 xml"), new SqlServerProbeAnswer(false, null));

        var (described, _) = await script.DescribeAsync(
            Of(SqlDialectRules.SqlServer, "SELECT id FROM dbo.users WHERE id = @p AND name = @p")
        );

        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC262");
        failure.Arguments.ShouldBe(["@p", Query, "int", "nvarchar(100)"]);
    }

    // A probe whose connection was lost says nothing of the copy: the describe ends with the error.
    [Fact]
    public async Task DescribeAsync_ProbeAnswersAnError_IsSqlsrc225AtDescribeParameters()
    {
        const string Renamed = "SELECT id FROM dbo.users WHERE id = @p_1 AND name = @p_2";
        var script = new SqlServerScript()
            .Parameters(
                new SqlServerParametersRequest(Renamed, null, [new SqlServerReusedParameter("p", ["p_1", "p_2"])]),
                new SqlServerParametersAnswer([IntRow with { Name = "@p_1" }, Name100Row with { Name = "@p_2" }], null)
            )
            .Probe(
                new SqlServerProbeRequest(Renamed, "@p_1 xml, @p_2 nvarchar(100)"),
                new SqlServerProbeAnswer(null, Lost)
            );

        var (described, _) = await script.DescribeAsync(
            Of(SqlDialectRules.SqlServer, "SELECT id FROM dbo.users WHERE id = @p AND name = @p")
        );

        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC225");
        failure.Step.ShouldBe(DescribeStep.DescribeParameters);
        failure.ServerLines.ShouldBe(["the connection to the server was lost"]);
    }

    // A "declared" whose connection was lost reads no type: the describe ends with the error at resolving the type.
    [Fact]
    public async Task DescribeAsync_DeclaredAnswersAnError_IsSqlsrc225AtResolveType()
    {
        var declared = new SqlServerDeclaredRequest("SELECT @p AS [1]", "@p int");
        var script = new SqlServerScript().Declared(declared, new SqlServerDeclaredAnswer(null, null, Lost));

        var (described, asked) = await script.DescribeAsync(
            Of(SqlDialectRules.SqlServer, "SELECT id FROM dbo.users WHERE id = @p", ("p", "int"))
        );

        asked.ShouldBe([Call(Calls.Declared, declared)]);
        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC225");
        failure.Step.ShouldBe(DescribeStep.ResolveType);
        failure.ServerLines.ShouldBe(["the connection to the server was lost"]);
    }

    [Fact]
    public async Task DescribeAsync_DeclaredAnswersErrorRows_IsSqlsrc228AndAsksNoParameters()
    {
        var declared = new SqlServerDeclaredRequest("SELECT @p AS [1]", "@p dbo.Nope");
        var script = new SqlServerScript().Declared(
            declared,
            new SqlServerDeclaredAnswer(
                null,
                [
                    new SqlServerDescribeError(
                        2715,
                        1,
                        "Column, parameter, or variable #1: Cannot find data type dbo.Nope."
                    ),
                ],
                null
            )
        );

        var (described, asked) = await script.DescribeAsync(
            Of(SqlDialectRules.SqlServer, "SELECT id FROM dbo.users WHERE email = @p", ("p", "dbo.Nope"))
        );

        asked.ShouldBe([Call(Calls.Declared, declared)]);
        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC228");
        failure.Arguments[3].ShouldBe(DescribeFailures.NoSuchType);
    }

    // The answer of "declared" for a system type with no precision or scale.
    private static SqlServerDeclaredAnswer DeclaredAs(string systemType, int maxLength) =>
        new([new SqlServerDeclaredRow(1, systemType, maxLength, 0, 0, null, null, null)], null, null);
}
