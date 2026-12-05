using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using SqlSource.Diagnostics;
using SqlSource.Generation;
using SqlSource.Generation.Sidecars;
using SqlSource.Generation.Types;
using SqlSource.Generation.Types.Drivers;
using SqlSource.Generation.Types.MappedTypes;
using SqlSource.Parsing;
using SqlSource.Settings;
using SqlSource.Settings.ColumnTypes;
using SqlSource.Settings.Libraries;
using SqlSource.Settings.TypeOverrides;
using SqlSource.Snapshot;
using SqlSource.Testing;
using SqlSource.Testing.Generator;
using SqlSource.Testing.Snapshot;
using Xunit;

namespace SqlSource.Tests.Generation.Types;

// The typer called directly, for what no sidecar the reader accepts can hold, and for SQL Server's map and type
// override over one entry built here.  The driver tests of the type override are in
// tests/SqlSource.Tests/Generator/TypeOverrideLevelTests.cs, and those of SQL Server's models in
// tests/SqlSource.Tests/Generator/SqlServerModelTests.cs.
public sealed class QueryTyperTests
{
    private const string Guid = "global::System.Guid";
    private const string DateTime = "global::System.DateTime";
    private const string Email = "global::MyApp.Email";
    private const string Version = "global::MyApp.Version";
    private const string Assembly = "MyApp.Types, Version=1.0.0.0";

    private static readonly SqlClientProbe WithoutSqlClient = new(false, false, false, null);

    private static readonly SqlClientProbe SqlClient61 = new(true, true, false, "6.1.7");

    private static readonly SqlClientProbe SqlClient60 = new(true, false, false, "6.0.5");

    // A driver below 6.1 merged into an assembly of another name, whose version is unknown.
    private static readonly SqlClientProbe MergedSqlClient60 = new(true, false, false, null);

    // The reader refuses an array without its element, which only a sidecar edited by hand has.  Such an array has no
    // key to write, so an entry of its own name does not map it: it gets the help to describe again.
    [Fact]
    public void Type_ArrayWithoutItsElement_IsSqlsrc246EvenWithAnEntryOfItsOwnKey()
    {
        var array = TestSidecars.Postgres(
            name: "user_status[]",
            kind: SidecarValues.Kind.Array,
            schema: "public",
            internalName: "_user_status"
        );

        var types = QueryTyper.Type(
            InputOf(
                SqlDialect.PostgreSql,
                Entry(SidecarValues.Engine.Postgres, columns: [array]),
                new SettingsLevel
                {
                    TypeOverrides = PerEngine.Only<EquatableArray<TypeOverride>?>(
                        DatabaseEngine.PostgreSql,
                        TestSidecars.Of(
                            new TypeOverride(
                                "public._user_status",
                                Guid,
                                SettingPlace.OfSettingsFile("/app/sqlsource.json", 1)
                            )
                        )
                    ),
                }
            )
        );

        types.Queries.ShouldBeEmpty();
        var diagnostic = types.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Descriptor.ShouldBe(SqlDiagnostics.TypeHasNoCSharpType);
        diagnostic.Arguments.ShouldBe(["column 'c0'", "user_status[]", "Run 'sqlsource describe'"]);
    }

    // No usable entry holds a type of an engine this version does not know, since its engine is its file's dialect, so
    // the typer meets one only when a test hands it the entry: it has no map, and gets the help to describe again.
    [Fact]
    public void Type_ColumnOfAnEngineThisVersionDoesNotKnow_IsSqlsrc246()
    {
        var entry = Entry(SidecarValues.Engine.Postgres, columns: [new OtherEngineType("INTEGER")]);

        var types = QueryTyper.Type(InputOf(SqlDialect.PostgreSql, entry, SettingsLevel.None));

        types.Queries.ShouldBeEmpty();
        var diagnostic = types.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Descriptor.ShouldBe(SqlDiagnostics.TypeHasNoCSharpType);
        diagnostic.Arguments.ShouldBe(["column 'c0'", "INTEGER", "Run 'sqlsource describe'"]);
    }

    // Handed the same way, a -- param: marker's C# type does not map such a type either: the marker's type needs the
    // map's beside it.
    [Fact]
    public void Type_MarkedParameterOfAnEngineThisVersionDoesNotKnow_IsSqlsrc246()
    {
        var entry = Entry(SidecarValues.Engine.Postgres, parameters: [new OtherEngineType("INTEGER")]);

        var types = QueryTyper.Type(
            InputOf(
                SqlDialect.PostgreSql,
                entry,
                SettingsLevel.None,
                sql: "-- name: GetUser\n-- param: @p0 -> long\nSELECT @p0;\n"
            )
        );

        types.Queries.ShouldBeEmpty();
        var diagnostic = types.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Descriptor.ShouldBe(SqlDiagnostics.TypeHasNoCSharpType);
        diagnostic.Arguments.ShouldBe(["parameter 'p0'", "INTEGER", "Run 'sqlsource describe'"]);
    }

    // Each type of an mssql file's entry is SQL Server's map's, an alias type's its base's, facets dropped.
    [Fact]
    public void Type_SqlServerEntry_IsTypedByItsMap()
    {
        var entry = Entry(
            SidecarValues.Engine.SqlServer,
            parameters: [TestSidecars.SqlServer("int"), TestSidecars.SqlServer("nvarchar(50)", maxLength: 100)],
            columns:
            [
                TestSidecars.SqlServer("datetime2(7)", maxLength: 8, precision: 27, scale: 7),
                TestSidecars.SqlServer("uniqueidentifier", maxLength: 16, precision: 0),
                EmailType(),
            ]
        );

        var types = QueryTyper.Type(InputOf(SqlDialect.SqlServer, entry, SettingsLevel.None));

        types.Diagnostics.ShouldBeEmpty();
        var query = types.Queries.ShouldHaveSingleItem();
        query.Parameters.Select(type => type.Text).ShouldBe(["int", "string"]);
        query.Columns.ShouldNotBeNull().Select(type => type.Text).ShouldBe([DateTime, Guid, "string"]);
    }

    // Each type of a mysql or mariadb file's entry is the family's map's, the same rows for both engines.
    [Theory]
    [InlineData((int)SqlDialect.MySql, SidecarValues.Engine.MySql)]
    [InlineData((int)SqlDialect.MariaDb, SidecarValues.Engine.MariaDb)]
    public void Type_MySqlFamilyEntry_IsTypedByItsMap(int dialect, string engine)
    {
        var entry = Entry(
            engine,
            parameters: [UnsignedInt(), TestSidecars.MySql("varchar(100)", length: 100)],
            columns: [UnsignedInt(), TestSidecars.MySql("varchar(100)", length: 100)]
        );

        var types = QueryTyper.Type(InputOf((SqlDialect)dialect, entry, SettingsLevel.None));

        types.Diagnostics.ShouldBeEmpty();
        var query = types.Queries.ShouldHaveSingleItem();
        query.Parameters.Select(type => type.Text).ShouldBe(["uint", "string"]);
        var columns = query.Columns.ShouldNotBeNull();
        columns.Select(type => type.Text).ShouldBe(["uint", "string"]);
        columns.Select(type => type.Key).ShouldBe(["int unsigned", "varchar"]);
    }

    // A -- param: marker's C# type stands for the family's type, with the map's beside it, which has no JSON.
    [Theory]
    [InlineData((int)SqlDialect.MySql, SidecarValues.Engine.MySql)]
    [InlineData((int)SqlDialect.MariaDb, SidecarValues.Engine.MariaDb)]
    public void Type_MarkedParameterOfTheMySqlFamily_IsTheMarkersType(int dialect, string engine)
    {
        var entry = Entry(engine, parameters: [TestSidecars.MySql()]);

        var types = QueryTyper.Type(
            InputOf(
                (SqlDialect)dialect,
                entry,
                SettingsLevel.None,
                sql: "-- name: GetUser\n-- param: @p0 -> long\nSELECT @p0;\n"
            )
        );

        types.Diagnostics.ShouldBeEmpty();
        var parameter = types.Queries.ShouldHaveSingleItem().Parameters.ShouldHaveSingleItem();
        parameter.Text.ShouldBe("long");
        parameter.Key.ShouldBe("int");
        parameter.Database.ShouldBe(new DatabaseType("int", true, false));
    }

    // A type that the family's map has no row for is SQLSRC246, whose help is the type override's entry of its key,
    // and never an exception.
    [Theory]
    [InlineData((int)SqlDialect.MySql, SidecarValues.Engine.MySql)]
    [InlineData((int)SqlDialect.MariaDb, SidecarValues.Engine.MariaDb)]
    public void Type_MySqlFamilyTypeWithNoRow_IsSqlsrc246(int dialect, string engine)
    {
        var entry = Entry(engine, columns: [TestSidecars.MySql("geometry")]);

        var types = QueryTyper.Type(InputOf((SqlDialect)dialect, entry, SettingsLevel.None));

        types.Queries.ShouldBeEmpty();
        var diagnostic = types.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Descriptor.ShouldBe(SqlDiagnostics.TypeHasNoCSharpType);
        diagnostic.Arguments.ShouldBe([
            "column 'c0'",
            "geometry",
            "Map it with the type override, as geometry=<a C# type>",
        ]);
    }

    // vector's C# type is SqlClient's own, which a project without SqlClient cannot name.
    [Fact]
    public void Type_SqlServerTypeOfSqlClientWithoutIt_IsSqlsrc269()
    {
        var entry = Entry(
            SidecarValues.Engine.SqlServer,
            columns: [TestSidecars.SqlServer("vector(3)", maxLength: 20, precision: 0)]
        );

        var without = QueryTyper.Type(InputOf(SqlDialect.SqlServer, entry, SettingsLevel.None, WithoutSqlClient));
        var with = QueryTyper.Type(InputOf(SqlDialect.SqlServer, entry, SettingsLevel.None, SqlClient61));

        without.Queries.ShouldBeEmpty();
        var diagnostic = without.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Descriptor.ShouldBe(SqlDiagnostics.TypeNeedsSqlClient);
        diagnostic.Arguments.ShouldBe(["column 'c0'", "vector(3)", "Reference Microsoft.Data.SqlClient"]);
        with.Diagnostics.ShouldBeEmpty();
        with.Queries.ShouldHaveSingleItem()
            .Columns.ShouldNotBeNull()
            .ShouldHaveSingleItem()
            .Text.ShouldBe("global::Microsoft.Data.SqlTypes.SqlVector<float>");
    }

    // vector's C# type is first in SqlClient 6.1, which an older one lacks: the error names both versions, for a
    // column and for a parameter alike.
    [Theory]
    [InlineData(true, "column 'c0'")]
    [InlineData(false, "parameter 'p0'")]
    public void Type_VectorBelowSqlClient61_IsSqlsrc270(bool asColumn, string subject)
    {
        SidecarType[] vector = [TestSidecars.SqlServer("vector(3)", maxLength: 20, precision: 0)];
        var entry = asColumn
            ? Entry(SidecarValues.Engine.SqlServer, columns: vector)
            : Entry(SidecarValues.Engine.SqlServer, parameters: vector);

        var types = QueryTyper.Type(InputOf(SqlDialect.SqlServer, entry, SettingsLevel.None, SqlClient60));

        types.Queries.ShouldBeEmpty();
        var diagnostic = types.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Descriptor.ShouldBe(SqlDiagnostics.TypeNeedsNewerSqlClient);
        diagnostic.Arguments.ShouldBe([subject, "vector(3)", "6.1", "6.0.5"]);
    }

    [Fact]
    public void Type_VectorBelowSqlClient61OfAnUnknownVersion_SaysTheVersionIsUnknown()
    {
        var entry = Entry(
            SidecarValues.Engine.SqlServer,
            columns: [TestSidecars.SqlServer("vector(3)", maxLength: 20, precision: 0)]
        );

        var types = QueryTyper.Type(InputOf(SqlDialect.SqlServer, entry, SettingsLevel.None, MergedSqlClient60));

        types
            .Diagnostics.ShouldHaveSingleItem()
            .Arguments.ShouldBe(["column 'c0'", "vector(3)", "6.1", "of an unknown version"]);
    }

    // The help of each SQL Server type that has no C# type: a spatial type names the packages that read it, and a
    // sidecar edited by hand, or written by a newer tool, gets an entry to write, with sys. before a name that is no
    // key without it or that is the alias of another type, or the help to describe again.  Each type is a column's,
    // but the null type, which only a parameter can have.
    [Fact]
    public void Type_SqlServerGeographyWithNoMapping_GivesTheHelp() =>
        ShouldGiveTheHelp(
            Entry(
                SidecarValues.Engine.SqlServer,
                columns:
                [
                    TestSidecars.SqlServer(
                        "geography",
                        maxLength: -1,
                        precision: 0,
                        userType: new SqlServerUserType("sys", "geography", Assembly)
                    ),
                ]
            ),
            "column 'c0'",
            "geography",
            "Reference NetTopologySuite.IO.SqlServerBytes, with NetTopologySuite 2.5.0 or later, and turn the "
                + "netTopologySuite library on, to read it as "
                + "NetTopologySuite's Geometry in a methods or repository query, or reference the package "
                + "Microsoft.SqlServer.Types and map it with the type override, as "
                + "geography=Microsoft.SqlServer.Types.SqlGeography"
        );

    [Fact]
    public void Type_SqlServerNewTypeWithNoMapping_GivesTheHelp() =>
        ShouldGiveTheHelp(
            Entry(SidecarValues.Engine.SqlServer, columns: [TestSidecars.SqlServer("newtype")]),
            "column 'c0'",
            "newtype",
            "Map it with the type override, as sys.newtype=<a C# type>"
        );

    [Fact]
    public void Type_SqlServerRowversionWithNoMapping_GivesTheHelp() =>
        ShouldGiveTheHelp(
            Entry(
                SidecarValues.Engine.SqlServer,
                columns: [TestSidecars.SqlServer("rowversion", maxLength: 8, precision: 0)]
            ),
            "column 'c0'",
            "rowversion",
            "Map it with the type override, as sys.rowversion=<a C# type>"
        );

    [Fact]
    public void Type_SqlServerNullTypeWithNoMapping_GivesTheHelp() =>
        ShouldGiveTheHelp(
            new SidecarEntry(
                "GetUser",
                default,
                "h",
                DescriberRevisions.SqlServer,
                PackageVersion.Prefix,
                SidecarValues.Engine.SqlServer,
                "app",
                "17.0",
                SidecarResultKind.Rows,
                null,
                SidecarValues.Plan.NotNeeded,
                SidecarValues.TableMatch.NoOrigin,
                TestSidecars.Of(TestSidecars.Parameter(0, "p0", null)),
                TestSidecars.Of(TestSidecars.Column(0, "c0", TestSidecars.SqlServer()))
            ),
            "parameter 'p0'",
            "null",
            "Run 'sqlsource describe'"
        );

    [Fact]
    public void Type_SqlServerEmptyTypeWithNoMapping_GivesTheHelp() =>
        ShouldGiveTheHelp(
            Entry(SidecarValues.Engine.SqlServer, columns: [TestSidecars.SqlServer("")]),
            "column 'c0'",
            "",
            "Run 'sqlsource describe'"
        );

    [Fact]
    public void Type_SqlServerUserTypeWithNoMapping_GivesTheHelp() =>
        ShouldGiveTheHelp(
            Entry(
                SidecarValues.Engine.SqlServer,
                columns:
                [
                    TestSidecars.SqlServer(
                        "Money",
                        maxLength: 8,
                        precision: 0,
                        userType: new SqlServerUserType("dbo", "Money", Assembly)
                    ),
                ]
            ),
            "column 'c0'",
            "Money",
            "Map it with the type override, as dbo.\"Money\"=<a C# type>"
        );

    // The help for a type of a user's schema is its key as it is, whatever the schema is called: a schema named
    // pg_catalog is no system schema of SQL Server's, so the key does not gain sys.
    [Fact]
    public void Type_SqlServerUserTypeInASchemaNamedPgCatalog_GivesItsKeyAsItIs() =>
        ShouldGiveTheHelp(
            Entry(
                SidecarValues.Engine.SqlServer,
                columns:
                [
                    TestSidecars.SqlServer(
                        "Money",
                        maxLength: 8,
                        precision: 0,
                        userType: new SqlServerUserType("pg_catalog", "Money", Assembly)
                    ),
                ]
            ),
            "column 'c0'",
            "Money",
            "Map it with the type override, as pg_catalog.\"Money\"=<a C# type>"
        );

    // A CLR type of sys that is named as a type the map reads without a CLR type, which only a sidecar edited by hand
    // has, is no row of the map, and its bare name is a key that names that type: it is not given sys.
    [Fact]
    public void Type_SqlServerClrTypeOfSysNamedAsAKnownType_GivesItsBareKey() =>
        ShouldGiveTheHelp(
            Entry(
                SidecarValues.Engine.SqlServer,
                columns:
                [
                    TestSidecars.SqlServer(
                        "int",
                        maxLength: 4,
                        precision: 10,
                        userType: new SqlServerUserType("sys", "int", Assembly)
                    ),
                ]
            ),
            "column 'c0'",
            "int",
            "Map it with the type override, as int=<a C# type>"
        );

    // A type override of a SQL Server type named json: the system type and an alias type of it hold JSON, and a CLR
    // type that happens to be named json, which has an assembly, holds none.
    [Theory]
    [InlineData("json", null, null, "json", true)]
    [InlineData("json", "doc", null, "dbo.doc", true)]
    [InlineData("json", "json", Assembly, "dbo.json", false)]
    public void Type_SqlServerTypeNamedJsonWithAnOverride_HoldsJsonUnlessItIsAClrType(
        string name,
        string? userTypeName,
        string? assembly,
        string key,
        bool holdsJson
    )
    {
        var user = userTypeName is null ? null : new SqlServerUserType("dbo", userTypeName, assembly);
        var entry = Entry(
            SidecarValues.Engine.SqlServer,
            columns: [TestSidecars.SqlServer(name, maxLength: -1, precision: 0, userType: user)]
        );

        var types = QueryTyper.Type(InputOf(SqlDialect.SqlServer, entry, SettingsFileLevelOf(key, "MyApp.Email")));

        types.Diagnostics.ShouldBeEmpty();
        var column = types.Queries.ShouldHaveSingleItem().Columns.ShouldNotBeNull().ShouldHaveSingleItem();
        column.Text.ShouldBe(Email);
        column.Database.ShouldNotBeNull().HoldsJson.ShouldBe(holdsJson);
    }

    // An object of a settings file serves both engines: a name both have reaches each engine's own type of that name,
    // and a name one engine alone reads reaches that engine's files alone, so timestamp, which both engines have, is
    // mapped only in the file of the engine whose key it is.
    [Theory]
    [InlineData("int", "long", "long", "long", "byte[]")]
    [InlineData("int4", "long", "long", "int", "byte[]")]
    [InlineData("rowversion", "MyApp.Version", "int", "int", Version)]
    public void Type_SharedNameInASettingsFile_ReachesEachEngine(
        string key,
        string type,
        string postgresInt,
        string sqlServerInt,
        string sqlServerTimestamp
    )
    {
        var level = SettingsFileLevelOf(key, type);
        var postgres = Entry(
            SidecarValues.Engine.Postgres,
            columns:
            [
                TestSidecars.Postgres(),
                TestSidecars.Postgres(name: "timestamp without time zone", internalName: "timestamp"),
            ]
        );
        var sqlServer = Entry(
            SidecarValues.Engine.SqlServer,
            columns: [TestSidecars.SqlServer("int"), TestSidecars.SqlServer("timestamp", maxLength: 8, precision: 0)]
        );

        var postgresTypes = QueryTyper.Type(InputOf(SqlDialect.PostgreSql, postgres, level));
        var sqlServerTypes = QueryTyper.Type(InputOf(SqlDialect.SqlServer, sqlServer, level));

        postgresTypes.Diagnostics.ShouldBeEmpty();
        sqlServerTypes.Diagnostics.ShouldBeEmpty();
        ColumnTexts(postgresTypes).ShouldBe([postgresInt, DateTime]);
        ColumnTexts(sqlServerTypes).ShouldBe([sqlServerInt, sqlServerTimestamp]);
    }

    // A plain part of a user's key matches the type's name in any case, and a quoted part its own case alone.
    [Theory]
    [InlineData("DBO.EMAIL", Email)]
    [InlineData("\"dbo\".\"email\"", "string")]
    public void Type_UserKeyInAnotherCase_Matches(string key, string expected)
    {
        var entry = Entry(SidecarValues.Engine.SqlServer, columns: [EmailType()]);

        var types = QueryTyper.Type(InputOf(SqlDialect.SqlServer, entry, SettingsFileLevelOf(key, "MyApp.Email")));

        types.Diagnostics.ShouldBeEmpty();
        ColumnTexts(types).ShouldBe([expected]);
    }

    // A settings file names itself in a diagnostic about a type it mapped: its path, and the setting it wrote.
    [Fact]
    public void Type_TypeOverrideOfASettingsFile_NamesTheFileInSqlsrc250()
    {
        var entry = Entry(SidecarValues.Engine.Postgres, columns: [TestSidecars.Postgres()]);
        var level = new SettingsLevel
        {
            TypeOverrides = PerEngine.Only<EquatableArray<TypeOverride>?>(
                DatabaseEngine.PostgreSql,
                TestSidecars.Of(
                    new TypeOverride("int4", "MyApp.Missing", SettingPlace.OfSettingsFile("/app/sqlsource.json", 1))
                )
            ),
        };

        var types = QueryTyper.Type(InputOf(SqlDialect.PostgreSql, entry, level));

        var diagnostic = types.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Descriptor.ShouldBe(SqlDiagnostics.MappedTypeNotFound);
        diagnostic.Arguments[3].ShouldBe("the typeOverrides of the settings file /app/sqlsource.json");
    }

    [Fact]
    public void Type_ColumnTypeOfASettingsFile_NamesTheFileInSqlsrc250()
    {
        var origin = new SidecarOrigin("public", "users", "id");
        var entry = TestSidecars.Entry(
            "GetUser",
            columns: [TestSidecars.Column(0, "id", TestSidecars.Postgres(), origin: origin)]
        );
        var level = new SettingsLevel
        {
            ColumnTypes = TestSidecars.Of(
                new ColumnType(
                    "public.users.id",
                    "MyApp.Missing",
                    SettingPlace.OfSettingsFile("/app/sqlsource.json", 1)
                )
            ),
        };

        var types = QueryTyper.Type(InputOf(SqlDialect.PostgreSql, entry, level));

        var diagnostic = types.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Descriptor.ShouldBe(SqlDiagnostics.MappedTypeNotFound);
        diagnostic.Arguments[3].ShouldBe("the columnTypes of the settings file /app/sqlsource.json");
    }

    // An entry of a bare name reaches a type of a user's schema only when the type is an extension's base type, whose
    // bare name is its own wherever the extension was created.  An enum or a composite of such a schema that is named
    // as a type of the map is no more named by the bare key than a type of any other name is.
    [Theory]
    [InlineData(SidecarValues.Kind.Enum, "int4", "int4")]
    [InlineData(SidecarValues.Kind.Enum, "cube", "cube")]
    [InlineData(SidecarValues.Kind.Composite, "cube", "cube")]
    [InlineData(SidecarValues.Kind.Composite, "hstore", "hstore")]
    public void Type_BareKeyOfAKnownName_DoesNotMapANonExtensionTypeOfAUserSchema(
        string kind,
        string internalName,
        string key
    )
    {
        var type = TestSidecars.Postgres(
            name: internalName,
            kind: kind,
            schema: "public",
            internalName: internalName,
            labels: kind == SidecarValues.Kind.Enum ? ["a"] : null
        );

        var types = QueryTyper.Type(
            InputOf(
                SqlDialect.PostgreSql,
                Entry(SidecarValues.Engine.Postgres, columns: [type]),
                SettingsFileLevelOf(key, "long")
            )
        );

        if (kind == SidecarValues.Kind.Enum)
        {
            types.Diagnostics.ShouldBeEmpty();
            ColumnTexts(types).ShouldBe(["string"]);
        }
        else
        {
            types.Queries.ShouldBeEmpty();
            types
                .Diagnostics.ShouldHaveSingleItem()
                .Arguments.ShouldBe([
                    "column 'c0'",
                    internalName,
                    "Map it with the type override, as public." + internalName + "=<a C# type>",
                ]);
        }
    }

    // The control: the base type of an extension is found by its bare name, wherever its schema is.
    [Fact]
    public void Type_BareKeyOfAnExtensionsBaseType_MapsItInAUserSchema()
    {
        var citext = TestSidecars.Postgres(name: "citext", schema: "public", internalName: "citext");

        var types = QueryTyper.Type(
            InputOf(
                SqlDialect.PostgreSql,
                Entry(SidecarValues.Engine.Postgres, columns: [citext]),
                SettingsFileLevelOf("citext", "MyApp.Email")
            )
        );

        types.Diagnostics.ShouldBeEmpty();
        ColumnTexts(types).ShouldBe([Email]);
    }

    // Every library that is on and that the project cannot use is recorded on the query, in the order of the libraries,
    // each with the entry that turned it on.
    [Fact]
    public void Type_EveryLibraryOnWithoutItsAssemblies_IsRecordedOnTheQuery()
    {
        var place = SettingPlace.OfSettingsFile("/app/sqlsource.json", 1);
        var settings = new[]
        {
            new LibrarySetting(SqlLibrary.NodaTime, LibraryState.On, place),
            new LibrarySetting(SqlLibrary.NetTopologySuite, LibraryState.On, place),
            new LibrarySetting(SqlLibrary.Json, LibraryState.On, place),
        };

        var types = QueryTyper.Type(
            InputOf(
                SqlDialect.PostgreSql,
                Entry(SidecarValues.Engine.Postgres, columns: [TestSidecars.Postgres()]),
                new SettingsLevel { LibraryTypes = TestSidecars.Of(settings) }
            )
        );

        types.Diagnostics.ShouldBeEmpty();
        types.Queries.ShouldHaveSingleItem().UnavailableLibraries.ShouldBe(settings);
    }

    // The entry under mssql, with no type override, gives no query and SQLSRC246 with the subject, the type's name and
    // the help.
    private static void ShouldGiveTheHelp(SidecarEntry entry, string subject, string typeName, string help)
    {
        var types = QueryTyper.Type(InputOf(SqlDialect.SqlServer, entry, SettingsLevel.None));

        types.Queries.ShouldBeEmpty();
        var diagnostic = types.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Descriptor.ShouldBe(SqlDiagnostics.TypeHasNoCSharpType);
        diagnostic.Arguments.ShouldBe([subject, typeName, help]);
    }

    private static MySqlType UnsignedInt() => TestSidecars.MySql("int unsigned", unsigned: true);

    // An alias type of dbo over nvarchar(320).
    private static SqlServerType EmailType() =>
        TestSidecars.SqlServer(
            "nvarchar(320)",
            maxLength: 640,
            precision: 0,
            userType: new SqlServerUserType("dbo", "Email", null)
        );

    private static IEnumerable<string> ColumnTexts(FileTypes types) =>
        types.Queries.ShouldHaveSingleItem().Columns.ShouldNotBeNull().Select(type => type.Text);

    // The level of a settings file whose type override has the one member, read by each engine's rules.
    private static SettingsLevel SettingsFileLevelOf(string key, string type)
    {
        var invalid = new List<int>();
        var lists = TypeOverrideGrammar.ReadMembers(
            [new KeyValuePair<string, string>(key, type)],
            SettingPlace.OfSettingsFile("/app/sqlsource.json", 1),
            invalid,
            []
        );
        invalid.ShouldBeEmpty();
        return new SettingsLevel { TypeOverrides = lists.Select(list => (EquatableArray<TypeOverride>?)list) };
    }

    // The entry GetUser, with a parameter p<n> and a column c<n> of each type.
    private static SidecarEntry Entry(string engine, SidecarType[]? parameters = null, SidecarType[]? columns = null) =>
        TestSidecars.Entry(
            "GetUser",
            engine: engine,
            parameters: parameters?.Select((type, at) => TestSidecars.Parameter(at, "p" + at, type)).ToArray(),
            columns: columns?.Select((type, at) => TestSidecars.Column(at, "c" + at, type)).ToArray()
        );

    // The text of GetUser: it has the parameters its entry lists, in its order, as a hand-built entry must.
    private static string SqlOf(SidecarEntry entry) =>
        entry.Parameters.Count == 0
            ? SqlTexts.GetUser
            : "-- name: GetUser\nSELECT " + string.Join(", ", entry.Parameters.Select(p => "@" + p.Name)) + ";\n";

    // The file Users of the dialect with the one query GetUser and its entry, under the file's level, Npgsql 10 and the
    // SqlClient given, SqlClient 6.1 unless it is, and no library, with the switch on for a dialect it holds.  Its text
    // is the sql given, or else SqlOf the entry.
    private static FileTypesInput InputOf(
        SqlDialect dialect,
        SidecarEntry entry,
        SettingsLevel level,
        SqlClientProbe? sqlClient = null,
        string? sql = null
    )
    {
        var file = SqlFileReader.Read(
            new InMemoryAdditionalText(GeneratorHarness.UsersPath, sql ?? SqlOf(entry)),
            GeneratorHarness.UsersNormalizedPath,
            dialect,
            false,
            SqlDescribableDialects.GateOf(dialect),
            TestContext.Current.CancellationToken
        );

        return new FileTypesInput(
            new SidecarCheckResult(file.NormalizedPath, EquatableArray<DiagnosticInfo>.Empty, TestSidecars.Of(entry)),
            file,
            level,
            new ReferencedDrivers(
                new NpgsqlProbe(true, true, true, new Version(10, 0)),
                sqlClient ?? SqlClient61,
                new MySqlConnectorProbe(false)
            ),
            new LibraryProbe(NodaTime: false, NpgsqlNodaTime: false, NodaTimeVersion: null),
            TestSidecars.Of(Found(Email, false), Found(Version, false), Found(Guid, true), Found("long", true))
        );
    }

    private static MappedType Found(string name, bool isValueType) =>
        new(
            name,
            MappedTypeStatus.Found,
            isValueType,
            true,
            EquatableArray<string>.Empty,
            name,
            EquatableArray<string>.Empty,
            null
        );
}
