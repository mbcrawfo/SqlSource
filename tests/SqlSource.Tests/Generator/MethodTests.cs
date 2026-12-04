// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using System;
using System.Collections.Generic;
using Shouldly;
using SqlSource.Snapshot;
using SqlSource.Testing.Generator;
using SqlSource.Testing.Snapshot;
using Xunit;
using static SqlSource.Testing.Generator.ModelRuns;
using OutputKind = SqlSource.Settings.OutputKind;

namespace SqlSource.Tests.Generator;

// The method of each query whose output is Methods: where it goes, how it is named, and which models it reads and
// binds.  Each run is at Methods under postgres on Npgsql 10 unless it says otherwise, with an entry written for each
// query's current hash, and every method must compile without a warning.
public sealed class MethodTests
{
    private static readonly SqlFile Users = new(
        GeneratorHarness.UsersPath,
        "-- name: GetUser\nSELECT id, name FROM users WHERE id = @id;\n"
    );

    private static readonly SidecarEntry[] UsersEntries = EntriesOf(Users);

    // A list's method sends a parameter for each value, named after the list; the golden corpus holds the whole method.
    [Fact]
    public void Run_QueryWithAList_GetsAMethodThatSendsEachValue()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: FindIds\nSELECT id FROM users WHERE id IN @ids;\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "FindIds", [Parameter("ids")], [Column("id")])]);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain(" FindIds(\n");
        run.Sources[MethodRuns.MethodsFile].ShouldContain("parameter.ParameterName = \"ids_\" + index.ToString(");
        run.Sources["App.FindIdsParams-Model.g.cs"].ShouldContain("IEnumerable<int> Ids");
    }

    // A variable the query declares is no parameter, but SQL Server refuses a parameter of its name, so a list's
    // values are never sent by it.
    [Fact]
    public void RunSqlServer_ListBesideADeclaredVariableOfItsFirstValuesName_TakesAnotherPrefix()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: FindIds\nDECLARE @ids_0 int = 5;\nSELECT id FROM dbo.users WHERE id IN @ids OR id = @ids_0;\n"
        );

        var run = MethodRuns.RunSqlServer(
            file,
            [
                MethodRuns.SqlServerEntry(
                    file,
                    "FindIds",
                    [TestSidecars.Parameter(0, "ids", TestSidecars.SqlServer(), false)],
                    [TestSidecars.Column(0, "id", TestSidecars.SqlServer())]
                ),
            ]
        );

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain("parameter.ParameterName = \"ids__\" + index.ToString(");
        run.Sources[MethodRuns.MethodsFile].ShouldNotContain("\"ids_\" + index");
    }

    [Fact]
    public void Run_MethodsQuery_IsAnExtensionMethodOfTheTypesExtensionClass()
    {
        var run = MethodRuns.Run(Users, UsersEntries);

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(
            "    /// The query methods of <c>App.Sample</c>, which extend the connection they run on.\n"
                + "    /// </summary>\n"
                + "    internal static partial class SampleExtensions\n",
            Case.Sensitive
        );
        methods.ShouldContain(
            "        internal static async global::System.Threading.Tasks.Task<global::App.GetUserDto[]> GetUser(\n"
                + "            this global::System.Data.Common.DbConnection connection,\n",
            Case.Sensitive
        );
    }

    // The method takes the place of the query's constant, so the two never clash on the type.
    [Theory]
    [InlineData("Public", "public static")]
    [InlineData("Internal", "internal static")]
    [InlineData("Private", "private static")]
    public void Run_EachTypePlacement_PutsTheMethodOnTheType(string placement, string modifiers)
    {
        var users = UsersWith("-- member-location: class\n-- visibility: " + placement + "\n");
        var run = MethodRuns.Run(users, EntriesOf(users));

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldStartWith(GeneratedFile.Header + "\nnamespace App\n{\n    partial class Sample\n    {\n");
        methods.ShouldContain(
            "        "
                + modifiers
                + " async global::System.Threading.Tasks.Task<global::App.GetUserDto[]> GetUser(\n"
                + "            global::System.Data.Common.DbConnection connection,\n"
        );
        methods.ShouldNotContain("SampleExtensions");
        run.Sources[GeneratorHarness.SampleFile].ShouldNotContain("GetUser");
    }

    // A nested class that no query of the type uses is not written, so a method on the type may have its name.
    [Fact]
    public void Run_MethodNamedLikeTheNestedClassOfNoQuery_Compiles()
    {
        var users = UsersWith(
            "-- generator: async-method-suffix\n-- member-location: class\n-- visibility: public\n"
                + "-- nested-class: GetUserAsync\n"
        );

        var run = MethodRuns.Run(users, EntriesOf(users));

        run.ShouldBeClean();
        run.Sources[GeneratorHarness.SampleFile].ShouldNotContain("class GetUserAsync");
        run.Sources[MethodRuns.MethodsFile].ShouldContain(" GetUserAsync(\n");
    }

    // A query at sql in a file that SQLSRC008 leaves out fills no nested class, so the method still may have its name.
    [Fact]
    public void Run_MethodNamedLikeTheNestedClassBesideAFileLeftOut_Compiles()
    {
        var users = UsersWith("-- generator: async-method-suffix\n-- member-location: class\n-- visibility: public\n");
        var other = new SqlFile(
            GeneratorHarness.PathOf("Zed.sql"),
            "-- nested-class: GetUserAsync\n\n-- name: GetUser\n-- output: sql\nSELECT 2;\n"
        );

        var run = MethodRuns.Run(MethodRuns.Source, users, Sidecars.Of(users, EntriesOf(users)), other);

        run.Problems().ShouldHaveSingleItem().ShouldStartWith("SQLSRC008 /app/Repo/Zed.sql(");
        run.Sources[GeneratorHarness.SampleFile].ShouldNotContain("class GetUserAsync");
        run.Sources[GeneratorHarness.SampleFile].ShouldNotContain("SELECT 2;");
        run.Sources[MethodRuns.MethodsFile].ShouldContain(" GetUserAsync(\n");
    }

    // A methods query has no member in the nested class, so it may have the nested class's name: its method goes into
    // the extension class, alone, beside another methods query, or beside a query at sql whose constant the nested
    // class holds.
    [Theory]
    [InlineData("")]
    [InlineData("-- name: GetUser\nSELECT id FROM users;\n")]
    [InlineData("-- name: GetName\n-- output: sql\nSELECT name FROM users;\n")]
    public void Run_MethodsQueryNamedLikeTheNestedClass_IsAMethodOfTheExtensionClass(string other)
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, "-- name: Sql\nSELECT id FROM users;\n" + other);
        var entries = new List<SidecarEntry> { Entry(file, "Sql", [], [Column("id")]) };
        if (other.Contains("GetUser", StringComparison.Ordinal))
        {
            entries.Add(Entry(file, "GetUser", [], [Column("id")]));
        }

        var run = MethodRuns.Run(file, [.. entries]);

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain("    internal static partial class SampleExtensions\n");
        methods.ShouldContain("Task<global::App.SqlDto[]> Sql(\n");
        if (other.Contains("GetUser", StringComparison.Ordinal))
        {
            methods.ShouldContain("Task<global::App.GetUserDto[]> GetUser(\n");
        }

        if (other.Contains("GetName", StringComparison.Ordinal))
        {
            run.Sources[GeneratorHarness.SampleFile]
                .ShouldContain("public const string GetName = \"SELECT name FROM users;\";");
        }
    }

    // A methods query whose method goes into the extension class has no member on the type, so it may have the
    // type's name, beside a query at sql whose constant is on the type.
    [Fact]
    public void Run_MethodsQueryNamedLikeTheTypeInTheExtensionClass_IsAMethodOfTheExtensionClass()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: Sample\nSELECT id FROM users;\n"
                + "-- name: GetName\n-- output: sql\n-- member-location: class\nSELECT name FROM users;\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "Sample", [], [Column("id")])]);

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain("    internal static partial class SampleExtensions\n");
        methods.ShouldContain("Task<global::App.SampleDto[]> Sample(\n");
        run.Sources[GeneratorHarness.SampleFile]
            .ShouldContain("        public const string GetName = \"SELECT name FROM users;\";\n");
    }

    // A query at sql still has a constant in the nested class, so it cannot have its name, and its file, the Methods
    // query of it too, is left out.
    [Fact]
    public void Run_SqlQueryNamedLikeTheNestedClass_IsSqlsrc009()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: Sql\n-- output: sql\nSELECT 1;\n-- name: GetUser\nSELECT id FROM users;\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "GetUser", [], [Column("id")])]);

        run.Problems()
            .ShouldBe([
                "SQLSRC009 /app/Repo/Users.sql(1,10)-(1,13): A query of 'Sample' cannot be named 'Sql', because its "
                    + "member would have the name of the type that contains it",
            ]);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    // One file of a query at each output, by its marker, under the run's member location class, so the constants are
    // public members of the public type and the method is a public static method of the type in the methods file.
    [Fact]
    public void Run_MixedType_HasConstantsMethodsAndModels()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetName\n-- output: sql\nSELECT name FROM users WHERE id = @id;\n"
                + "-- name: GetEmail\n-- output: models\nSELECT email FROM users WHERE id = @id;\n"
                + "-- name: GetUser\n-- output: methods\nSELECT id, name FROM users WHERE id = @id;\n"
        );

        var run = GeneratorHarness.Run(
            OutputKind.Sql,
            [new SourceFile(GeneratorHarness.SourcePath, MethodRuns.Source)],
            [
                file,
                Sidecars.Of(
                    file,
                    Entry(file, "GetEmail", [Parameter("id")], [Column("email", Text, nullable: true)]),
                    Entry(file, "GetUser", [Parameter("id")], [Column("id"), Column("name", Text, nullable: true)])
                ),
            ],
            references: [NpgsqlReferences.Npgsql10],
            dialect: "postgres"
        );

        run.ShouldBeClean();
        var type = run.Sources[GeneratorHarness.SampleFile];
        type.ShouldContain("public const string GetName = \"SELECT name FROM users WHERE id = @id;\";\n");
        type.ShouldContain("public const string GetEmail = \"SELECT email FROM users WHERE id = @id;\";\n");
        type.ShouldNotContain("GetUser");
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldStartWith(GeneratedFile.Header + "\nnamespace App\n{\n    partial class Sample\n    {\n");
        methods.ShouldContain(
            "        public static async global::System.Threading.Tasks.Task<global::App.GetUserDto[]> GetUser(\n"
        );
        methods.ShouldNotContain("GetName");
        methods.ShouldNotContain("GetEmail");
        ModelFiles(run)
            .ShouldBe([
                "App.GetEmailDto-Model.g.cs",
                "App.GetEmailParams-Model.g.cs",
                GetUserDtoFile,
                "App.GetUserParams-Model.g.cs",
            ]);
    }

    [Fact]
    public void Run_InternalType_GivesAnInternalExtensionClass()
    {
        var source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                internal partial class Sample;
            }
            """;

        var run = MethodRuns.Run(Users, UsersEntries, source);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain("    internal static partial class SampleExtensions\n");
    }

    // One top-level class for each type, named by the type's own name, internal as its methods are by default.
    [Fact]
    public void Run_NestedAndGenericTypes_GiveOneTopLevelExtensionClassEach()
    {
        var source = """
            using SqlSource;

            namespace App
            {
                public partial class Outer
                {
                    [SqlSourceGenerate(Source = "Users.sql")]
                    public partial class Inner;

                    [SqlSourceGenerate(Source = "Orders.sql")]
                    private partial class Hidden;
                }

                [SqlSourceGenerate(Source = "Lines.sql")]
                public partial class Repository<T>;
            }
            """;
        var orders = new SqlFile(GeneratorHarness.PathOf("Orders.sql"), "-- name: GetOrder\nSELECT id FROM orders;\n");
        var lines = new SqlFile(GeneratorHarness.PathOf("Lines.sql"), "-- name: GetLine\nSELECT id FROM lines;\n");

        var run = GeneratorHarness.Run(
            OutputKind.Methods,
            [new SourceFile(GeneratorHarness.SourcePath, source)],
            [
                Users,
                Sidecars.Of(Users, UsersEntries),
                orders,
                Sidecars.Of(orders, Entry(orders, "GetOrder", [], [Column("id")])),
                lines,
                Sidecars.Of(lines, Entry(lines, "GetLine", [], [Column("id")])),
            ],
            references: [NpgsqlReferences.Npgsql10],
            dialect: "postgres"
        );

        run.ShouldBeClean();
        run.Sources["App.Outer.Inner-Methods.g.cs"]
            .ShouldStartWith(
                GeneratedFile.ModelHeader
                    + "\nnamespace App\n{\n    /// <summary>\n"
                    + "    /// The query methods of <c>App.Outer.Inner</c>, which extend the connection they run on.\n"
                    + "    /// </summary>\n    internal static partial class InnerExtensions\n    {\n"
            );
        run.Sources["App.Outer.Hidden-Methods.g.cs"]
            .ShouldContain("    internal static partial class HiddenExtensions\n");
        run.Sources["App.Repository-1-Methods.g.cs"]
            .ShouldContain(
                "    /// The query methods of <c>App.Repository&lt;T&gt;</c>, which extend the connection they run "
                    + "on.\n"
                    + "    /// </summary>\n    internal static partial class RepositoryExtensions\n"
            );
    }

    [Fact]
    public void Run_AsyncMethodSuffix_NamesTheMethodWithAsync()
    {
        var users = UsersWith("-- generator: async-method-suffix\n");

        var run = MethodRuns.Run(users, EntriesOf(users));

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain(" GetUserAsync(\n");
        run.Sources[MethodRuns.MethodsFile].ShouldNotContain(" GetUser(\n");
    }

    // Under sort-output a record's properties are in the order of their names, and its constructor takes each column
    // in that order: two columns of one type out of that order would compile in either order.
    [Fact]
    public void Run_SortedRecordOutput_PassesEachColumnToItsProperty()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- generator: sort-output\n\n-- name: GetUser\nSELECT zeta, alpha FROM users;\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "GetUser", [], [Column("zeta"), Column("alpha")])]);

        run.ShouldBeClean();
        run.Sources[GetUserDtoFile].ShouldContain("record GetUserDto(int Alpha, int Zeta);");
        run.Sources[MethodRuns.MethodsFile]
            .ShouldContain(
                "rows.Add(new global::App.GetUserDto(reader.GetFieldValue<int>(1), reader.GetFieldValue<int>(0)));\n"
            );
    }

    // A class is set by an object initializer, which names each property, so sort-output leaves it in column order.
    [Fact]
    public void Run_SortedClassOutput_SetsEachPropertyByItsName()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- generator: sort-output\n-- output-model-type: class\n\n"
                + "-- name: GetUser\nSELECT zeta, alpha FROM users;\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "GetUser", [], [Column("zeta"), Column("alpha")])]);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile]
            .ShouldContain(
                "rows.Add(new global::App.GetUserDto { Zeta = reader.GetFieldValue<int>(0), "
                    + "Alpha = reader.GetFieldValue<int>(1) });\n"
            );
    }

    // The method checks each token unless the query says token-validation=off.
    [Theory]
    [InlineData("", true)]
    [InlineData("-- generator: token-validation=off\n", false)]
    public void Run_TokenQuery_ChecksItsTokenUnlessTokenValidationOff(string marker, bool checks)
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: ListFrom\n" + marker + "-- token: {{table:users}}\nSELECT id FROM {{table}};\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "ListFrom", [], [Column("id")])]);

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(" ListFrom(\n");
        methods.Contains("ThrowIfNullOrWhiteSpace(", StringComparison.Ordinal).ShouldBe(checks);
    }

    // The method's SQL keeps the query's comments under keep-comments, and has none without it.
    [Theory]
    [InlineData("", "SELECT id\\nFROM users;")]
    [InlineData("-- generator: keep-comments\n", "SELECT id -- the key\\nFROM users;")]
    public void Run_QueryWithAComment_KeepsItUnderKeepComments(string marker, string sql)
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetUser\n" + marker + "SELECT id -- the key\nFROM users;\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "GetUser", [], [Column("id")])]);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain("const string sql = \"" + sql + "\";\n");
    }

    [Fact]
    public void Run_SharedModelAndTableModel_AreReadAndBoundByTheirNames()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetA\n-- input-model: ById\n-- output-model: Row\nSELECT id FROM a WHERE id = @id;\n"
                + "-- name: GetB\n-- input-model: ById\n-- output-model: Row\nSELECT id FROM b WHERE id = @id;\n"
                + "-- name: GetUser\nSELECT id FROM users;\n"
        );

        var run = MethodRuns.Run(
            file,
            [
                Entry(file, "GetA", [Parameter("id")], [Column("id")]),
                Entry(file, "GetB", [Parameter("id")], [Column("id")]),
                Entry(file, "GetUser", [], [Column("id")], new SidecarTable("public", "users")),
            ]
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain("Task<global::App.Row[]> GetA(\n");
        methods.ShouldContain("Task<global::App.Row[]> GetB(\n");
        methods.ShouldContain("            global::App.ById parameters,\n");
        methods.ShouldContain("rows.Add(new global::App.Row(reader.GetFieldValue<int>(0)));\n");
        methods.ShouldContain("Task<global::App.UsersDto[]> GetUser(\n");
        methods.ShouldContain("rows.Add(new global::App.UsersDto(reader.GetFieldValue<int>(0)));\n");
    }

    // The method names the model from global::, whatever its namespace.
    [Theory]
    [InlineData("", "global::GetUserDto")]
    [InlineData("namespace @class.Rows;\n\n", "global::@class.Rows.GetUserDto")]
    public void Run_ModelInTheGlobalNamespaceOrUnderAnEscapedKeyword_Compiles(string namespaceLine, string model)
    {
        var source =
            "using SqlSource;\n\n"
            + namespaceLine
            + "[SqlSourceGenerate(Source = \".\")]\npublic partial class Sample;\n";

        var run = MethodRuns.Run(Users, UsersEntries, source);

        run.ShouldBeClean();
        run.Sources.Values.ShouldContain(text => text.Contains("Task<" + model + "[]> GetUser(\n"));
    }

    [Fact]
    public void Run_TypeOverride_ReadsAndBindsTheOverridesType()
    {
        var run = MethodRuns.Run(
            Users,
            UsersEntries,
            settings: /*lang=json,strict*/
            """{"typeOverrides": {"int4": "long"}}"""
        );

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain("reader.GetFieldValue<long>(0)");
        run.Sources["App.GetUserParams-Model.g.cs"].ShouldContain("(long Id)");
    }

    // A PostgreSQL parameter is a parameter of Npgsql of the type of the value bound, by the canonical name of the type
    // the entry describes it by: the database's type for a converted one, and an IList of its element for an array,
    // which its property holds as any sequence.
    [Theory]
    [InlineData("base", "int", "pg_catalog.int4")]
    [InlineData("array", "global::System.Collections.Generic.IList<int>", "pg_catalog._int4")]
    [InlineData("enum", "string", "public.mood")]
    [InlineData("domain", "string", "public.email")]
    [InlineData("range", "global::NpgsqlTypes.NpgsqlRange<int>", "pg_catalog.int4range")]
    [InlineData("multirange", "global::NpgsqlTypes.NpgsqlRange<int>[]", "pg_catalog.int4multirange")]
    [InlineData("converted", "long", "pg_catalog.int8")]
    public void Run_ParameterOfEachKind_BindsItsCanonicalName(string kind, string bound, string dataTypeName)
    {
        var type = Array.Find(MethodRuns.ParameterKinds, row => row.Kind == kind).Type;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            MethodRuns.KindsOverride + "-- name: CountUsers\nSELECT count(*) AS n FROM users WHERE x = @p;\n"
        );

        var run = MethodRuns.Run(
            file,
            [Entry(file, "CountUsers", [Parameter("p", type, nullable: false)], [Column("n")])],
            MethodRuns.KindsSource
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(" var parameter = new global::Npgsql.NpgsqlParameter<" + bound + ">();\n");
        methods.ShouldContain(" parameter.DataTypeName = \"" + dataTypeName + "\";\n");
    }

    [Fact]
    public void Run_ModelsOutput_GivesNoMethod()
    {
        var users = UsersWith("-- output: models\n");

        var run = MethodRuns.Run(users, EntriesOf(users));

        run.ShouldBeClean();
        run.Sources.Keys.ShouldContain(GetUserDtoFile);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    [Fact]
    public void Run_QueryWithoutAUsableEntry_GivesNoMethod()
    {
        var stale = Users with { Text = "-- name: GetUser\nSELECT id, name FROM users WHERE id = @id AND 1 = 1;\n" };

        var run = GeneratorHarness.Run(
            OutputKind.Methods,
            [new SourceFile(GeneratorHarness.SourcePath, Source)],
            [stale, Sidecars.Of(stale, UsersEntries)],
            references: [NpgsqlReferences.Npgsql10],
            dialect: "postgres"
        );

        run.Diagnostics.ShouldHaveSingleItem().ShouldStartWith("SQLSRC244 ");
        run.CompilationErrors.ShouldBeEmpty();
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    // Npgsql throws on a NULL of every type but object, which it gives DBNull.Value for, so a not-null column read as
    // object is refused when it is DBNull.
    [Fact]
    public void RunPostgres_NotNullColumnReadAsObject_ChecksDbNull()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetNote\n-- column: note -> object\nSELECT note FROM users;\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "GetNote", [], [Column("note", Text)])]);

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain("var value0 = reader.GetFieldValue<object>(0);\n");
        methods.ShouldContain("if (value0 is global::System.DBNull)\n");
    }

    // Npgsql gives no SqlNull, so a column read as an INullable type has no check.
    [Fact]
    public void RunPostgres_NotNullColumnReadAsSqlString_HasNoCheck()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetNote\n-- column: note -> System.Data.SqlTypes.SqlString\nSELECT note FROM users;\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "GetNote", [], [Column("note", Text)])]);

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldNotContain("var value0");
        methods.ShouldNotContain(".IsNull");
    }

    // A type that the type override chooses, by a marker or a settings file, is checked as one a column marker chooses:
    // SqlClient gives SqlString.Null for a NULL read as SqlString, and DBNull.Value for one read as object or as an
    // interface that DBNull implements; Npgsql gives DBNull.Value too for a type that DBNull converts to.
    [Theory]
    [InlineData(
        "-- type-override: nvarchar=System.Data.SqlTypes.SqlString\n",
        null,
        "nvarchar",
        "if (value0.IsNull)\n"
    )]
    [InlineData(
        "",
        /*lang=json,strict*/
        """{"typeOverrides": {"nvarchar": "System.Data.SqlTypes.SqlString"}}""",
        "nvarchar",
        "if (value0.IsNull)\n"
    )]
    [InlineData(
        "-- type-override: sql_variant=System.Object\n",
        null,
        "sql_variant",
        "if (value0 is global::System.DBNull)\n"
    )]
    [InlineData(
        "-- type-override: sql_variant=System.IConvertible\n",
        null,
        "sql_variant",
        "if (value0 is global::System.DBNull)\n"
    )]
    public void RunSqlServer_NotNullColumnOfATypeOverride_ChecksTheDriversNull(
        string header,
        string? settings,
        string type,
        string check
    )
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, header + "-- name: GetLabel\nSELECT label FROM users;\n");
        var column =
            type == "nvarchar" ? TestSidecars.SqlServer("nvarchar", 200) : TestSidecars.SqlServer(type, 8016, 0);

        var run = MethodRuns.RunSqlServer(
            file,
            [MethodRuns.SqlServerEntry(file, "GetLabel", [], [TestSidecars.Column(0, "label", column)])],
            settings: settings
        );

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain(check);
    }

    // A type that implements INullable.IsNull only explicitly has no IsNull of its own, so the check reads it through
    // the interface, and the method compiles; SqlString keeps its own IsNull.
    [Theory]
    [InlineData("App.ExplicitFlag", "if (((global::System.Data.SqlTypes.INullable)value0).IsNull)\n")]
    [InlineData("App.ExplicitBox", "if (((global::System.Data.SqlTypes.INullable)value0).IsNull)\n")]
    [InlineData("App.HidesWithInt", "if (((global::System.Data.SqlTypes.INullable)value0).IsNull)\n")]
    [InlineData("System.Data.SqlTypes.SqlString", "if (value0.IsNull)\n")]
    public void RunSqlServer_NotNullColumnOfAnINullableType_ReadsIsNullAsTheTypeAllows(string type, string check)
    {
        const string Types = """

            namespace App
            {
                public struct ExplicitFlag : System.Data.SqlTypes.INullable
                {
                    bool System.Data.SqlTypes.INullable.IsNull => false;
                }

                public sealed class ExplicitBox : System.Data.SqlTypes.INullable
                {
                    bool System.Data.SqlTypes.INullable.IsNull => false;
                }

                public class PlainFlag : System.Data.SqlTypes.INullable
                {
                    public bool IsNull => false;
                }

                public sealed class HidesWithInt : PlainFlag
                {
                    public new int IsNull => 0;
                }
            }
            """;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetLabel\n-- column: label -> " + type + "\nSELECT label FROM users;\n"
        );

        var run = MethodRuns.RunSqlServer(
            file,
            [
                MethodRuns.SqlServerEntry(
                    file,
                    "GetLabel",
                    [],
                    [TestSidecars.Column(0, "label", TestSidecars.SqlServer("nvarchar", 200))]
                ),
            ],
            source: MethodRuns.Source + Types
        );

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain(check);
    }

    [Fact]
    public void RunPostgres_NotNullColumnOfATypeOverrideToAnInterfaceOfDbNull_ChecksDbNull()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: text=System.IConvertible\n-- name: GetNote\nSELECT note FROM users;\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "GetNote", [], [Column("note", Text)])]);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain("if (value0 is global::System.DBNull)\n");
    }

    // Users with these markers in its file header, before a blank line.
    private static SqlFile UsersWith(string header) => Users with { Text = header + "\n" + Users.Text };

    // The entry of GetUser of Users, or of Users with markers, written for that file's hash.
    private static SidecarEntry[] EntriesOf(SqlFile file) =>
        [
            Entry(
                file,
                "GetUser",
                [Parameter("id", Int4 with { BindName = "integer" })],
                [Column("id"), Column("name", Text, nullable: true)]
            ),
        ];
}
