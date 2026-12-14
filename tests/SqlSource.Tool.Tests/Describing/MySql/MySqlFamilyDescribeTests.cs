using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Describing.MySql.Types;
using SqlSource.Tool.Testing;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The describe of a session over a capture the test writes: what it makes of the answer of "prepare", and each failure
// in the order the describe meets it.  The definitions are those measured on MySQL 8.4 and 9.7 and MariaDB 10.11 and
// 12.3.  The describe asks nothing of the engine, so an answer one engine gives is described alike on both.  No
// driver runs: the connection is a word that MySqlConnector could not open.
public sealed class MySqlFamilyDescribeTests
{
    private const string Query = "GetAccounts";

    private const string DeclareHelp = "declare the parameter's type with -- param:";

    private const string SelectListHelp =
        "a parameter in a select list gives its column a type that the value sent may not have; keep the parameter "
        + "out of the select list";

    // The parameter's definition MySQL gives a marker beside an INT: LONGLONG, binary.
    private static readonly MySqlFamilyColumnDefinition MySqlBesideInt = Parameter(63, 21, 8, 128, 0);

    // The one MySQL gives a marker beside a VARCHAR, or with no context: VAR_STRING of 65532 bytes.
    private static readonly MySqlFamilyColumnDefinition MySqlBesideVarchar = Parameter(255, 65532, 253, 0, 31);

    // The one MySQL gives a marker of LIMIT: LONGLONG, binary and unsigned.
    private static readonly MySqlFamilyColumnDefinition MySqlLimit = Parameter(63, 21, 8, 160, 0);

    // The one MySQL gives a marker beside a DECIMAL(10,2): NEWDECIMAL, binary, which the describer does not read.
    private static readonly MySqlFamilyColumnDefinition MySqlBesideDecimal = Parameter(63, 12, 246, 128, 2);

    // The one MariaDB gives every marker: NULL, binary.
    private static readonly MySqlFamilyColumnDefinition MariaDbAny = Parameter(63, 0, 6, 128, 0);

    private static readonly MySqlType Int = MySqlFamilyTypes.Of("int", false, null);
    private static readonly MySqlType BigInt = MySqlFamilyTypes.Of("bigint", false, null);

    // A parameter's definition: every name empty but Name, which is "?".
    private static MySqlFamilyColumnDefinition Parameter(
        int characterSet,
        long length,
        int type,
        int flags,
        int decimals
    ) => new("", "", "", "?", "", characterSet, length, type, flags, decimals);

    // A column of a table of the database app.
    private static MySqlFamilyColumnDefinition Column(
        string table,
        string name,
        int characterSet,
        long length,
        int type,
        int flags
    ) => new("app", table, table, name, name, characterSet, length, type, flags, 0);

    // A column computed from an expression, which names no table.
    private static MySqlFamilyColumnDefinition Computed(string name, long length, int type, int flags, int decimals) =>
        new("", "", "", name, "", 63, length, type, flags, decimals);

    // The character set of utf8mb4 that each engine's default answers with.
    private static int Utf8(MySqlFlavour flavour) => flavour == MySqlFlavour.MySql ? 255 : 224;

    // The parameter each engine gives a marker beside an INT.
    private static MySqlFamilyColumnDefinition BesideInt(MySqlFlavour flavour) =>
        flavour == MySqlFlavour.MySql ? MySqlBesideInt : MariaDbAny;

    // The column of SELECT id * @factor AS scaled FROM integer_values: LONGLONG(31) on MySQL, DOUBLE(17) on MariaDB.
    private static MySqlFamilyColumnDefinition Scaled(MySqlFlavour flavour, string name) =>
        flavour == MySqlFlavour.MySql ? Computed(name, 31, 8, 128, 0) : Computed(name, 17, 5, 128, 0);

    private static SqlQueryParameter Undeclared(string name) => new(name, null, null, false);

    private static SqlQueryParameter Declared(string name, string type) => new(name, type, null, true);

    private static DescribeRequest Request(MySqlFlavour flavour, string sql, params SqlQueryParameter[] parameters) =>
        new(Query, sql, new EquatableArray<SqlQueryParameter>([.. parameters]), flavour.Dialect);

    private static MySqlFamilyPrepareAnswer Answer(
        MySqlFamilyColumnDefinition[] columns,
        params MySqlFamilyColumnDefinition[] parameters
    ) => new(1, columns, parameters, null);

    // The describe of the request over "open" and, when it is given, a "prepare" of the request's text and the names of
    // its parameters, answered so; every call of the capture is asked.
    private static async Task<Outcome<QueryDescription, DescribeFailure>> DescribeAsync(
        MySqlFlavour flavour,
        DescribeRequest request,
        MySqlFamilyPrepareAnswer? answer
    )
    {
        var prepared = new MySqlFamilyPrepareRequest(request.Sql, [.. request.Parameters.Select(p => p.Name)]);
        var exchange = answer is null
            ? MySqlFamilyScript.Answering(MySqlFamilyScript.Opened(flavour))
            : MySqlFamilyScript.Answering(
                MySqlFamilyScript.Opened(flavour),
                MySqlFamilyScript.Prepared(prepared, answer)
            );
        var opened = await new MySqlFamilyDescriber(flavour.Dialect).OpenAsync(
            MySqlFamilyScript.Database,
            FixtureReplay.Connection,
            exchange
        );
        await using var session = opened.Value.ShouldNotBeNull();

        var described = await session.DescribeAsync(request, TestContext.Current.CancellationToken);

        exchange.Unused.ShouldBeEmpty();
        return described;
    }

    private static QueryDescription Rows(
        EquatableArray<DescribedParameter> parameters,
        params SidecarColumn[] columns
    ) =>
        new(
            SidecarResultKind.Rows,
            parameters,
            new EquatableArray<SidecarColumn>([.. columns]),
            null,
            SidecarValues.Plan.Skipped,
            SidecarValues.TableMatch.NoOrigin
        );

    private static QueryDescription NoRows(params DescribedParameter[] parameters) =>
        new(SidecarResultKind.None, new EquatableArray<DescribedParameter>([.. parameters]), null, null, null, null);

    private static SidecarColumn ServerColumn(int ordinal, string name, MySqlType type, bool nullable) =>
        new(ordinal, name, type, nullable, SidecarValues.NullableSource.Server, null, null, null);

    private static EquatableArray<DescribedParameter> Parameters(params DescribedParameter[] parameters) =>
        new([.. parameters]);

    private static DescribedParameter Inferred(string name, MySqlType type) =>
        new(name, type, SidecarValues.TypeSource.Inferred);

    private static DescribedParameter DeclaredAs(string name, MySqlType type) =>
        new(name, type, SidecarValues.TypeSource.Declared);

    private static void ShouldBeFailure(
        Outcome<QueryDescription, DescribeFailure> described,
        string id,
        string[] arguments,
        DescribeStep step,
        string[] serverLines,
        string? help
    )
    {
        described.Value.ShouldBeNull();
        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe(id);
        failure.Arguments.ShouldBe(arguments);
        failure.Step.ShouldBe(step);
        failure.ServerLines.ShouldBe(serverLines);
        failure.Help.ShouldBe(help);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ColumnsOfAccounts_AreRowsOfEachTypeAndTheServersNullability(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);
        var utf8 = Utf8(flavour);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id, name, nickname, country, notes FROM accounts"),
            Answer([
                Column("accounts", "id", 63, 11, 3, 16899),
                Column("accounts", "name", utf8, 400, 253, 4097),
                Column("accounts", "nickname", utf8, 200, 253, 0),
                Column("accounts", "country", utf8, 8, 254, 4097),
                Column("accounts", "notes", utf8, 262140, 252, 16),
            ])
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(
            Rows(
                Parameters(),
                ServerColumn(0, "id", Int, false),
                ServerColumn(1, "name", MySqlFamilyTypes.Of("varchar", false, 100), false),
                ServerColumn(2, "nickname", MySqlFamilyTypes.Of("varchar", false, 50), true),
                ServerColumn(3, "country", MySqlFamilyTypes.Of("char", false, 2), false),
                ServerColumn(4, "notes", MySqlFamilyTypes.Of("text", false, null), true)
            )
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ColumnsOfIntegerValues_AreEachIntegerTypeSignedAndUnsigned(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(
                flavour,
                "SELECT id, tinyint_value, tinyint_unsigned, smallint_value, smallint_unsigned, mediumint_value, "
                    + "mediumint_unsigned, int_value, int_unsigned, bigint_value, bigint_unsigned FROM integer_values"
            ),
            Answer([
                Column("integer_values", "id", 63, 11, 3, 20483),
                Column("integer_values", "tinyint_value", 63, 4, 1, 0),
                Column("integer_values", "tinyint_unsigned", 63, 3, 1, 32),
                Column("integer_values", "smallint_value", 63, 6, 2, 0),
                Column("integer_values", "smallint_unsigned", 63, 5, 2, 32),
                Column("integer_values", "mediumint_value", 63, 9, 9, 0),
                Column("integer_values", "mediumint_unsigned", 63, 8, 9, 32),
                Column("integer_values", "int_value", 63, 11, 3, 0),
                Column("integer_values", "int_unsigned", 63, 10, 3, 32),
                Column("integer_values", "bigint_value", 63, 20, 8, 0),
                Column("integer_values", "bigint_unsigned", 63, 20, 8, 32),
            ])
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(
            Rows(
                Parameters(),
                ServerColumn(0, "id", Int, false),
                ServerColumn(1, "tinyint_value", MySqlFamilyTypes.Of("tinyint", false, null), true),
                ServerColumn(2, "tinyint_unsigned", MySqlFamilyTypes.Of("tinyint", true, null), true),
                ServerColumn(3, "smallint_value", MySqlFamilyTypes.Of("smallint", false, null), true),
                ServerColumn(4, "smallint_unsigned", MySqlFamilyTypes.Of("smallint", true, null), true),
                ServerColumn(5, "mediumint_value", MySqlFamilyTypes.Of("mediumint", false, null), true),
                ServerColumn(6, "mediumint_unsigned", MySqlFamilyTypes.Of("mediumint", true, null), true),
                ServerColumn(7, "int_value", Int, true),
                ServerColumn(8, "int_unsigned", MySqlFamilyTypes.Of("int", true, null), true),
                ServerColumn(9, "bigint_value", BigInt, true),
                ServerColumn(10, "bigint_unsigned", MySqlFamilyTypes.Of("bigint", true, null), true)
            )
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_InsertOfDeclaredParameters_IsNoneWithTheDeclaredTypes(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);
        var parameter = flavour == MySqlFlavour.MySql ? MySqlBesideVarchar : MariaDbAny;

        var described = await DescribeAsync(
            flavour,
            Request(
                flavour,
                "INSERT INTO accounts (name, country) VALUES (@n, @c)",
                Declared("n", "varchar(100)"),
                Declared("c", "CHAR(2)")
            ),
            Answer([], parameter, parameter)
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(
            NoRows(
                DeclaredAs("n", MySqlFamilyTypes.Of("varchar", false, 100)),
                DeclaredAs("c", MySqlFamilyTypes.Of("char", false, 2))
            )
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_DeclaredType_WinsOverTheServersDefinition(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM accounts WHERE id = @id", Declared("id", "int unsigned")),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], MySqlBesideInt)
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(
            Rows(
                Parameters(DeclaredAs("id", MySqlFamilyTypes.Of("int", true, null))),
                ServerColumn(0, "id", Int, false)
            )
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_UndeclaredParametersOfMySqlsDefinitions_AreInferred(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(
                flavour,
                "SELECT id FROM accounts WHERE id = @id AND name = @name",
                Undeclared("id"),
                Undeclared("name")
            ),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], MySqlBesideInt, MySqlBesideVarchar)
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(
            Rows(
                Parameters(Inferred("id", BigInt), Inferred("name", MySqlFamilyTypes.Of("varchar", false, 16383))),
                ServerColumn(0, "id", Int, false)
            )
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_OptionalFilter_IsTypedByTheUseThatHasAContext(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM accounts WHERE (@id IS NULL OR id = @id)", Undeclared("id")),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], MySqlBesideVarchar, MySqlBesideInt)
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(Rows(Parameters(Inferred("id", BigInt)), ServerColumn(0, "id", Int, false)));
    }

    // The uses spell the parameter in two cases, and each is the parameter's: the one with a context votes.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_OptionalFilterSpelledInTwoCases_IsTypedByTheUseThatHasAContext(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM accounts WHERE (@Id IS NULL OR id = @id)", Undeclared("Id")),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], MySqlBesideVarchar, MySqlBesideInt)
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(Rows(Parameters(Inferred("Id", BigInt)), ServerColumn(0, "id", Int, false)));
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_OptionalFilterOfAnIsNullCall_IsTypedByTheUseThatHasAContext(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM accounts WHERE (ISNULL(@id) OR id = @id)", Undeclared("id")),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], MySqlBesideVarchar, MySqlBesideInt)
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(Rows(Parameters(Inferred("id", BigInt)), ServerColumn(0, "id", Int, false)));
    }

    // The item of the derived table has no context, whether its alias is written with AS or without, so the filler
    // it is typed with does not vote for the parameter.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ItemOfADerivedTableAliasedWithoutAs_IsSqlsrc226(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "INSERT INTO integer_values (int_value) SELECT v FROM (SELECT @v v) d", Undeclared("v")),
            Answer([], MySqlBesideVarchar)
        );

        ShouldBeFailure(described, "SQLSRC226", ["@v", Query], DescribeStep.DescribeParameters, [], DeclareHelp);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_LimitOfMySqlsDefinition_IsBigintUnsigned(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM accounts LIMIT @n", Undeclared("n")),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], MySqlLimit)
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(
            Rows(
                Parameters(Inferred("n", MySqlFamilyTypes.Of("bigint", true, null))),
                ServerColumn(0, "id", Int, false)
            )
        );
    }

    // LIMIT ends the select list of a select with no FROM, so the marker after it is typed from its context and
    // votes; the column of the literal is LONGLONG(2), not null.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_LimitOfASelectWithoutFrom_IsBigintUnsigned(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT 1 LIMIT @n", Undeclared("n")),
            Answer([Computed("1", 2, 8, 129, 0)], MySqlLimit)
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(
            Rows(
                Parameters(Inferred("n", MySqlFamilyTypes.Of("bigint", true, null))),
                ServerColumn(0, "1", BigInt, false)
            )
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ReusedParameterOfTwoTypes_IsSqlsrc262(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM accounts WHERE id = @p OR name = @p", Undeclared("p")),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], MySqlBesideInt, MySqlBesideVarchar)
        );

        ShouldBeFailure(
            described,
            "SQLSRC262",
            ["@p", Query, "bigint", "varchar(16383)"],
            DescribeStep.DescribeParameters,
            [],
            DeclareHelp
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_VotesThatDifferInTheirSignAlone_AreSqlsrc262(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        // Both votes are a bigint: the whole records are compared, not their data types.
        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM integer_values WHERE id = @p OR bigint_unsigned = @p", Undeclared("p")),
            Answer([Column("integer_values", "id", 63, 11, 3, 20483)], MySqlBesideInt, MySqlLimit)
        );

        ShouldBeFailure(
            described,
            "SQLSRC262",
            ["@p", Query, "bigint", "bigint unsigned"],
            DescribeStep.DescribeParameters,
            [],
            DeclareHelp
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_VoteOfATypeNotRead_IsSqlsrc226BesideAVoteThatIsRead(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM products WHERE id = @p OR price = @p", Undeclared("p")),
            Answer([Column("products", "id", 63, 11, 3, 16899)], MySqlBesideInt, MySqlBesideDecimal)
        );

        ShouldBeFailure(described, "SQLSRC226", ["@p", Query], DescribeStep.DescribeParameters, [], DeclareHelp);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_UndeclaredParameterOfMariaDbsNullDefinition_IsSqlsrc226(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM accounts WHERE id = @id", Undeclared("id")),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], MariaDbAny)
        );

        ShouldBeFailure(described, "SQLSRC226", ["@id", Query], DescribeStep.DescribeParameters, [], DeclareHelp);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_UndeclaredListWithItsNullTestOfANullDefinition_IsSqlsrc226(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(
                flavour,
                "SELECT id FROM accounts WHERE (NULL IS NULL OR id IN (@ids))",
                new SqlQueryParameter("ids", null, null, false, IsList: true, HasNullTest: true)
            ),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], MariaDbAny)
        );

        ShouldBeFailure(described, "SQLSRC226", ["@ids", Query], DescribeStep.DescribeParameters, [], DeclareHelp);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ParameterUsedOnlyInANullTest_IsSqlsrc226(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);
        var filler = flavour == MySqlFlavour.MySql ? MySqlBesideVarchar : MariaDbAny;

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM accounts WHERE @p IS NULL", Undeclared("p")),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], filler)
        );

        ShouldBeFailure(described, "SQLSRC226", ["@p", Query], DescribeStep.DescribeParameters, [], DeclareHelp);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ColumnComputedFromAParameter_IsSqlsrc226AtDescribeColumns(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id * @factor AS scaled FROM integer_values", Undeclared("factor")),
            Answer([Scaled(flavour, "scaled")], BesideInt(flavour))
        );

        ShouldBeFailure(described, "SQLSRC226", ["@factor", Query], DescribeStep.DescribeColumns, [], SelectListHelp);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ColumnComputedFromADeclaredParameter_IsSqlsrc226AtDescribeColumns(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id * @factor AS scaled FROM integer_values", Declared("factor", "int")),
            Answer([Scaled(flavour, "scaled")], BesideInt(flavour))
        );

        ShouldBeFailure(described, "SQLSRC226", ["@factor", Query], DescribeStep.DescribeColumns, [], SelectListHelp);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ParameterInACallOfTheSelectList_IsSqlsrc226AtDescribeColumns(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        // The column's type does not matter: the refusal comes before the columns are read.
        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT COALESCE(@p, id) AS v FROM accounts", Undeclared("p")),
            Answer([Scaled(flavour, "v")], BesideInt(flavour))
        );

        ShouldBeFailure(described, "SQLSRC226", ["@p", Query], DescribeStep.DescribeColumns, [], SelectListHelp);
    }

    // MySQL types the column of a table value constructor from the marker, VAR_STRING of 65532 bytes, while the value
    // sent gives a BIGINT, so a parameter in its row is refused as in a select list, the declaration notwithstanding.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ParameterInARowOfAConstructor_IsSqlsrc226AtDescribeColumns(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "VALUES ROW(@p)", Declared("p", "int")),
            Answer([new("", "", "", "column_0", "", 255, 65532, 253, 0, 31)], MySqlBesideVarchar)
        );

        ShouldBeFailure(described, "SQLSRC226", ["@p", Query], DescribeStep.DescribeColumns, [], SelectListHelp);
    }

    // MySQL types a whole item of a constructor's row with the filler, even where an INSERT's column takes it, so the
    // item has no context and does not vote: a parameter with no other use must be declared.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_UndeclaredItemOfARowOfAConstructor_IsSqlsrc226(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(
                flavour,
                "INSERT INTO integer_values (int_value, bigint_value) SELECT * FROM (VALUES ROW(@p, 1)) AS d",
                Undeclared("p")
            ),
            Answer([], MySqlBesideVarchar)
        );

        ShouldBeFailure(described, "SQLSRC226", ["@p", Query], DescribeStep.DescribeParameters, [], DeclareHelp);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_TheSameParameterInAWhere_IsDescribed(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM integer_values WHERE id = @factor", Declared("factor", "int")),
            Answer([Column("integer_values", "id", 63, 11, 3, 20483)], BesideInt(flavour))
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(Rows(Parameters(DeclaredAs("factor", Int)), ServerColumn(0, "id", Int, false)));
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ParameterInTheSelectListOfAStatementWithoutRows_IsNotRefused(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "INSERT INTO victim (id) SELECT @p FROM dual", Declared("p", "int")),
            Answer([], BesideInt(flavour))
        );

        described.Failure.ShouldBeNull();
        described.Value.ShouldBe(NoRows(DeclaredAs("p", Int)));
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_UnreadDeclaration_IsSqlsrc228BeforeAnythingIsSent(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        // No "prepare" in the capture: asking one would throw a CaptureMissException.
        var described = await DescribeAsync(
            flavour,
            Request(
                flavour,
                "SELECT id FROM accounts WHERE id = @id AND name = @price AND country = @c",
                Declared("id", "int"),
                Declared("price", "decimal(10,2)"),
                Declared("c", "money")
            ),
            null
        );

        ShouldBeFailure(
            described,
            "SQLSRC228",
            ["decimal(10,2)", "@price", Query, "it is not a type the describer reads"],
            DescribeStep.ResolveType,
            [],
            "declare tinyint, smallint, mediumint, int or bigint, each with unsigned or not, "
                + "char(n), varchar(n) or text"
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_PrepareRefused_IsSqlsrc225WithTheServersLine(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM accounts"),
            new MySqlFamilyPrepareAnswer(
                null,
                null,
                null,
                new MySqlFamilyServerError(1146, "42S02", "Table 'app.accounts' doesn't exist")
            )
        );

        ShouldBeFailure(
            described,
            "SQLSRC225",
            [Query, "Table 'app.accounts' doesn't exist"],
            DescribeStep.DescribeColumns,
            ["Error 1146 (42S02): Table 'app.accounts' doesn't exist"],
            "a table is looked up in the connection's database: name a table of another database with its database, "
                + "db.table"
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_TwoStatements_IsSqlsrc230(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id FROM accounts; DELETE FROM victim"),
            new MySqlFamilyPrepareAnswer(2, [], [], null)
        );

        ShouldBeFailure(
            described,
            "SQLSRC230",
            [Query],
            DescribeStep.DescribeColumns,
            [],
            "make the query one statement"
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_UsesAndDefinitionsOfAnotherCount_IsSqlsrc231(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(
                flavour,
                "SELECT id FROM accounts WHERE id = @a OR id = @b OR id = @a",
                Declared("a", "int"),
                Declared("b", "int")
            ),
            Answer([Column("accounts", "id", 63, 11, 3, 16899)], BesideInt(flavour), BesideInt(flavour))
        );

        ShouldBeFailure(
            described,
            "SQLSRC231",
            ["MySqlConnector", Query, "SqlSource reads 3 uses of parameters and MySqlConnector 2"],
            DescribeStep.CheckParameters,
            [],
            "a -- variable: marker or a versioned comment can make the two read the text differently: write the "
                + "text so that both read the same parameters"
        );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_ColumnOfATypeNotRead_IsSqlsrc229WithTheWireType(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var described = await DescribeAsync(
            flavour,
            Request(flavour, "SELECT id, CAST(id AS DOUBLE) AS ratio FROM integer_values"),
            Answer([Column("integer_values", "id", 63, 11, 3, 20483), Computed("ratio", 22, 5, 128, 31)])
        );

        ShouldBeFailure(
            described,
            "SQLSRC229",
            ["ratio", Query, "DOUBLE"],
            DescribeStep.DescribeColumns,
            [],
            "cast the column to a type the describer reads"
        );
    }
}
