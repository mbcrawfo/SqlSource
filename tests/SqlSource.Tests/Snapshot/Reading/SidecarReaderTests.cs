using System;
using System.Linq;
using Microsoft.CodeAnalysis.Text;
using Shouldly;
using SqlSource.Snapshot;
using SqlSource.Snapshot.Reading;
using Xunit;
using static SqlSource.Testing.Snapshot.TestSidecars;

namespace SqlSource.Tests.Snapshot.Reading;

public sealed class SidecarReaderTests
{
    private const string IntType = /*lang=json*/
        "{'name': 'integer', 'kind': 'base', 'schema': 'pg_catalog', 'internalName': 'int4'}";

    private const string TextType = /*lang=json*/
        "{'name': 'text', 'kind': 'base', 'schema': 'pg_catalog', 'internalName': 'text'}";

    private const string ArrayType =
        "{'name': 'text[]', 'kind': 'array', 'schema': 'pg_catalog', 'internalName': '_text', 'element': "
        + TextType
        + "}";

    private const string ParametersJson =
        "[{'name': 'id', 'ordinal': 0, 'type': " + IntType + ", 'nullable': null, 'typeSource': 'inferred'}]";

    private const string OriginJson = /*lang=json*/
        "{'schema': 'public', 'table': 'users', 'column': 'tags'}";

    private const string ColumnsJson =
        "[{'ordinal': 0, 'name': 'tags', 'type': "
        + ArrayType
        + ", 'nullable': true, 'nullableSource': 'catalog', 'origin': "
        + OriginJson
        + ", 'identity': false, 'computed': false}]";

    private const string EntryJson =
        "{'hash': 'h', 'toolVersion': '1.2.0', 'engine': 'postgres', 'database': 'app', "
        + "'serverVersion': '16.4', 'resultKind': 'rows'"
        + ", 'matchesTable': {'schema': 'public', 'table': 'users'}, 'plan': 'walked', 'tableMatch': 'matched'"
        + ", 'parameters': "
        + ParametersJson
        + ", 'columns': "
        + ColumnsJson
        + "}";

    // One entry, on one line, with every key the reader reads: of the file, of an entry, of a parameter, of a column
    // and of an origin, but an entry's describerRevision, which the reader takes from its toolVersion when absent.
    // _WARNING and $schema, which it ignores, are left out.
    // Its types are a base and an array, with no bindName, length, precision or scale, and no key of another kind.
    // Each test changes one thing in it.
    private const string Valid = "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {'Q': " + EntryJson + "}}";

    private const string SqlServerType = /*lang=json*/
        "{'name': 'int', 'maxLength': 4, 'precision': 10, 'scale': 0}";

    private const string OtherType = /*lang=json*/
        "{'name': 'INTEGER'}";

    // The members of a type of the family that leaves no key out.
    private static readonly string[] MySqlMembers = ["'name': 'int'", "'dataType': 'int'", "'unsigned': false"];

    // Valid with every object's keys in the opposite order: the version comes last, and each entry's engine and hash
    // after its arrays.
    // SidecarReaderRobustnessTests damages it too.
    internal static readonly string Reordered = CreateReordered();

    [Fact]
    public void Read_EveryKeyOfTheFormat_ReadsEachIntoTheModel()
    {
        var text = Q(Valid);

        var sidecar = ShouldBeRead(text);

        sidecar.ShouldBe(
            new Sidecar(
                1,
                "1.2.3",
                Of(
                    new SidecarEntry(
                        "Q",
                        new TextSpan(text.IndexOf("\"Q\"", StringComparison.Ordinal), 3),
                        "h",
                        1,
                        "1.2.0",
                        "postgres",
                        "app",
                        "16.4",
                        SidecarResultKind.Rows,
                        new SidecarTable("public", "users"),
                        "walked",
                        "matched",
                        Of(Parameter(0, "id", Postgres())),
                        Of(
                            Column(
                                0,
                                "tags",
                                Postgres(
                                    "text[]",
                                    "array",
                                    internalName: "_text",
                                    element: Postgres("text", internalName: "text")
                                ),
                                nullable: true,
                                origin: new SidecarOrigin("public", "users", "tags"),
                                identity: false,
                                computed: false
                            )
                        )
                    )
                )
            )
        );
    }

    [Fact]
    public void Read_UsersExample_ReadsItsQueriesInTheFilesOrder()
    {
        var sidecar = ShouldBeRead(SidecarExamples.Read(SidecarExamples.Users));

        sidecar.FormatVersion.ShouldBe(1);
        sidecar.ToolVersion.ShouldBe("0.4.0");
        sidecar.Queries.Select(entry => entry.Name).ShouldBe(["GetUser", "CreateUser", "DeleteUser", "ListUsers"]);
    }

    [Fact]
    public void Read_UsersExample_ReadsAnEntryWithoutRows()
    {
        var text = SidecarExamples.Read(SidecarExamples.Users);

        var entry = ShouldBeRead(text).Find("DeleteUser");

        entry.ShouldBe(
            new SidecarEntry(
                "DeleteUser",
                new TextSpan(text.IndexOf("\"DeleteUser\"", StringComparison.Ordinal), 12),
                "1e2d3c4b5a6f7e8d9c0b1a2f3e4d5c6b7a8f9e0d1c2b3a4f5e6d7c8b9a0f1e2d",
                1,
                "0.4.0",
                "postgres",
                "app",
                "16.4",
                SidecarResultKind.None,
                null,
                null,
                null,
                Of(Parameter(0, "id", Postgres(bindName: "integer"))),
                null
            )
        );
    }

    [Fact]
    public void Read_UsersExample_ReadsTheShapesOfPostgresTypes()
    {
        var sidecar = ShouldBeRead(SidecarExamples.Read(SidecarExamples.Users));
        var status = Postgres(
            "public.user_status",
            "enum",
            "public",
            "user_status",
            labels: ["active", "suspended", "deleted"]
        );

        var getUser = sidecar.Find("GetUser").ShouldNotBeNull();
        getUser.Plan.ShouldBe(SidecarValues.Plan.NotNeeded);
        getUser.TableMatch.ShouldBe(SidecarValues.TableMatch.ColumnsDiffer);
        getUser.MatchesTable.ShouldBeNull();
        var columns = getUser.Columns.ShouldNotBeNull();
        columns.Count.ShouldBe(5);
        columns[0]
            .ShouldBe(
                Column(
                    0,
                    "id",
                    Postgres(),
                    origin: new SidecarOrigin("public", "users", "id"),
                    identity: true,
                    computed: false
                )
            );
        columns[1].Type.ShouldBe(Postgres("character varying(100)", internalName: "varchar", length: 100));
        columns[2]
            .Type.ShouldBe(
                Postgres(
                    "public.email",
                    "domain",
                    "public",
                    "email",
                    baseType: Postgres("character varying(254)", internalName: "varchar", length: 254)
                )
            );
        columns[4].Nullable.ShouldBe(true);

        var listUsers = sidecar.Find("ListUsers").ShouldNotBeNull();
        listUsers
            .Parameters[0]
            .ShouldBe(
                Parameter(
                    0,
                    "statuses",
                    Postgres(
                        "public.user_status[]",
                        "array",
                        "public",
                        "_user_status",
                        element: status,
                        bindName: "public.user_status[]"
                    )
                )
            );
        listUsers.Parameters[1].TypeSource.ShouldBe(SidecarValues.TypeSource.Declared);
        listUsers
            .Columns.ShouldNotBeNull()[5]
            .ShouldBe(
                Column(
                    5,
                    "email_lower!",
                    Postgres("text", internalName: "text"),
                    nullable: null,
                    nullableSource: SidecarValues.NullableSource.NoOrigin
                )
            );
    }

    [Fact]
    public void Read_OrdersExample_ReadsTheShapeOfSqlServerTypes()
    {
        var sidecar = ShouldBeRead(SidecarExamples.Read(SidecarExamples.Orders));
        var customerId = SqlServer(userType: new SqlServerUserType("dbo", "CustomerId", null));

        sidecar
            .Queries.Select(entry => entry.Name)
            .ShouldBe(["GetOrder", "CreateOrder", "ArchiveOrder", "SearchOrders"]);
        var createOrder = sidecar.Find("CreateOrder").ShouldNotBeNull();
        createOrder.Engine.ShouldBe(SidecarValues.Engine.SqlServer);
        createOrder.Database.ShouldBe("sales");
        createOrder.ServerVersion.ShouldBe("16.0.4135.4");
        createOrder.Plan.ShouldBe(SidecarValues.Plan.Skipped);
        createOrder.Parameters[0].ShouldBe(Parameter(0, "customerId", customerId));
        createOrder.Parameters[2].Type.ShouldBe(SqlServer("nvarchar(max)", -1, 0, 0));
        sidecar.Find("ArchiveOrder").ShouldNotBeNull().Columns.ShouldBeNull();
        var searchOrders = sidecar.Find("SearchOrders").ShouldNotBeNull().Columns.ShouldNotBeNull();
        searchOrders[2].Computed.ShouldBe(true);
        searchOrders[2].Type.ShouldBe(SqlServer("decimal(19,4)", 9, 19, 4));
        searchOrders[3]
            .ShouldBe(
                Column(
                    3,
                    "NotesOrEmpty",
                    SqlServer("nvarchar(max)", -1, 0, 0),
                    nullableSource: SidecarValues.NullableSource.Server
                )
            );
    }

    // What the reader cannot do without, removed.  The span is the opening brace of the object that lacks it.
    [Theory]
    [InlineData("'toolVersion': '1.2.3', ", "", "{'formatVersion'", "toolVersion")]
    [InlineData("'hash': 'h', ", "", "{'toolVersion'", "hash")]
    [InlineData("'engine': 'postgres', ", "", "{'hash'", "engine")]
    [InlineData(", 'resultKind': 'rows'", "", "{'hash'", "resultKind")]
    [InlineData(", 'parameters': " + ParametersJson, "", "{'hash'", "parameters")]
    [InlineData(", 'columns': " + ColumnsJson, "", "{'hash'", "columns")]
    [InlineData("'name': 'id', ", "", "{'ordinal': 0, 'type'", "name")]
    [InlineData("'ordinal': 0, 'type'", "'type'", "{'name': 'id'", "ordinal")]
    [InlineData(", 'nullable': null", "", "{'name': 'id'", "nullable")]
    [InlineData("'ordinal': 0, 'name'", "'name'", "{'name': 'tags'", "ordinal")]
    [InlineData("'name': 'tags', ", "", "{'ordinal': 0, 'type': {'name': 'text[]'", "name")]
    [InlineData(", 'type': " + ArrayType, "", "{'ordinal': 0, 'name': 'tags'", "type")]
    [InlineData(", 'nullable': true", "", "{'ordinal': 0, 'name': 'tags'", "nullable")]
    [InlineData("'name': 'integer', ", "", "{'kind': 'base', 'schema': 'pg_catalog', 'internalName': 'int4'", "name")]
    [InlineData(
        "'kind': 'base', 'schema': 'pg_catalog', 'internalName': 'int4'",
        "'schema': 's', 'internalName': 'i'",
        "{'name': 'integer'",
        "kind"
    )]
    [InlineData(
        "'schema': 'pg_catalog', 'internalName': 'int4'",
        "'internalName': 'int4'",
        "{'name': 'integer'",
        "schema"
    )]
    [InlineData(", 'internalName': 'int4'", "", "{'name': 'integer'", "internalName")]
    // The nested type a kind names.  One given as null is missing.
    [InlineData(", 'element': " + TextType, "", "{'name': 'text[]'", "element")]
    [InlineData("'element': " + TextType, "'element': null", "{'name': 'text[]'", "element")]
    [InlineData("'kind': 'array'", "'kind': 'domain'", "{'name': 'text[]'", "base")]
    [InlineData("'kind': 'array'", "'kind': 'enum'", "{'name': 'text[]'", "labels")]
    [InlineData("'kind': 'array'", "'kind': 'range'", "{'name': 'text[]'", "subtype")]
    [InlineData("'kind': 'array'", "'kind': 'multirange'", "{'name': 'text[]'", "subtype")]
    public void Read_KeyAReaderCannotDoWithoutRemoved_IsMissingKeyAtTheObject(
        string old,
        string replacement,
        string at,
        string key
    ) => ShouldBeMalformed(Change(old, replacement), SidecarErrorKind.MissingKey, at, 1, key);

    [Theory]
    [InlineData( /*lang=json*/
        "{'toolVersion': '1.2.3', 'queries': {}}",
        "formatVersion"
    )]
    [InlineData( /*lang=json*/
        "{'formatVersion': 1, 'toolVersion': '1.2.3'}",
        "queries"
    )]
    [InlineData("{}", "formatVersion")]
    public void Read_TopLevelKeyRemoved_IsMissingKeyAtTheFirstBrace(string text, string key) =>
        ShouldBeMalformed(Q(text), SidecarErrorKind.MissingKey, "{", 1, key);

    // An entry's tool version gives its revision when it has no describerRevision, so a reader cannot do without it,
    // and a sidecar that an earlier build of the tool wrote has none, so is malformed.
    [Fact]
    public void Read_EntryWithoutToolVersion_IsMissingKey() =>
        ShouldBeMalformed(
            Change("'toolVersion': '1.2.0', ", ""),
            SidecarErrorKind.MissingKey,
            "{'hash'",
            1,
            "toolVersion"
        );

    [Fact]
    public void Read_EntryToolVersionNull_IsWrongType() =>
        ShouldBeMalformed(
            Change("'toolVersion': '1.2.0'", "'toolVersion': null"),
            SidecarErrorKind.WrongType,
            "null, 'engine'",
            4,
            "toolVersion"
        );

    // An entry without a revision is read as the describer of the tool that wrote it: 1 from 0.2.1 on, 0 before.
    [Theory]
    [InlineData("0.2.0", 0)]
    [InlineData("fixture", 0)]
    [InlineData("0.2.1", 1)]
    [InlineData("0.10.0", 1)]
    public void Read_EntryWithoutDescriberRevision_ReadsTheRevisionOfItsToolVersion(string toolVersion, int expected) =>
        ShouldBeRead(Change("'toolVersion': '1.2.0'", $"'toolVersion': '{toolVersion}'"))
            .Queries[0]
            .DescriberRevision.ShouldBe(expected);

    // The key as written wins, whatever tool wrote the entry.
    [Fact]
    public void Read_EntryWithDescriberRevisionOfAnOldTool_KeepsTheWrittenRevision() =>
        ShouldBeRead(
            Change("'hash': 'h', 'toolVersion': '1.2.0'", "'hash': 'h', 'describerRevision': 7, 'toolVersion': '0.1.0'")
        )
            .Queries[0]
            .DescriberRevision.ShouldBe(7);

    [Fact]
    public void Read_EntryWithDescriberRevision_ReadsItsValue() =>
        ShouldBeRead(Change("'hash': 'h', ", "'hash': 'h', 'describerRevision': 7, "))
            .Queries[0]
            .DescriberRevision.ShouldBe(7);

    // Below the schema's minimum, the reader keeps the value as written.
    [Fact]
    public void Read_NegativeDescriberRevision_ReadsItAsWritten() =>
        ShouldBeRead(Change("'hash': 'h', ", "'hash': 'h', 'describerRevision': -1, "))
            .Queries[0]
            .DescriberRevision.ShouldBe(-1);

    [Fact]
    public void Read_DescriberRevisionNull_IsWrongType() =>
        ShouldBeMalformed(
            Change("'hash': 'h', ", "'hash': 'h', 'describerRevision': null, "),
            SidecarErrorKind.WrongType,
            "null, 'toolVersion'",
            4,
            "describerRevision"
        );

    [Fact]
    public void Read_DescriberRevisionString_IsWrongType() =>
        ShouldBeMalformed(
            Change("'hash': 'h', ", "'hash': 'h', 'describerRevision': '1', "),
            SidecarErrorKind.WrongType,
            "'1', 'toolVersion'",
            3,
            "describerRevision"
        );

    // A merge can bring in an entry that another version of the tool wrote: its version is its own, not the file's.
    [Fact]
    public void Read_EntryToolVersion_IsKept()
    {
        var sidecar = ShouldBeRead(Change("'toolVersion': '1.2.0'", "'toolVersion': '0.9.7'"));

        sidecar.ToolVersion.ShouldBe("1.2.3");
        sidecar.Queries[0].ToolVersion.ShouldBe("0.9.7");
    }

    [Theory]
    [InlineData("'maxLength': 4, ", "maxLength")]
    [InlineData("'precision': 10, ", "precision")]
    [InlineData(", 'scale': 0", "scale")]
    [InlineData("'name': 'int', ", "name")]
    public void Read_SqlServerTypeWithoutAFacet_IsMissingKeyAtTheType(string old, string key)
    {
        var type = SqlServerType.Replace(old, string.Empty, StringComparison.Ordinal);

        ShouldBeMalformed(FileOf("mssql", type), SidecarErrorKind.MissingKey, type, 1, key);
    }

    // A parameter's own type is read by a list of keys with bindName in it, and is checked against that list, so a
    // key it cannot do without is missing there too, whether bindName is written before its other keys or after them.
    [Theory]
    [InlineData("postgres", IntType, "'name': 'integer', ", "name")]
    [InlineData("postgres", IntType, "'kind': 'base', ", "kind")]
    [InlineData("postgres", IntType, "'schema': 'pg_catalog', ", "schema")]
    [InlineData("postgres", IntType, ", 'internalName': 'int4'", "internalName")]
    [InlineData("mssql", SqlServerType, "'name': 'int', ", "name")]
    [InlineData("mssql", SqlServerType, "'maxLength': 4, ", "maxLength")]
    [InlineData("mssql", SqlServerType, "'precision': 10, ", "precision")]
    [InlineData("mssql", SqlServerType, ", 'scale': 0", "scale")]
    [InlineData("sqlite", OtherType, "'name': 'INTEGER'", "name")]
    public void Read_ParameterTypeWithABindNameAndAKeyRemoved_IsMissingKeyAtTheType(
        string engine,
        string type,
        string old,
        string key
    )
    {
        type.IndexOf(old, StringComparison.Ordinal).ShouldBeGreaterThanOrEqualTo(0, old);
        var members = type.Replace(old, string.Empty, StringComparison.Ordinal)[1..^1];
        const string BindName = "'bindName': 'b'";
        string[] types =
            members.Length == 0
                ? ["{" + BindName + "}"]
                : ["{" + BindName + ", " + members + "}", "{" + members + ", " + BindName + "}"];

        foreach (var withBindName in types)
        {
            ShouldBeMalformed(ParameterFileOf(engine, withBindName), SidecarErrorKind.MissingKey, withBindName, 1, key);
        }
    }

    [Fact]
    public void Read_EveryKeyAReaderCanDoWithoutRemoved_ReadsNull()
    {
        var text = Q(
            "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {'Q': {'hash': 'h', "
                + "'toolVersion': '1.2.0', 'engine': 'postgres'"
                + ", 'resultKind': 'rows', 'parameters': [{'name': 'id', 'ordinal': 0, 'nullable': null}]"
                + ", 'columns': [{'ordinal': 0, 'name': 'id', 'type': "
                + IntType
                + ", 'nullable': null}]}}}"
        );

        var entry = ShouldBeRead(text).Queries[0];

        entry.Database.ShouldBeNull();
        entry.ServerVersion.ShouldBeNull();
        entry.MatchesTable.ShouldBeNull();
        entry.Plan.ShouldBeNull();
        entry.TableMatch.ShouldBeNull();
        entry.Parameters[0].ShouldBe(new SidecarParameter("id", 0, null, null, null));
        entry
            .Columns.ShouldNotBeNull()[0]
            .ShouldBe(new SidecarColumn(0, "id", Postgres(), null, null, null, null, null));
    }

    [Fact]
    public void Read_NullUnderEveryKeyAReaderCanDoWithout_ReadsNull()
    {
        var type =
            "{'name': 'n', 'kind': 'base', 'schema': 's', 'internalName': 'i', 'length': null, 'precision': null"
            + ", 'scale': null, 'element': null, 'base': null, 'labels': null, 'subtype': null}";

        // The SQL Server entry R holds the keys only a SQL Server type has: its user type and that type's keys.
        var text = Q(
            "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {'Q': {'hash': 'h', "
                + "'toolVersion': '1.2.0', 'engine': 'postgres'"
                + ", 'database': null, 'serverVersion': null, 'resultKind': 'rows', 'matchesTable': null"
                + ", 'plan': null, 'tableMatch': null"
                + ", 'parameters': [{'name': 'id', 'ordinal': 0, 'type': null, 'nullable': null, 'typeSource': null}]"
                + ", 'columns': [{'ordinal': 0, 'name': 'id', 'type': "
                + type
                + ", 'nullable': null, 'nullableSource': null, 'origin': {'schema': null, 'table': null"
                + ", 'column': null}, 'identity': null, 'computed': null}]}"
                + ", 'R': {'hash': 'h', 'toolVersion': '1.2.0', 'engine': 'mssql', 'resultKind': 'rows'"
                + ", 'parameters': [], 'columns': [{'ordinal': 0, 'name': 'a', 'type': {'name': 'int'"
                + ", 'maxLength': 4, 'precision': 10, 'scale': 0, 'userType': null}, 'nullable': null}"
                + ", {'ordinal': 1, 'name': 'b', 'type': {'name': 'int', 'maxLength': 4, 'precision': 10, 'scale': 0"
                + ", 'userType': {'schema': null, 'name': null, 'assemblyQualifiedName': null}}, 'nullable': null}]}}}"
        );

        var read = ShouldBeRead(text);
        var entry = read.Queries[0];
        var sqlServerColumns = read.Queries[1].Columns.ShouldNotBeNull();

        sqlServerColumns[0].Type.ShouldBe(SqlServer());
        sqlServerColumns[1].Type.ShouldBe(SqlServer(userType: new SqlServerUserType(null, null, null)));

        entry.ShouldBe(
            Entry(
                toolVersion: "1.2.0",
                database: null,
                serverVersion: null,
                plan: null,
                tableMatch: null,
                parameters: [new SidecarParameter("id", 0, null, null, null)],
                columns:
                [
                    new SidecarColumn(
                        0,
                        "id",
                        Postgres("n", "base", "s", "i"),
                        null,
                        null,
                        new SidecarOrigin(null, null, null),
                        null,
                        null
                    ),
                ]
            ) with
            {
                NameSpan = entry.NameSpan,
            }
        );
    }

    // null under a key the reader cannot do without.  The span is the null.
    [Theory]
    [InlineData("'toolVersion': '1.2.3'", "'toolVersion': null", "null, 'queries'", "toolVersion")]
    [InlineData("'queries': {'Q': " + EntryJson + "}", "'queries': null", "null}", "queries")]
    [InlineData("'hash': 'h'", "'hash': null", "null, 'toolVersion'", "hash")]
    [InlineData("'engine': 'postgres'", "'engine': null", "null, 'database'", "engine")]
    [InlineData("'resultKind': 'rows'", "'resultKind': null", "null, 'matchesTable'", "resultKind")]
    [InlineData("'parameters': " + ParametersJson, "'parameters': null", "null, 'columns'", "parameters")]
    [InlineData("'columns': " + ColumnsJson, "'columns': null", "null}}}", "columns")]
    [InlineData("'name': 'id'", "'name': null", "null, 'ordinal'", "name")]
    [InlineData("'ordinal': 0, 'type'", "'ordinal': null, 'type'", "null, 'type'", "ordinal")]
    [InlineData("'name': 'tags'", "'name': null", "null, 'type': {'name': 'text[]'", "name")]
    [InlineData("'type': " + ArrayType, "'type': null", "null, 'nullable': true", "type")]
    [InlineData("'name': 'integer'", "'name': null", "null, 'kind'", "name")]
    [InlineData(
        "'kind': 'base', 'schema': 'pg_catalog', 'internalName': 'int4'",
        "'kind': null, 'schema': 's', 'internalName': 'i'",
        "null, 'schema': 's'",
        "kind"
    )]
    [InlineData("'internalName': 'int4'", "'internalName': null", "null}, 'nullable': null", "internalName")]
    public void Read_NullUnderAKeyAReaderCannotDoWithout_IsWrongTypeAtTheNull(
        string old,
        string replacement,
        string at,
        string key
    ) => ShouldBeMalformed(Change(old, replacement), SidecarErrorKind.WrongType, at, 4, key);

    [Theory]
    [InlineData("rows")]
    [InlineData("none")]
    public void Read_ColumnsAsNull_IsWrongTypeUnderEitherResultKind(string resultKind) =>
        ShouldBeMalformed(
            Q(
                "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {'Q': {'hash': 'h', "
                    + "'toolVersion': '1.2.0', 'engine': 'postgres'"
                    + ", 'resultKind': '"
                    + resultKind
                    + "', 'parameters': [], 'columns': null}}}"
            ),
            SidecarErrorKind.WrongType,
            "null}}}",
            4,
            "columns"
        );

    // A value of another JSON type.  The span is the whole value.
    [Theory]
    [InlineData("'formatVersion': 1", "'formatVersion': '1'", "'1'", 3, "formatVersion")]
    [InlineData("'formatVersion': 1", "'formatVersion': 1.0", "1.0", 3, "formatVersion")]
    [InlineData("'formatVersion': 1", "'formatVersion': 1e0", "1e0", 3, "formatVersion")]
    [InlineData("'formatVersion': 1", "'formatVersion': [1]", "[1]", 3, "formatVersion")]
    [InlineData("'formatVersion': 1", "'formatVersion': null", "null", 4, "formatVersion")]
    [InlineData("'formatVersion': 1", "'formatVersion': 2147483648", "2147483648", 10, "formatVersion")]
    [InlineData("'toolVersion': '1.2.3'", "'toolVersion': 123", "123", 3, "toolVersion")]
    [InlineData("'queries': {'Q': " + EntryJson + "}", "'queries': []", "[]", 2, "queries")]
    [InlineData("'Q': " + EntryJson, "'Q': 5", "5}}", 1, "Q")]
    [InlineData("'hash': 'h'", "'hash': 5", "5, 'toolVersion'", 1, "hash")]
    [InlineData("'toolVersion': '1.2.0'", "'toolVersion': 120", "120, 'engine'", 3, "toolVersion")]
    [InlineData("'hash': 'h'", "'hash': ['h', {}]", "['h', {}]", 9, "hash")]
    [InlineData("'database': 'app'", "'database': 5", "5, 'serverVersion'", 1, "database")]
    [InlineData("'serverVersion': '16.4'", "'serverVersion': 16.4", "16.4", 4, "serverVersion")]
    [InlineData("'resultKind': 'rows'", "'resultKind': 5", "5, 'matchesTable'", 1, "resultKind")]
    [InlineData(
        "'matchesTable': {'schema': 'public', 'table': 'users'}",
        "'matchesTable': []",
        "[], 'plan'",
        2,
        "matchesTable"
    )]
    [InlineData("'table': 'users'}", "'table': 5}", "5}, 'plan'", 1, "table")]
    [InlineData("'plan': 'walked'", "'plan': true", "true, 'tableMatch'", 4, "plan")]
    [InlineData("'tableMatch': 'matched'", "'tableMatch': {}", "{}, 'parameters'", 2, "tableMatch")]
    [InlineData("'parameters': " + ParametersJson, "'parameters': {}", "{}, 'columns'", 2, "parameters")]
    [InlineData("'parameters': " + ParametersJson, "'parameters': [5]", "5], 'columns'", 1, "parameters")]
    [InlineData("'columns': " + ColumnsJson, "'columns': {}", "{}}}}", 2, "columns")]
    [InlineData("'columns': " + ColumnsJson, "'columns': ['c']", "'c']}}}", 3, "columns")]
    [InlineData("'name': 'id'", "'name': 5", "5, 'ordinal'", 1, "name")]
    [InlineData("'ordinal': 0, 'type'", "'ordinal': '0', 'type'", "'0', 'type'", 3, "ordinal")]
    [InlineData("'ordinal': 0, 'type'", "'ordinal': 0.0, 'type'", "0.0, 'type'", 3, "ordinal")]
    [InlineData("'ordinal': 0, 'type'", "'ordinal': 2147483648, 'type'", "2147483648", 10, "ordinal")]
    [InlineData("'type': " + IntType, "'type': 'int4'", "'int4', 'nullable'", 6, "type")]
    [InlineData("'nullable': null, ", "'nullable': 'yes', ", "'yes'", 5, "nullable")]
    [InlineData("'typeSource': 'inferred'", "'typeSource': 5", "5}], 'columns'", 1, "typeSource")]
    [InlineData("'nullableSource': 'catalog'", "'nullableSource': 5", "5, 'origin'", 1, "nullableSource")]
    [InlineData("'origin': " + OriginJson, "'origin': 'x'", "'x', 'identity'", 3, "origin")]
    [InlineData("'column': 'tags'", "'column': 5", "5}, 'identity'", 1, "column")]
    [InlineData("'identity': false", "'identity': 1", "1, 'computed'", 1, "identity")]
    [InlineData("'computed': false", "'computed': 'no'", "'no'", 4, "computed")]
    [InlineData("'internalName': 'int4'", "'internalName': 4", "4}, 'nullable': null", 1, "internalName")]
    [InlineData("'element': " + TextType, "'element': 5", "5}, 'nullable': true", 1, "element")]
    public void Read_ValueOfAnotherJsonType_IsWrongTypeAtTheValue(
        string old,
        string replacement,
        string at,
        int length,
        string key
    ) => ShouldBeMalformed(Change(old, replacement), SidecarErrorKind.WrongType, at, length, key);

    [Theory]
    [InlineData(
        "postgres", /*lang=json*/
        "{'name': 'n', 'kind': 'base', 'schema': 's', 'internalName': 'i', 'length': '100'}",
        "'100'",
        5,
        "length"
    )]
    [InlineData(
        "postgres", /*lang=json*/
        "{'name': 'n', 'kind': 'base', 'schema': 's', 'internalName': 'i', 'scale': 1.5}",
        "1.5",
        3,
        "scale"
    )]
    [InlineData(
        "postgres", /*lang=json*/
        "{'name': 'n', 'kind': 'enum', 'schema': 's', 'internalName': 'i', 'labels': ['a', 1]}",
        "1]",
        1,
        "labels"
    )]
    [InlineData(
        "postgres", /*lang=json*/
        "{'name': 'n', 'kind': 'enum', 'schema': 's', 'internalName': 'i', 'labels': 'a'}",
        "'a'}",
        3,
        "labels"
    )]
    [InlineData(
        "postgres", /*lang=json*/
        "{'name': 'n', 'kind': 'range', 'schema': 's', 'internalName': 'i', 'subtype': []}",
        "[]}",
        2,
        "subtype"
    )]
    [InlineData(
        "mssql", /*lang=json*/
        "{'name': 'int', 'maxLength': 'x', 'precision': 10, 'scale': 0}",
        "'x'",
        3,
        "maxLength"
    )]
    [InlineData(
        "mssql", /*lang=json*/
        "{'name': null, 'maxLength': 4, 'precision': 10, 'scale': 0}",
        "null, 'maxLength'",
        4,
        "name"
    )]
    [InlineData(
        "mssql", /*lang=json*/
        "{'name': 'int', 'maxLength': null, 'precision': 10, 'scale': 0}",
        "null, 'precision'",
        4,
        "maxLength"
    )]
    [InlineData(
        "mssql", /*lang=json*/
        "{'name': 'int', 'maxLength': 4, 'precision': null, 'scale': 0}",
        "null, 'scale'",
        4,
        "precision"
    )]
    [InlineData(
        "mssql", /*lang=json*/
        "{'name': 'int', 'maxLength': 4, 'precision': 10, 'scale': null}",
        "null}, 'nullable'",
        4,
        "scale"
    )]
    [InlineData(
        "mssql", /*lang=json*/
        "{'name': 'int', 'maxLength': 4, 'precision': 10, 'scale': 0, 'userType': 5}",
        "5}",
        1,
        "userType"
    )]
    [InlineData(
        "mssql", /*lang=json*/
        "{'name': 'int', 'maxLength': 4, 'precision': 10, 'scale': 0, 'userType': {'name': 5}}",
        "5}",
        1,
        "name"
    )]
    [InlineData(
        "sqlite", /*lang=json*/
        "{'name': 5}",
        "5}",
        1,
        "name"
    )]
    [InlineData("sqlite", "'INTEGER'", "'INTEGER'", 9, "type")]
    public void Read_TypeWithAValueOfAnotherJsonType_IsWrongTypeAtTheValue(
        string engine,
        string type,
        string at,
        int length,
        string key
    ) => ShouldBeMalformed(FileOf(engine, type), SidecarErrorKind.WrongType, at, length, key);

    // A key the reader reads, written twice.  The span is the second key.
    [Theory]
    [InlineData(
        "'formatVersion': 1",
        "'formatVersion': 1, 'formatVersion':1",
        "'formatVersion':1",
        15,
        "formatVersion"
    )]
    [InlineData(
        "'toolVersion': '1.2.3'",
        "'toolVersion': '1.2.3', 'toolVersion': '9'",
        "'toolVersion': '9'",
        13,
        "toolVersion"
    )]
    [InlineData("'queries': {'Q': " + EntryJson + "}", "'queries': {}, 'queries':{}", "'queries':{}", 9, "queries")]
    [InlineData("'Q': " + EntryJson, "'Q': " + EntryJson + ", 'Q': 5", "'Q': 5", 3, "Q")]
    // One name written two ways is one name.
    [InlineData("'Q': " + EntryJson, "'Q': " + EntryJson + ", '\\u0051': 5", "'\\u0051'", 8, "Q")]
    [InlineData("'hash': 'h'", "'hash': 'h', 'hash': 'i'", "'hash': 'i'", 6, "hash")]
    [InlineData(
        "'toolVersion': '1.2.0'",
        "'toolVersion': '1.2.0', 'toolVersion': '8'",
        "'toolVersion': '8'",
        13,
        "toolVersion"
    )]
    [InlineData("'hash': 'h'", "'hash': 'h', 'h\\u0061sh': 'i'", "'h\\u0061sh'", 11, "hash")]
    [InlineData("'table': 'users'}", "'table': 'users', 'table': 'x'}", "'table': 'x'", 7, "table")]
    [InlineData("'nullable': null, ", "'nullable': null, 'nullable': false, ", "'nullable': false", 10, "nullable")]
    [InlineData("'name': 'integer'", "'name': 'integer', 'name': 'int'", "'name': 'int',", 6, "name")]
    [InlineData("'column': 'tags'", "'column': 'tags', 'column': 'x'", "'column': 'x'", 8, "column")]
    [InlineData("'computed': false", "'computed': false, 'computed': null", "'computed': null", 10, "computed")]
    [InlineData(
        "'name': 'integer'",
        "'name': 'integer', 'bindName': 'a', 'bindName': 'b'",
        "'bindName': 'b'",
        10,
        "bindName"
    )]
    public void Read_KeyWrittenTwice_IsDuplicateKeyAtTheSecond(
        string old,
        string replacement,
        string at,
        int length,
        string key
    ) => ShouldBeMalformed(Change(old, replacement), SidecarErrorKind.DuplicateKey, at, length, key);

    [Fact]
    public void Read_UnknownKeyWrittenTwice_IsRead() =>
        ShouldBeRead(Change("'hash': 'h'", "'x': 1, 'hash': 'h', 'x': 2")).Queries.Count.ShouldBe(1);

    // Names are compared ordinally, so these are two queries.
    [Fact]
    public void Read_QueryNamesThatDifferInCase_AreTwoEntries()
    {
        var text = Q(
            "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {"
                + "'q': {'hash': 'a', "
                + "'toolVersion': '1.2.0', 'engine': 'postgres', 'resultKind': 'none', 'parameters': []}, "
                + "'Q': {'hash': 'b', "
                + "'toolVersion': '1.2.0', 'engine': 'postgres', 'resultKind': 'none', 'parameters': []}}}"
        );

        var sidecar = ShouldBeRead(text);

        sidecar.Find("q").ShouldNotBeNull().Hash.ShouldBe("a");
        sidecar.Find("Q").ShouldNotBeNull().Hash.ShouldBe("b");
    }

    [Theory]
    [InlineData("'ordinal': 0, 'type'", "'ordinal': 1, 'type'", "1, 'type'", 1, "1")]
    [InlineData("'ordinal': 0, 'type'", "'ordinal': -1, 'type'", "-1, 'type'", 2, "-1")]
    [InlineData("'ordinal': 0, 'name'", "'ordinal': 7, 'name'", "7, 'name'", 1, "7")]
    public void Read_OrdinalThatIsNotTheIndex_IsOrdinalMismatchAtTheNumber(
        string old,
        string replacement,
        string at,
        int length,
        string ordinal
    ) => ShouldBeMalformed(Change(old, replacement), SidecarErrorKind.OrdinalMismatch, at, length, ordinal);

    // A hand edit that copies an element leaves two with one ordinal.
    [Fact]
    public void Read_SecondParameterWithTheOrdinalOfTheFirst_IsOrdinalMismatch()
    {
        const string Two =
            /*lang=json*/
            "[{'name': 'a', 'ordinal': 0, 'nullable': null}, {'name': 'b', 'ordinal':0, 'nullable': null}]";

        ShouldBeMalformed(
            Change("'parameters': " + ParametersJson, "'parameters': " + Two),
            SidecarErrorKind.OrdinalMismatch,
            "0, 'nullable': null}]",
            1,
            "0"
        );
    }

    [Theory]
    [InlineData("'resultKind': 'rows'", "'resultKind': 'none'")]
    // Key order is not significant: the kind may come after the columns.
    [InlineData("'resultKind': 'rows', 'matchesTable'", "'columns': [], 'resultKind': 'none', 'matchesTable'")]
    public void Read_ColumnsWithoutRows_IsMalformedAtTheColumnsKey(string old, string replacement)
    {
        var text = Change(old, replacement);
        if (replacement.StartsWith("'columns'", StringComparison.Ordinal))
        {
            text = text.Replace(Q(", 'columns': " + ColumnsJson), string.Empty, StringComparison.Ordinal);
        }

        ShouldBeMalformed(text, SidecarErrorKind.ColumnsWithoutRows, "'columns'", 9, null);
    }

    // The first mistake found is the one reported: a key that is missing, before columns that have no rows.
    [Fact]
    public void Read_EntryWithoutAHashAndWithColumnsWithoutRows_IsMissingKeyOfTheHash()
    {
        var text = Q(
            Valid
                .Replace("'hash': 'h', ", string.Empty, StringComparison.Ordinal)
                .Replace("'resultKind': 'rows'", "'resultKind': 'none'", StringComparison.Ordinal)
        );

        ShouldBeMalformed(text, SidecarErrorKind.MissingKey, "{'toolVersion'", 1, "hash");
    }

    [Theory]
    [InlineData("maybe")]
    [InlineData("Rows")]
    [InlineData("")]
    public void Read_ResultKindThatIsNotRowsOrNone_IsUnknownResultKindAtTheValue(string value) =>
        ShouldBeMalformed(
            Change("'resultKind': 'rows'", "'resultKind': '" + value + "'"),
            SidecarErrorKind.UnknownResultKind,
            "'" + value + "', 'matchesTable'",
            value.Length + 2,
            value
        );

    [Theory]
    [InlineData("", 0, 0)]
    [InlineData(" \n\t", 3, 0)]
    [InlineData("[]", 0, 1)]
    [InlineData("5", 0, 1)]
    [InlineData("\"formatVersion\"", 0, 15)]
    [InlineData("null", 0, 4)]
    // A byte order mark is the caller's to remove, as the compiler does for a file it reads.
    [InlineData("﻿{\"formatVersion\": 1}", 0, 1)]
    [InlineData("{\"formatVersion\": 1} x", 21, 1)]
    [InlineData("{\"formatVersion\": 1}{}", 20, 1)]
    [InlineData( /*lang=json*/
        "{\"formatVersion\": 1,}",
        20,
        1
    )]
    [InlineData( /*lang=json*/
        "{\"formatVersion\": 1 /* c */}",
        20,
        1
    )]
    [InlineData( /*lang=json*/
        "{\"formatVersion\": 1, // c\n\"toolVersion\": \"1\"}",
        21,
        1
    )]
    [InlineData("{\"formatVersion\": 1", 19, 0)]
    [InlineData( /*lang=json*/
        "{\"formatVersion\": 01}",
        19,
        1
    )]
    [InlineData( /*lang=json*/
        "{'formatVersion': 1}",
        1,
        1
    )]
    // Not valid JSON, whatever its version.
    [InlineData("{\"formatVersion\": 2, \"queries\": [}", 33, 1)]
    public void Read_TextThatIsNotOneJsonObject_IsInvalidJson(string text, int start, int length)
    {
        var result = SidecarReader.Read(text, unreleased: false);

        result.Sidecar.ShouldBeNull();
        result.FormatVersion.ShouldBeNull();
        result.Error.ShouldBe(new SidecarError(SidecarErrorKind.InvalidJson, new TextSpan(start, length), null));
    }

    // The settings files read comments and trailing commas; a sidecar is strict JSON.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Read_FileWithACommentOrATrailingComma_IsInvalidJson(bool comment)
    {
        var text = SidecarExamples.Read(SidecarExamples.Users);
        var at = comment ? text.IndexOf('{', StringComparison.Ordinal) + 1 : text.LastIndexOf('}');
        var changed = text.Insert(at, comment ? "// c\n" : ",");

        var result = SidecarReader.Read(changed, unreleased: false);

        result.Sidecar.ShouldBeNull();
        result.Error.ShouldNotBeNull().Kind.ShouldBe(SidecarErrorKind.InvalidJson);
    }

    // The first object is level 1, so an unknown key may hold 63 arrays, each inside the one before.
    [Theory]
    [InlineData(63, true)]
    [InlineData(64, false)]
    public void Read_NestingUnderAnUnknownKey_IsReadToSixtyFourLevels(int arrays, bool read)
    {
        const string Start = "{\"formatVersion\": 2, \"x\": ";
        var text = Start + new string('[', arrays) + new string(']', arrays) + "}";

        var result = SidecarReader.Read(text, unreleased: false);

        result.FormatVersion.ShouldBe(read ? 2 : null);
        result.Error.ShouldBe(
            read
                ? null
                : new SidecarError(SidecarErrorKind.InvalidJson, new TextSpan(Start.Length + arrays - 1, 1), null)
        );
    }

    // A reader of format 1 cannot say whether a file of format 2 is well formed: it reads the version and stops.
    [Theory]
    [InlineData( /*lang=json*/
        "{'formatVersion': 2, 'toolVersion': '9.0.0', 'queries': {}}",
        2
    )]
    [InlineData( /*lang=json*/
        "{'formatVersion': 2, 'queries': 5, 'toolVersion': null}",
        2
    )]
    [InlineData( /*lang=json*/
        "{'queries': {'Q': {'hash': 5}}, 'formatVersion': 3}",
        3
    )]
    [InlineData( /*lang=json*/
        "{'formatVersion': 0}",
        0
    )]
    [InlineData( /*lang=json*/
        "{'formatVersion': -1}",
        -1
    )]
    [InlineData( /*lang=json*/
        "{'formatVersion': 2147483647}",
        int.MaxValue
    )]
    // What format 1 calls a mistake is not judged in a file of another format.
    [InlineData( /*lang=json*/
        "{'formatVersion': 2, 'toolVersion': 5, 'toolVersion': 6, 'queries': 1, 'queries': 2}",
        2
    )]
    [InlineData( /*lang=json*/
        "{'toolVersion': 5, 'toolVersion': 6, 'formatVersion': 2}",
        2
    )]
    public void Read_AnotherFormatVersion_IsItsVersionAlone(string text, int version) =>
        SidecarReader.Read(Q(text), unreleased: false).ShouldBe(new SidecarReadResult(null, version, null));

    // A second formatVersion is a mistake in any version, wherever the first one stopped the search for it.
    [Theory]
    [InlineData( /*lang=json*/
        "{'formatVersion': 2, 'x': {}, 'formatVersion' :2}"
    )]
    [InlineData( /*lang=json*/
        "{'formatVersion': 2, 'x': {}, 'formatVersion' :1}"
    )]
    [InlineData( /*lang=json*/
        "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {}, 'formatVersion' :2}"
    )]
    public void Read_SecondFormatVersion_IsDuplicateKey(string text) =>
        ShouldBeMalformed(Q(text), SidecarErrorKind.DuplicateKey, "'formatVersion' :", 15, "formatVersion");

    [Fact]
    public void Read_EngineTheReaderDoesNotKnow_ReadsEachTypeAsItsName()
    {
        var text = FileOf(
            "sqlite", /*lang=json*/
            "{'name': 'INTEGER', 'affinity': 'int', 'kind': 5, 'maxLength': 'x'}"
        );

        var entry = ShouldBeRead(text).Queries[0];

        entry.Engine.ShouldBe("sqlite");
        entry.Columns.ShouldNotBeNull()[0].Type.ShouldBe(new OtherEngineType("INTEGER"));
    }

    [Theory]
    [InlineData("mysql")]
    [InlineData("mariadb")]
    public void Read_MySqlType_ReadsEveryKey(string engine)
    {
        ShouldReadMySql(
                engine, /*lang=json*/
                "{'name': 'varchar(100)', 'dataType': 'varchar', 'unsigned': false, 'length': 100}"
            )
            .ShouldBe(new MySqlType("varchar(100)", "varchar", false, 100, null, null, null, null));
        ShouldReadMySql(
                engine,
                // A quote of the name is escaped, since every other one becomes a double quote.
                "{'name': 'enum(\\u0027a\\u0027,\\u0027b\\u0027)', 'dataType': 'enum', 'unsigned': false, "
                    + "'labels': ['a', 'b']}"
            )
            .ShouldBe(new MySqlType("enum('a','b')", "enum", false, null, null, null, null, Of("a", "b")));
        ShouldReadMySql(
                engine, /*lang=json*/
                "{'name': 'decimal(10,2)', 'dataType': 'decimal', 'unsigned': false, 'precision': 10, 'scale': 2}"
            )
            .ShouldBe(new MySqlType("decimal(10,2)", "decimal", false, null, 10, 2, null, null));
        ShouldReadMySql(
                engine, /*lang=json*/
                "{'name': 'datetime(3)', 'dataType': 'datetime', 'unsigned': false, 'fractionalSeconds': 3}"
            )
            .ShouldBe(new MySqlType("datetime(3)", "datetime", false, null, null, null, 3, null));
        ShouldReadMySql(
                engine, /*lang=json*/
                "{'name': 'int unsigned', 'dataType': 'int', 'unsigned': true}"
            )
            .ShouldBe(MySql("int unsigned", unsigned: true));
    }

    // A required key given as null is missing, as one left out is: the family's reader takes a null as no value.
    [Theory]
    [InlineData("mysql", "name", false)]
    [InlineData("mysql", "dataType", false)]
    [InlineData("mysql", "unsigned", false)]
    [InlineData("mariadb", "name", false)]
    [InlineData("mariadb", "dataType", false)]
    [InlineData("mariadb", "unsigned", false)]
    [InlineData("mysql", "name", true)]
    [InlineData("mysql", "dataType", true)]
    [InlineData("mysql", "unsigned", true)]
    [InlineData("mariadb", "name", true)]
    [InlineData("mariadb", "dataType", true)]
    [InlineData("mariadb", "unsigned", true)]
    public void Read_MySqlTypeMissingRequiredKey_IsMissingKey(string engine, string key, bool asNull)
    {
        var members = MySqlMembers.Where(member => !member.StartsWith("'" + key + "'", StringComparison.Ordinal));
        if (asNull)
        {
            members = members.Append("'" + key + "': null");
        }

        var type = "{" + string.Join(", ", members) + "}";

        ShouldBeMalformed(FileOf(engine, type), SidecarErrorKind.MissingKey, type, 1, key, unreleased: true);
    }

    [Theory]
    [InlineData("mysql")]
    [InlineData("mariadb")]
    public void Read_MySqlTypeUnknownKey_IsSkipped(string engine) =>
        ShouldReadMySql(
                engine, /*lang=json*/
                "{'name': 'int', 'columnType': 'int(11)', 'dataType': 'int', 'unsigned': false, 'future': {'a': [1]}}"
            )
            .ShouldBe(MySql());

    // The bind name is a key of a parameter's own type alone, under the family as under every engine.
    [Theory]
    [InlineData("mysql")]
    [InlineData("mariadb")]
    public void Read_MySqlBindName_OnParameterAlone(string engine)
    {
        const string Type = /*lang=json*/
            "{'name': 'int', 'bindName': 'Int32', 'dataType': 'int', 'unsigned': false}";

        var parameter = ShouldBeRead(ParameterFileOf(engine, Type), unreleased: true).Queries[0].Parameters[0].Type;
        var column = ShouldBeRead(FileOf(engine, Type), unreleased: true).Queries[0].Columns.ShouldNotBeNull()[0].Type;

        parameter.ShouldBe(MySql() with { BindName = "Int32" });
        column.ShouldBe(MySql());
    }

    // Off, the family's entry reads as it did before its record: each type as its name, whatever else it holds.
    [Theory]
    [InlineData("mysql")]
    [InlineData("mariadb")]
    public void Read_MySqlEntryUnreleasedOff_ReadsTypeAsNameAlone(string engine)
    {
        var entry = ShouldBeRead(
            FileOf(
                engine, /*lang=json*/
                "{'name': 'int'}"
            )
        ).Queries[0];

        entry.Engine.ShouldBe(engine);
        entry.Columns.ShouldNotBeNull()[0].Type.ShouldBe(new OtherEngineType("int"));
    }

    // The switch chooses only the family's reader: an entry of either engine before it reads the same under both.
    [Theory]
    [InlineData(SidecarExamples.Users)]
    [InlineData(SidecarExamples.Orders)]
    public void Read_PostgresAndSqlServerEntries_SameUnderEitherSwitch(string name)
    {
        var text = SidecarExamples.Read(name);

        SidecarReader.Read(text, unreleased: true).ShouldBe(SidecarReader.Read(text, unreleased: false));
    }

    [Fact]
    public void Read_EngineTheReaderDoesNotKnow_StillNeedsATypesName() =>
        ShouldBeMalformed(
            FileOf(
                "sqlite", /*lang=json*/
                "{'affinity': 'int'}"
            ),
            SidecarErrorKind.MissingKey,
            "{'affinity'",
            1,
            "name"
        );

    // An unknown kind is kept, for the type map to judge at the column: the reader asks nothing more.
    [Fact]
    public void Read_KindTheReaderDoesNotKnow_KeepsItAndRequiresNoNestedType()
    {
        var text = FileOf(
            "postgres", /*lang=json*/
            "{'name': 'n', 'kind': 'pseudo', 'schema': 's', 'internalName': 'i'}"
        );

        var type = ShouldBeRead(text).Queries[0].Columns.ShouldNotBeNull()[0].Type.ShouldBeOfType<PostgresType>();

        type.Kind.ShouldBe("pseudo");
        type.TryGetKind(out _).ShouldBeFalse();
    }

    [Fact]
    public void Read_ProvenanceValueTheReaderDoesNotKnow_KeepsIt()
    {
        var text = Change("'plan': 'walked'", "'plan': 'guessed'")
            .Replace(Q("'tableMatch': 'matched'"), Q("'tableMatch': 'almost'"), StringComparison.Ordinal)
            .Replace(Q("'typeSource': 'inferred'"), Q("'typeSource': 'asked'"), StringComparison.Ordinal)
            .Replace(Q("'nullableSource': 'catalog'"), Q("'nullableSource': 'oracle'"), StringComparison.Ordinal);

        var entry = ShouldBeRead(text).Queries[0];

        entry.Plan.ShouldBe("guessed");
        entry.TableMatch.ShouldBe("almost");
        entry.Parameters[0].TypeSource.ShouldBe("asked");
        entry.Columns.ShouldNotBeNull()[0].NullableSource.ShouldBe("oracle");
    }

    // The value under an unknown key may be any JSON, a number with a fraction or an exponent included.
    [Fact]
    public void Read_UnknownKeyAtEveryLevel_IsSkippedWithItsValue()
    {
        const string Unknown = "'future': {'a': [1.5, -2e10, {'b': null}], 'name': 'x', 'ordinal': 'x'}, ";
        var text = Q(Valid)
            .Replace(Q("'formatVersion'"), Q(Unknown + "'formatVersion'"), StringComparison.Ordinal)
            .Replace(Q("'hash'"), Q(Unknown + "'hash'"), StringComparison.Ordinal)
            .Replace(
                Q("'schema': 'public', 'table': 'users'}"),
                Q(Unknown + "'schema': 'public', 'table': 'users'}"),
                StringComparison.Ordinal
            )
            .Replace(Q("'name': 'id'"), Q(Unknown + "'name': 'id'"), StringComparison.Ordinal)
            .Replace(Q("'name': 'integer'"), Q(Unknown + "'name': 'integer'"), StringComparison.Ordinal)
            .Replace(Q("'ordinal': 0, 'name'"), Q(Unknown + "'ordinal': 0, 'name'"), StringComparison.Ordinal)
            .Replace(Q("'name': 'text'"), Q(Unknown + "'name': 'text'"), StringComparison.Ordinal)
            .Replace(Q("'column': 'tags'"), Q(Unknown + "'column': 'tags'"), StringComparison.Ordinal);

        WithoutSpans(ShouldBeRead(text)).ShouldBe(WithoutSpans(ShouldBeRead(Q(Valid))));
    }

    // One array before the engine and one after it: the first is passed over and the second read where it stands.
    [Theory]
    [InlineData(", 'parameters': " + ParametersJson, "'parameters': " + ParametersJson + ", ")]
    [InlineData(", 'columns': " + ColumnsJson, "'columns': " + ColumnsJson + ", ")]
    public void Read_OneArrayBeforeTheEngine_ReadsTheSameModel(string old, string moved)
    {
        var text = Change(old, string.Empty).Replace(Q("{'hash'"), Q("{" + moved + "'hash'"), StringComparison.Ordinal);

        WithoutSpans(ShouldBeRead(text)).ShouldBe(WithoutSpans(ShouldBeRead(Q(Valid))));
    }

    // A mistake in an array that was passed over is found as one in an array read where it stands is.
    [Theory]
    [InlineData("null", "[]", "rows", "WrongType", "null, 'columns'", 4, "parameters")]
    [InlineData("{}", "[]", "rows", "WrongType", "{}, 'columns'", 2, "parameters")]
    [InlineData("[5]", "[]", "rows", "WrongType", "5], 'columns'", 1, "parameters")]
    [InlineData("[]", "null", "rows", "WrongType", "null, 'engine'", 4, "columns")]
    [InlineData("[]", "null", "none", "WrongType", "null, 'engine'", 4, "columns")]
    [InlineData("[]", "['c']", "rows", "WrongType", "'c'], 'engine'", 3, "columns")]
    [InlineData("[]", "[]", "none", "ColumnsWithoutRows", "'columns'", 9, null)]
    [InlineData( /*lang=json*/
        "[{'name': 'a', 'ordinal': 1, 'nullable': null}]",
        "[]",
        "rows",
        "OrdinalMismatch",
        "1, 'nullable'",
        1,
        "1"
    )]
    [InlineData( /*lang=json*/
        "[{'name': 'a', 'nullable': null}]",
        "[]",
        "rows",
        "MissingKey",
        "{'name': 'a'",
        1,
        "ordinal"
    )]
    [InlineData(
        "[]", /*lang=json*/
        "[{'ordinal': 0, 'name': 'c', 'type': {'kind': 'base'}, 'nullable': null}]",
        "rows",
        "MissingKey",
        "{'kind'",
        1,
        "name"
    )]
    public void Read_MistakeInAnArrayBeforeTheEngine_IsFound(
        string parameters,
        string columns,
        string resultKind,
        string kind,
        string at,
        int length,
        string? argument
    )
    {
        var text = Q(
            "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {'Q': {'hash': 'h', "
                + "'toolVersion': '1.2.0', 'resultKind': '"
                + resultKind
                + "', 'parameters': "
                + parameters
                + ", 'columns': "
                + columns
                + ", 'engine': 'postgres'}}}"
        );

        ShouldBeMalformed(text, Enum.Parse<SidecarErrorKind>(kind), at, length, argument);
    }

    // The types of an entry need its engine, and the engine may be the last key.
    [Fact]
    public void Read_KeysInAnotherOrder_ReadsTheSameModel() =>
        WithoutSpans(ShouldBeRead(Reordered)).ShouldBe(WithoutSpans(ShouldBeRead(Q(Valid))));

    // A family entry whose arrays come before its engine, as a formatter that sorts keys writes it: the arrays passed
    // over are read with the switch too, so each type is the family's record the in-order file gives.
    [Theory]
    [InlineData("mysql")]
    [InlineData("mariadb")]
    public void Read_MySqlEntryArraysBeforeTheEngine_ReadsTheSameMySqlTypes(string engine)
    {
        const string Parameters =
            "'parameters': [{'name': 'id', 'ordinal': 0, 'type': {'name': 'int unsigned', 'dataType': 'int', "
            + "'unsigned': true}, 'nullable': null, 'typeSource': 'inferred'}]";
        const string Columns =
            "'columns': [{'ordinal': 0, 'name': 'c', 'type': {'name': 'varchar(100)', 'dataType': 'varchar', "
            + "'unsigned': false, 'length': 100}, 'nullable': null}]";
        const string Head = "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {'Q': {'hash': 'h', ";
        var engineKey = "'engine': '" + engine + "'";
        var inOrder = Q(
            Head
                + "'toolVersion': '1.2.0', "
                + engineKey
                + ", 'resultKind': 'rows', "
                + Parameters
                + ", "
                + Columns
                + "}}}"
        );
        var arraysFirst = Q(
            Head + Columns + ", " + Parameters + ", 'toolVersion': '1.2.0', 'resultKind': 'rows', " + engineKey + "}}}"
        );

        var expected = ShouldBeRead(inOrder, unreleased: true).Queries[0];
        var entry = ShouldBeRead(arraysFirst, unreleased: true).Queries[0];

        expected.Parameters[0].Type.ShouldBe(MySql("int unsigned", unsigned: true));
        expected
            .Columns.ShouldNotBeNull()[0]
            .Type.ShouldBe(new MySqlType("varchar(100)", "varchar", false, 100, null, null, null, null));
        entry.Parameters[0].Type.ShouldBe(expected.Parameters[0].Type);
        entry.Columns.ShouldNotBeNull()[0].Type.ShouldBe(expected.Columns.ShouldNotBeNull()[0].Type);
    }

    private static string CreateReordered()
    {
        var text = Q(
            "{'queries': {'Q': {'columns': "
                + "[{'computed': false, 'identity': false"
                + ", 'origin': {'column': 'tags', 'table': 'users', 'schema': 'public'}"
                + ", 'nullableSource': 'catalog', 'nullable': true, 'type': {'element': {'internalName': 'text'"
                + ", 'schema': 'pg_catalog', 'kind': 'base', 'name': 'text'}, 'internalName': '_text'"
                + ", 'schema': 'pg_catalog', 'kind': 'array', 'name': 'text[]'}, 'name': 'tags', 'ordinal': 0}]"
                + ", 'parameters': [{'typeSource': 'inferred', 'nullable': null, 'type': {'internalName': 'int4'"
                + ", 'schema': 'pg_catalog', 'kind': 'base', 'name': 'integer'}, 'ordinal': 0, 'name': 'id'}]"
                + ", 'tableMatch': 'matched', 'plan': 'walked', 'matchesTable': {'table': 'users', 'schema': 'public'}"
                + ", 'resultKind': 'rows', 'serverVersion': '16.4', 'database': 'app', 'engine': 'postgres'"
                + ", 'toolVersion': '1.2.0', 'hash': 'h'}}, 'toolVersion': '1.2.3', 'formatVersion': 1}"
        );
        return text;
    }

    [Fact]
    public void Read_SqlServerType_ReadsItsFacetsAndItsUserType()
    {
        const string Type =
            "{'name': 'geography', 'maxLength': -1, 'precision': 0, 'scale': 0, 'userType': {'schema': 'sys'"
            + ", 'name': 'geography', 'assemblyQualifiedName': 'Microsoft.SqlServer.Types.SqlGeography'}}";

        var column = ShouldBeRead(FileOf("mssql", Type)).Queries[0].Columns.ShouldNotBeNull()[0];

        column.Type.ShouldBe(
            SqlServer(
                "geography",
                -1,
                0,
                0,
                new SqlServerUserType("sys", "geography", "Microsoft.SqlServer.Types.SqlGeography")
            )
        );
    }

    [Fact]
    public void Read_NoQueries_IsAnEmptySidecar() =>
        ShouldBeRead(
            Q( /*lang=json*/
                "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {}}"
            )
        )
            .Queries.ShouldBeEmpty();

    // The bind name is the driver's name for the type of a parameter, and a key of that type alone.
    [Theory]
    [InlineData(
        "postgres", /*lang=json*/
        "{'name': 'integer', 'bindName': 'integer', 'kind': 'base', 'schema': 'pg_catalog', 'internalName': 'int4'}",
        "integer"
    )]
    [InlineData(
        "mssql", /*lang=json*/
        "{'name': 'int', 'bindName': 'dbo.Ids', 'maxLength': 4, 'precision': 10, 'scale': 0}",
        "dbo.Ids"
    )]
    [InlineData(
        "sqlite", /*lang=json*/
        "{'name': 'INTEGER', 'bindName': 'INT'}",
        "INT"
    )]
    public void Read_BindNameOnAParameterType_IsRead(string engine, string type, string bindName)
    {
        var read = ShouldBeRead(ParameterFileOf(engine, type)).Queries[0].Parameters[0].Type;

        read.ShouldNotBeNull().BindName.ShouldBe(bindName);
    }

    [Theory]
    [InlineData(
        "postgres", /*lang=json*/
        "{'name': 'integer', 'kind': 'base', 'schema': 'pg_catalog', 'internalName': 'int4', 'bindName': 'integer'}"
    )]
    [InlineData(
        "mssql", /*lang=json*/
        "{'name': 'int', 'bindName': 'int', 'maxLength': 4, 'precision': 10, 'scale': 0}"
    )]
    [InlineData(
        "sqlite", /*lang=json*/
        "{'name': 'INTEGER', 'bindName': 'INT'}"
    )]
    public void Read_BindNameOnAColumnType_IsIgnored(string engine, string type)
    {
        var read = ShouldBeRead(FileOf(engine, type)).Queries[0].Columns.ShouldNotBeNull()[0].Type;

        read.ShouldNotBeNull().BindName.ShouldBeNull();
    }

    [Theory]
    [InlineData("array", "element")]
    [InlineData("domain", "base")]
    [InlineData("range", "subtype")]
    public void Read_BindNameOnATypeNestedInAParameterType_IsIgnored(string kind, string key)
    {
        const string Nested =
            /*lang=json*/
            "{'name': 'integer', 'kind': 'base', 'schema': 'pg_catalog', 'internalName': 'int4', 'bindName': 'i'}";
        var type =
            "{'name': 'n', 'bindName': 'n', 'kind': '"
            + kind
            + "', 'schema': 'public', 'internalName': 'n', '"
            + key
            + "': "
            + Nested
            + "}";

        var read = ShouldBeRead(ParameterFileOf("postgres", type)).Queries[0].Parameters[0].Type;

        read.ShouldBe(
            Postgres(
                "n",
                kind,
                "public",
                "n",
                element: kind == "array" ? Postgres() : null,
                baseType: kind == "domain" ? Postgres() : null,
                subtype: kind == "range" ? Postgres() : null,
                bindName: "n"
            )
        );
    }

    // null is not a string either: no engine's reader takes a parameter type's bind name as null.
    [Theory]
    [InlineData(
        "postgres", /*lang=json*/
        "{'name': 'integer', 'bindName': 3, 'kind': 'base', 'schema': 'pg_catalog', 'internalName': 'int4'}",
        "3,",
        1
    )]
    [InlineData(
        "postgres", /*lang=json*/
        "{'name': 'integer', 'bindName': null, 'kind': 'base', 'schema': 'pg_catalog', 'internalName': 'int4'}",
        "null, 'kind'",
        4
    )]
    [InlineData(
        "mssql", /*lang=json*/
        "{'name': 'int', 'bindName': null, 'maxLength': 4, 'precision': 10, 'scale': 0}",
        "null, 'maxLength'",
        4
    )]
    [InlineData(
        "sqlite", /*lang=json*/
        "{'name': 'INTEGER', 'bindName': null}",
        "null}",
        4
    )]
    public void Read_BindNameThatIsNotAString_IsWrongTypeAtTheValue(
        string engine,
        string type,
        string at,
        int length
    ) => ShouldBeMalformed(ParameterFileOf(engine, type), SidecarErrorKind.WrongType, at, length, "bindName");

    // A file with one column of one type, under an engine.
    private static string FileOf(string engine, string type) =>
        Q(
            "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {'Q': {'hash': 'h', "
                + "'toolVersion': '1.2.0', 'engine': '"
                + engine
                + "', 'resultKind': 'rows', 'parameters': [], 'columns': [{'ordinal': 0, 'name': 'c', 'type': "
                + type
                + ", 'nullable': null}]}}}"
        );

    // A file with one parameter of one type, under an engine.
    private static string ParameterFileOf(string engine, string type) =>
        Q(
            "{'formatVersion': 1, 'toolVersion': '1.2.3', 'queries': {'Q': {'hash': 'h', "
                + "'toolVersion': '1.2.0', 'engine': '"
                + engine
                + "', 'resultKind': 'none', 'parameters': [{'name': 'p', 'ordinal': 0, 'type': "
                + type
                + ", 'nullable': null, 'typeSource': 'inferred'}]}}}"
        );

    private static string Q(string json) => json.Replace('\'', '"');

    // Valid with one snippet replaced.  The snippet must be there exactly once, so that a test cannot go on passing
    // after Valid changes under it.
    private static string Change(string old, string replacement)
    {
        var first = Valid.IndexOf(old, StringComparison.Ordinal);
        first.ShouldBeGreaterThanOrEqualTo(0, old);
        Valid.IndexOf(old, first + 1, StringComparison.Ordinal).ShouldBe(-1, old);
        return Q(Valid.Replace(old, replacement, StringComparison.Ordinal));
    }

    // The type of the one column of a file of the family's engine, read with the switch on.
    private static SidecarType? ShouldReadMySql(string engine, string type) =>
        ShouldBeRead(FileOf(engine, type), unreleased: true).Queries[0].Columns.ShouldNotBeNull()[0].Type;

    private static Sidecar ShouldBeRead(string text, bool unreleased = false)
    {
        var result = SidecarReader.Read(text, unreleased);

        result.Error.ShouldBeNull();
        result.FormatVersion.ShouldBe(SidecarFormat.Version);
        return result.Sidecar.ShouldNotBeNull();
    }

    // The span starts where `at` is first found in the text.
    private static void ShouldBeMalformed(
        string text,
        SidecarErrorKind kind,
        string at,
        int length,
        string? argument,
        bool unreleased = false
    )
    {
        var start = text.IndexOf(Q(at), StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, at);

        var result = SidecarReader.Read(text, unreleased);

        result.Sidecar.ShouldBeNull();
        result.FormatVersion.ShouldBeNull();
        result.Error.ShouldBe(new SidecarError(kind, new TextSpan(start, length), argument));
    }
}
