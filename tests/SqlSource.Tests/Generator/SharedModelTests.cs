// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Shouldly;
using SqlSource.Generation;
using SqlSource.Generation.Models;
using SqlSource.Settings;
using SqlSource.Snapshot;
using SqlSource.Testing.Generator;
using Xunit;
using static SqlSource.Testing.Generator.ModelRuns;

namespace SqlSource.Tests.Generator;

// The models that two queries or two types share by their full name, the differences that keep them apart
// (SQLSRC257), the names that cannot be used (SQLSRC258), a property named as its model (SQLSRC256) and a type that is
// not public in a public model (SQLSRC251).  Each run is at Models, unless it says otherwise, under postgres on Npgsql
// 10, with an entry written for each query's current hash.
public sealed class SharedModelTests
{
    private const string APath = "/app/Repo/A.sql";

    private const string BPath = "/app/Repo/B.sql";

    // The name of GetUser in Users, of GetA in A and of GetB in B.
    private const string GetUserName = $"{GeneratorHarness.UsersPath}(1,10)-(1,17)";

    private const string GetAName = "/app/Repo/A.sql(1,10)-(1,14)";

    private const string GetBName = "/app/Repo/B.sql(1,10)-(1,14)";

    private const string TheProjectFilePlace =
        "the typeOverrides of the settings file " + GeneratorHarness.ProjectSettingsPath;

    private const string Help257 = "  Give one of the two queries another model name, or make the two the same.";

    private const string Help258 = "  Give the query another model name, or set another model namespace.";

    private static readonly SqlFile Users = new(
        GeneratorHarness.UsersPath,
        "-- name: GetUser\nSELECT id FROM users WHERE id = @id;\n"
    );

    // The query of Users without its parameter, which reads every user, for the tests of a query that has none.
    private static readonly SqlFile AllUsers = new(
        GeneratorHarness.UsersPath,
        "-- name: GetUser\nSELECT id FROM users;\n"
    );

    // ListEvents at Methods by its file's header, in A, and at the run's Models, in B.
    private static readonly SqlFile MethodsEvents = new(
        APath,
        "-- output: methods\n\n-- name: ListEvents\nSELECT at FROM events;\n"
    );

    private static readonly SqlFile ModelsEvents = new(BPath, "-- name: ListEvents\nSELECT at FROM events;\n");

    // A type that claims MethodsEvents and a type that claims ModelsEvents, in one namespace.
    private const string TwoOutputsSource = """
        using SqlSource;

        namespace App
        {
            [SqlSourceGenerate(Source = "A.sql")]
            public partial class Repo;

            [SqlSourceGenerate(Source = "B.sql")]
            public partial class Dtos;
        }
        """;

    // The name of ListEvents in ModelsEvents.
    private const string ModelsEventsName = "/app/Repo/B.sql(1,10)-(1,20)";

    // Npgsql, NodaTime and the plugin, which turn the library on by default.
    private static readonly MetadataReference[] WithThePlugin =
    [
        NpgsqlReferences.Npgsql10,
        LibraryReferences.NodaTime("3.3.7"),
        LibraryReferences.NpgsqlNodaTime("10.0.3"),
    ];

    private static readonly PostgresType Timestamptz = Catalog("timestamptz") with
    {
        Name = "timestamp with time zone",
    };

    // MethodsEvents and ModelsEvents, each with its sidecar.
    private static SqlFile[] TwoOutputsFiles =>
        [
            MethodsEvents,
            Sidecars.Of(MethodsEvents, EntryOf(MethodsEvents, "ListEvents")),
            ModelsEvents,
            Sidecars.Of(ModelsEvents, EntryOf(ModelsEvents, "ListEvents")),
        ];

    // The query of the name, whose one column, at, is a timestamptz read from public.events.at.
    private static SidecarEntry EntryOf(SqlFile file, string name) =>
        Entry(file, name, [], [Column("at", Timestamptz, origin: new SidecarOrigin("public", "events", "at"))]);

    [Fact]
    public void Run_TwoQueriesOfOneModelName_ShareOneModel()
    {
        var (a, b) = OfOneName("", "");

        var run = Run(Source, [a, Sidecar(a, "GetA", [Column("id")]), b, Sidecar(b, "GetB", [Column("id")])]);

        run.ShouldBeClean();
        ModelFiles(run).ShouldBe(["App.UserRow-Model.g.cs"]);
        run.Sources["App.UserRow-Model.g.cs"]
            .ShouldContain(
                "    /// A row of the queries <c>GetA</c> from <c>A.sql</c> and <c>GetB</c> from <c>B.sql</c>.\n"
            );
    }

    // The first query's summary and its columns' documentation, although the second's column comes from elsewhere.
    [Fact]
    public void Run_SharedModel_IsDocumentedByTheFirstQuery()
    {
        var (a, b) = OfOneName("-- summary: Loads a user.\n", "-- summary: Loads an account.\n");

        var run = Run(
            Source,
            [
                a,
                Sidecar(a, "GetA", [Column("id", origin: new SidecarOrigin("public", "users", "id"))]),
                b,
                Sidecar(b, "GetB", [Column("id", origin: new SidecarOrigin("public", "accounts", "id"))]),
            ]
        );

        run.ShouldBeClean();
        run.Sources["App.UserRow-Model.g.cs"]
            .ShouldBe(
                $$"""
                {{GeneratedFile.ModelHeader}}
                namespace App
                {
                    /// <summary>
                    /// Loads a user.
                    /// A row of the queries <c>GetA</c> from <c>A.sql</c> and <c>GetB</c> from <c>B.sql</c>.
                    /// </summary>
                    /// <param name="Id">The column <c>id</c>, <c>integer</c>, from <c>public.users.id</c>.</param>
                    public sealed record UserRow(int Id);
                }

                """
            );
    }

    // The first difference is reported at the later query's marker, and the model is the first query's alone, named
    // after it alone.
    [Fact]
    public void Run_ModelsOfOneNameThatDifferInKind_AreSqlsrc257AtTheLaterMarker() =>
        ShouldBeSqlsrc257AtTheLaterMarker(
            "",
            "-- output-model-type: class\n",
            [Column("id")],
            [Column("id")],
            "it is a 'class' here and a 'sealed record' there"
        );

    [Fact]
    public void Run_ModelsOfOneNameOfWhichTheLaterIsSorted_AreSqlsrc257AtTheLaterMarker() =>
        ShouldBeSqlsrc257AtTheLaterMarker(
            "",
            "-- generator: sort-output\n",
            [Column("id")],
            [Column("id")],
            "its properties are sorted here and not there"
        );

    [Fact]
    public void Run_ModelsOfOneNameOfWhichTheEarlierIsSorted_AreSqlsrc257AtTheLaterMarker() =>
        ShouldBeSqlsrc257AtTheLaterMarker(
            "-- generator: sort-output\n",
            "",
            [Column("id")],
            [Column("id")],
            "its properties are sorted there and not here"
        );

    [Fact]
    public void Run_ModelsOfOneNameOfWhichTheLaterHasMoreProperties_AreSqlsrc257AtTheLaterMarker() =>
        ShouldBeSqlsrc257AtTheLaterMarker(
            "",
            "",
            [Column("id")],
            [Column("id"), Column("name")],
            "it has 2 properties here and 1 there"
        );

    [Fact]
    public void Run_ModelsOfOneNameOfWhichTheLaterHasFewerProperties_AreSqlsrc257AtTheLaterMarker() =>
        ShouldBeSqlsrc257AtTheLaterMarker(
            "",
            "",
            [Column("id"), Column("name")],
            [Column("id")],
            "it has 1 property here and 2 there"
        );

    [Fact]
    public void Run_ModelsOfOneNameThatDifferInAPropertysName_AreSqlsrc257AtTheLaterMarker() =>
        ShouldBeSqlsrc257AtTheLaterMarker(
            "",
            "",
            [Column("id")],
            [Column("name")],
            "its property 1 is 'Name' here and 'Id' there"
        );

    [Fact]
    public void Run_ModelsOfOneNameThatDifferInAPropertysType_AreSqlsrc257AtTheLaterMarker() =>
        ShouldBeSqlsrc257AtTheLaterMarker(
            "",
            "",
            [Column("id")],
            [Column("id", Text)],
            "the property 'Id' is 'string' here and 'int' there"
        );

    [Fact]
    public void Run_ModelsOfOneNameOfWhichTheLaterIsNullable_AreSqlsrc257AtTheLaterMarker() =>
        ShouldBeSqlsrc257AtTheLaterMarker(
            "",
            "",
            [Column("id")],
            [Column("id", nullable: true)],
            "the property 'Id' is nullable here and not there"
        );

    [Fact]
    public void Run_ModelsOfOneNameOfWhichTheEarlierIsNullable_AreSqlsrc257AtTheLaterMarker() =>
        ShouldBeSqlsrc257AtTheLaterMarker(
            "",
            "",
            [Column("id", nullable: true)],
            [Column("id")],
            "the property 'Id' is nullable there and not here"
        );

    // A -- column: marker gives one query's column another C# type, so the two models differ in that property's type.
    [Fact]
    public void Run_TwoQueriesWithOneColumnTypedByAMarker_IsSqlsrc257() =>
        ShouldBeSqlsrc257AtTheLaterMarker(
            "",
            "-- column: id -> long\n",
            [Column("id")],
            [Column("id")],
            "the property 'Id' is 'long' here and 'int' there"
        );

    // GetB has no marker, so its own name is where the error is.
    [Fact]
    public void Run_LaterQueryWithoutAMarker_IsSqlsrc257AtItsName()
    {
        var a = new SqlFile(APath, "-- name: GetA\n-- output-model: GetBDto\nSELECT 1;\n");
        var b = new SqlFile(BPath, "-- name: GetB\nSELECT 2;\n");

        var run = Run(Source, [a, Sidecar(a, "GetA", [Column("id")]), b, Sidecar(b, "GetB", [Column("name")])]);

        run.Problems()
            .ShouldBe([
                $"SQLSRC257 {GetBName}: The output model 'App.GetBDto' of the query 'GetB' is not the same as the "
                    + $"output "
                    + "model of that name of the query 'GetA' in A.sql: its property 1 is 'Name' here and 'Id' "
                    + $"there.{Help257}",
            ]);
        ModelFiles(run).ShouldBe(["App.GetBDto-Model.g.cs"]);
        run.Sources["App.GetBDto-Model.g.cs"].ShouldContain("record GetBDto(int Id);");
    }

    [Fact]
    public void Run_InputAndOutputModelOfOneName_AreSqlsrc257()
    {
        var a = new SqlFile(APath, "-- name: GetA\n-- output-model: User\nSELECT 1;\n");
        var b = new SqlFile(BPath, "-- name: GetB\n-- input-model: User\nSELECT id FROM users WHERE id = @id;\n");

        var run = Run(
            Source,
            [
                a,
                Sidecar(a, "GetA", [Column("id")]),
                b,
                Sidecars.Of(b, Entry(b, "GetB", [Parameter("id")], [Column("id")])),
            ]
        );

        run.Problems()
            .ShouldBe([
                "SQLSRC257 /app/Repo/B.sql(2,1)-(2,21): The input model 'App.User' of the query 'GetB' is not the same "
                    + "as the output model of that name of the query 'GetA' in A.sql: one is an input model and the "
                    + "other an "
                    + $"output model.{Help257}",
            ]);
        ModelFiles(run).ShouldBe(["App.GetBDto-Model.g.cs", "App.User-Model.g.cs"]);
        run.Sources["App.User-Model.g.cs"].ShouldContain("    /// A row of the query <c>GetA</c> from <c>A.sql</c>.\n");
    }

    // Equal suffixes give one query's two models one name: the two are one query, so its type is named.
    [Fact]
    public void Run_EqualSuffixes_AreSqlsrc257ForTheType()
    {
        var run = Run(
            Source,
            [Users, Sidecars.Of(Users, Entry(Users, "GetUser", [Parameter("id")], [Column("id")]))],
            settings: /*lang=json,strict*/
            """{"inputModelSuffix": "Model", "outputModelSuffix": "Model"}"""
        );

        run.Problems()
            .ShouldBe([
                $"SQLSRC257 {GetUserName}: The output model 'App.GetUserModel' of the query 'GetUser' is not the same "
                    + $"as "
                    + "the input model of that name of the query 'GetUser' in Users.sql, for the type App.Sample: one "
                    + "is "
                    + $"an input model and the other an output model.{Help257}",
            ]);
        ModelFiles(run).ShouldBe(["App.GetUserModel-Model.g.cs"]);
        run.Sources["App.GetUserModel-Model.g.cs"].ShouldContain("/// The parameters of the query <c>GetUser</c>");
    }

    // Equal suffixes give one query's two models one name, for each of two types of one name that claim its file.  Repo
    // comes before Repo<T> whatever the order of their declarations, so the message names Repo.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Run_GenericAndPlainTypeOfOneName_AreOrderedByArity(bool genericFirst)
    {
        const string Generic = """
                [SqlSourceGenerate(Source = ".")]
                public partial class Repo<T>;
            """;
        const string Plain = """
                [SqlSourceGenerate(Source = ".")]
                public partial class Repo;
            """;
        var source =
            "using SqlSource;\n\nnamespace App\n{\n"
            + (genericFirst ? Generic + "\n\n" + Plain : Plain + "\n\n" + Generic)
            + "\n}\n";

        var run = RunWithEqualSuffixes(source);

        run.Problems()
            .ShouldBe([
                $"SQLSRC257 {GetUserName}: The output model 'App.GetUserModel' of the query 'GetUser' is not the same "
                    + $"as "
                    + "the input model of that name of the query 'GetUser' in Users.sql, for the type App.Repo: one is "
                    + $"an input model and the other an output model.{Help257}",
            ]);
        ModelFiles(run).ShouldBe(["App.GetUserModel-Model.g.cs"]);
    }

    // The earlier type is generic, which the message names as it is declared.
    [Fact]
    public void Run_TwoGenericTypesOfOneName_NameTheEarlierWithItsTypeParameters()
    {
        var source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Repo<TKey, TValue>;

                [SqlSourceGenerate(Source = ".")]
                public partial class Repo<TKey>;
            }
            """;

        var run = RunWithEqualSuffixes(source);

        run.Problems()
            .ShouldBe([
                $"SQLSRC257 {GetUserName}: The output model 'App.GetUserModel' of the query 'GetUser' is not the same "
                    + $"as "
                    + "the input model of that name of the query 'GetUser' in Users.sql, for the type App.Repo<TKey>: "
                    + "one "
                    + $"is an input model and the other an output model.{Help257}",
            ]);
        ModelFiles(run).ShouldBe(["App.GetUserModel-Model.g.cs"]);
    }

    [Fact]
    public void Run_TwoTypesOfOneNamespace_ShareOneModel()
    {
        var source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class First;

                [SqlSourceGenerate(Source = ".")]
                public partial class Second;
            }
            """;

        var run = Run(source, [AllUsers, Sidecar(AllUsers, "GetUser", [Column("id")])]);

        run.ShouldBeClean();
        ModelFiles(run).ShouldBe([GetUserDtoFile]);
        run.Sources[GetUserDtoFile].ShouldContain("    /// A row of the query <c>GetUser</c> from <c>Users.sql</c>.\n");
    }

    [Fact]
    public void Run_TwoTypesOfTwoNamespaces_HaveAModelEach()
    {
        var source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class First;
            }

            namespace Other
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Second;
            }
            """;

        var run = Run(source, [AllUsers, Sidecar(AllUsers, "GetUser", [Column("id")])]);

        run.ShouldBeClean();
        ModelFiles(run).ShouldBe([GetUserDtoFile, "Other.GetUserDto-Model.g.cs"]);
    }

    // The first type is internal, and the model takes the wider accessibility of the two.
    [Fact]
    public void Run_PublicAndInternalTypeSharing_GiveAPublicModel()
    {
        var source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                internal partial class First;

                [SqlSourceGenerate(Source = ".")]
                public partial class Second;
            }
            """;

        var run = Run(source, [AllUsers, Sidecar(AllUsers, "GetUser", [Column("id")])]);

        run.ShouldBeClean();
        run.Sources[GetUserDtoFile].ShouldContain("    public sealed record GetUserDto(int Id);\n");
    }

    // C# tells the two names apart, and the compiler, which compares the names of generated files ignoring case,
    // would throw on two files whose names are equal so: each file's name is made unique.
    [Fact]
    public void Run_FullNamesThatDifferByCase_GetFilesOfTheirOwn()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetUser\n-- output-model: UserDto\nSELECT 1;\n\n-- name: GetOther\n-- output-model: UserDTO\n"
                + "SELECT 2;\n"
        );

        var run = Run(
            Source,
            [
                file,
                Sidecars.Of(
                    file,
                    Entry(file, "GetUser", [], [Column("id")]),
                    Entry(file, "GetOther", [], [Column("other")])
                ),
            ]
        );

        run.ShouldBeClean();
        var files = ModelFiles(run);
        files.Length.ShouldBe(2);
        files.ShouldAllBe(name => name.StartsWith("App.User", StringComparison.OrdinalIgnoreCase));
        run.Sources[files.Single(name => name.StartsWith("App.UserDto", StringComparison.Ordinal))]
            .ShouldContain("record UserDto(int Id);");
        run.Sources[files.Single(name => name.StartsWith("App.UserDTO", StringComparison.Ordinal))]
            .ShouldContain("record UserDTO(int Other);");
    }

    [Fact]
    public void Run_ModelNamedAsATypeOfTheProject_IsSqlsrc258()
    {
        var source = Source + "\n\nnamespace App\n{\n    public class GetUserDto;\n}\n";

        var run = Run(source, [AllUsers, Sidecar(AllUsers, "GetUser", [Column("id")])]);

        AssertUnusable(
            run,
            $"SQLSRC258 {GetUserName}: The model 'App.GetUserDto' of the query 'GetUser' cannot be generated: a type "
                + $"of this project has that full name.{Help258}"
        );
    }

    [Fact]
    public void Run_ModelNamedAsTheAttributedType_IsSqlsrc258()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, "-- name: GetUser\n-- output-model: Sample\nSELECT 1;\n");

        var run = Run(Source, [file, Sidecar(file, "GetUser", [Column("id")])]);

        AssertUnusable(
            run,
            $"SQLSRC258 {GetUserName}: The model 'App.Sample' of the query 'GetUser' cannot be generated: a type of "
                + $"this project has that full name.{Help258}"
        );
    }

    [Fact]
    public void Run_ModelNamedAsANamespaceOfTheProject_IsSqlsrc258()
    {
        var source = Source + "\n\nnamespace App.Rows\n{\n    public class Row;\n}\n";
        var file = new SqlFile(GeneratorHarness.UsersPath, "-- name: GetUser\n-- output-model: Rows\nSELECT 1;\n");

        var run = Run(source, [file, Sidecar(file, "GetUser", [Column("id")])]);

        AssertUnusable(
            run,
            $"SQLSRC258 {GetUserName}: The model 'App.Rows' of the query 'GetUser' cannot be generated: it is a "
                + $"namespace of this project.{Help258}"
        );
    }

    [Fact]
    public void Run_ModelNamespaceThatIsATypeOfTheProject_IsSqlsrc258()
    {
        var source = Source + "\n\nnamespace App\n{\n    public class Queries;\n}\n";

        var run = Run(
            source,
            [AllUsers, Sidecar(AllUsers, "GetUser", [Column("id")])],
            settings: /*lang=json,strict*/
            """{"modelNamespace": "App.Queries"}"""
        );

        AssertUnusable(
            run,
            $"SQLSRC258 {GetUserName}: The model 'App.Queries.GetUserDto' of the query 'GetUser' cannot be generated: "
                + $"'App.Queries' is a type of this project, and a part of its namespace.{Help258}"
        );
    }

    // Each of the two is CS0101 for the other, so neither is generated.
    [Fact]
    public void Run_ModelNamedAsAnotherModelsNamespace_IsSqlsrc258ForBoth()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetA\n-- output-model: Data\nSELECT 1;\n\n-- name: GetB\n-- output-model: App.Data.Row\n"
                + "SELECT 2;\n"
        );

        var run = Run(
            Source,
            [file, Sidecars.Of(file, Entry(file, "GetA", [], [Column("id")]), Entry(file, "GetB", [], [Column("id")]))]
        );

        run.Problems()
            .ShouldBe([
                $"SQLSRC258 {GeneratorHarness.UsersPath}(1,10)-(1,14): The model 'App.Data' of the query 'GetA' cannot "
                    + $"be generated: it is the namespace of another model.{Help258}",
                $"SQLSRC258 {GeneratorHarness.UsersPath}(5,10)-(5,14): The model 'App.Data.Row' of the query 'GetB' "
                    + $"cannot be generated: 'App.Data' is another model, and a part of its namespace.{Help258}",
            ]);
        ModelFiles(run).ShouldBeEmpty();
    }

    // CS8981.  The model is shared, so each query that joined it is told.
    [Fact]
    public void Run_ModelNamedInLowerCaseLettersAlone_IsSqlsrc258AtEachQuery()
    {
        var (a, b) = OfOneName("", "", "usersdto");

        var run = Run(Source, [a, Sidecar(a, "GetA", [Column("id")]), b, Sidecar(b, "GetB", [Column("id")])]);

        run.Problems()
            .ShouldBe(
                new[] { (At: GetAName, Name: "GetA"), (At: GetBName, Name: "GetB") }.Select(query =>
                    $"SQLSRC258 {query.At}: The model 'App.usersdto' of the query '{query.Name}' cannot be generated: "
                    + $"the compiler warns on a type name of lower-case ASCII letters alone.{Help258}"
                )
            );
        run.SeverityOf("SQLSRC258").ShouldBe(DiagnosticSeverity.Error);
        ModelFiles(run).ShouldBeEmpty();
    }

    // The first and the last letter of the alphabet are lower-case letters too.
    [Theory]
    [InlineData("a")]
    [InlineData("z")]
    [InlineData("az")]
    public void Run_ModelNamedWithTheEdgeLettersAlone_IsSqlsrc258(string name)
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, $"-- name: GetUser\n-- output-model: {name}\nSELECT 1;\n");

        var run = Run(Source, [file, Sidecar(file, "GetUser", [Column("id")])]);

        AssertUnusable(
            run,
            $"SQLSRC258 {GetUserName}: The model 'App.{name}' of the query 'GetUser' cannot be generated: the "
                + $"compiler warns on a type name of lower-case ASCII letters alone.{Help258}"
        );
    }

    // The first model, Data.Rows, is the first two parts of the second model's namespace, Data.Rows.More: neither the
    // first part, which is the first model's own namespace, nor the whole namespace is the first model.
    [Fact]
    public void Run_ModelNamedAsAMiddlePartOfAnotherModelsNamespace_IsSqlsrc258ForBoth()
    {
        var run = RunModelAndItsNamespacePart(Source, "Data.Rows", "Data.Rows.More.Row");

        run.Problems()
            .ShouldBe([
                $"SQLSRC258 {GeneratorHarness.UsersPath}(1,10)-(1,14): The model 'Data.Rows' of the query 'GetA' "
                    + $"cannot be generated: it is the namespace of another model.{Help258}",
                $"SQLSRC258 {GeneratorHarness.UsersPath}(5,10)-(5,14): The model 'Data.Rows.More.Row' of the query "
                    + $"'GetB' cannot be generated: 'Data.Rows' is another model, and a part of its "
                    + $"namespace.{Help258}",
            ]);
        ModelFiles(run).ShouldBeEmpty();
    }

    // A model of the global namespace is the first part of the other model's namespace, with its second part after.
    [Fact]
    public void Run_ModelOfTheGlobalNamespaceNamedAsTheStartOfAnotherModelsNamespace_IsSqlsrc258ForBoth()
    {
        const string GlobalSource = """
            using SqlSource;

            [SqlSourceGenerate(Source = ".")]
            public partial class Sample;
            """;

        var run = RunModelAndItsNamespacePart(GlobalSource, "Data", "Data.Rows.Row");

        run.Problems()
            .ShouldBe([
                $"SQLSRC258 {GeneratorHarness.UsersPath}(1,10)-(1,14): The model 'Data' of the query 'GetA' cannot be "
                    + $"generated: it is the namespace of another model.{Help258}",
                $"SQLSRC258 {GeneratorHarness.UsersPath}(5,10)-(5,14): The model 'Data.Rows.Row' of the query 'GetB' "
                    + $"cannot be generated: 'Data' is another model, and a part of its namespace.{Help258}",
            ]);
        ModelFiles(run).ShouldBeEmpty();
    }

    // The type's name has no period before it when its namespace is the global one, whether it is declared at the top
    // or nested in another type.
    [Theory]
    [InlineData("[SqlSourceGenerate(Source = \".\")] public partial class Sample;", "Sample")]
    [InlineData(
        "public partial class Outer { [SqlSourceGenerate(Source = \".\")] public partial class Sample; }",
        "Outer.Sample"
    )]
    public void Run_EqualSuffixesOfATypeInTheGlobalNamespace_NameTheTypeWithoutAPeriodBeforeIt(
        string declaration,
        string name
    )
    {
        var source = "using SqlSource;\n\n" + declaration + "\n";

        var run = RunWithEqualSuffixes(source);

        run.Problems()
            .ShouldBe([
                $"SQLSRC257 {GetUserName}: The output model 'GetUserModel' of the query 'GetUser' is not the same as "
                    + $"the input model of that name of the query 'GetUser' in Users.sql, for the type {name}: one is "
                    + $"an input model and the other an output model.{Help257}",
            ]);
    }

    // CS0542.
    [Fact]
    public void Run_ColumnNamedAsItsModel_IsSqlsrc256()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, "-- name: GetUser\n-- output-model: Total\nSELECT 1;\n");

        var run = Run(Source, [file, Sidecar(file, "GetUser", [Column("total")])]);

        AssertUnusable(
            run,
            $"SQLSRC256 {GetUserName}: The column 'total' gives the property name 'Total', which is the name of its "
                + "model.  Give it an alias."
        );
    }

    [Fact]
    public void Run_ParameterNamedAsItsModel_IsSqlsrc256()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetUser\n-- input-model: Id\nSELECT 1 WHERE @id = 1;\n"
        );

        var run = Run(Source, [file, Sidecars.Of(file, Entry(file, "GetUser", [Parameter("id")], null))]);

        AssertUnusable(
            run,
            $"SQLSRC256 {GetUserName}: The parameter 'id' gives the property name 'Id', which is the name of its "
                + "model.  Rename it."
        );
    }

    // Each property whose type is not public is an error of its own.
    [Fact]
    public void Run_TwoInternalMappedTypesInAPublicModel_AreTwoSqlsrc251AtTheQuery()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, "-- name: GetUser\nSELECT id, name FROM users;\n");

        var run = Run(
            Source
                + "\n\nnamespace MyApp\n{\n    internal readonly struct Inner;\n\n"
                + "    internal sealed class Secret;\n}\n",
            [file, Sidecar(file, "GetUser", [Column("id"), Column("name", Text)])],
            settings: /*lang=json,strict*/
            """{"typeOverrides": {"int4": "MyApp.Inner", "text": "MyApp.Secret"}}"""
        );

        run.Problems()
            .ShouldBe([
                $"SQLSRC251 {GetUserName}: 'int4' is mapped to 'MyApp.Inner' for column 'id', in "
                    + $"{TheProjectFilePlace}, "
                    + "and that type is not public, and the model 'App.GetUserDto' is.  Make the type public, or make "
                    + "each type that claims the query's file internal.",
                $"SQLSRC251 {GetUserName}: 'text' is mapped to 'MyApp.Secret' for column 'name', in "
                    + $"{TheProjectFilePlace}, and that type is not public, and the model 'App.GetUserDto' is.  Make "
                    + $"the "
                    + "type public, or make each type that claims the query's file internal.",
            ]);
        ModelFiles(run).ShouldBeEmpty();
    }

    // The two queries share the model, and each is told of its own column, key and place.
    [Fact]
    public void Run_InternalMappedTypeInASharedModel_IsSqlsrc251OfEachQuerysOwnColumn()
    {
        var a = new SqlFile(
            APath,
            "-- name: GetA\n-- output-model: UserRow\n-- type-override: int4 = App.UserKey\nSELECT 1;\n"
        );
        var b = new SqlFile(BPath, "-- name: GetB\n-- output-model: UserRow\nSELECT 2;\n");

        var run = Run(
            Source + "\n\nnamespace App\n{\n    internal readonly struct UserKey;\n}\n",
            [a, Sidecar(a, "GetA", [Column("id")]), b, Sidecar(b, "GetB", [Column("Id", Text)])],
            settings: /*lang=json,strict*/
            """{"typeOverrides": {"text": "App.UserKey"}}"""
        );

        run.Problems()
            .ShouldBe([
                $"SQLSRC251 {GetAName}: 'int4' is mapped to 'App.UserKey' for column 'id', in a "
                    + "-- type-override: marker of the query, and that type is not public, and the model 'App.UserRow' "
                    + "is.  Make the type public, or make each type that claims the query's file internal.",
                $"SQLSRC251 {GetBName}: 'text' is mapped to 'App.UserKey' for column 'Id', in {TheProjectFilePlace}, "
                    + "and that type is not public, and the model 'App.UserRow' is.  Make the type public, or make "
                    + "each type that claims the query's file internal.",
            ]);
        ModelFiles(run).ShouldBeEmpty();
    }

    [Fact]
    public void Run_ColumnsNamedAsASharedModel_AreSqlsrc256OfEachQuerysOwnColumn()
    {
        var (a, b) = OfOneName("", "", "Total");

        var run = Run(Source, [a, Sidecar(a, "GetA", [Column("total")]), b, Sidecar(b, "GetB", [Column("Total")])]);

        run.Problems()
            .ShouldBe([
                $"SQLSRC256 {GetAName}: The column 'total' gives the property name 'Total', which is the name of its "
                    + "model.  Give it an alias.",
                $"SQLSRC256 {GetBName}: The column 'Total' gives the property name 'Total', which is the name of its "
                    + "model.  Give it an alias.",
            ]);
        ModelFiles(run).ShouldBeEmpty();
    }

    [Fact]
    public void Run_InternalMappedTypeInAnInternalModel_Compiles()
    {
        var source = Source.Replace("public partial class", "internal partial class", StringComparison.Ordinal);

        var run = Run(
            source + "\n\nnamespace MyApp\n{\n    internal readonly struct Inner;\n}\n",
            [AllUsers, Sidecar(AllUsers, "GetUser", [Column("id")])],
            settings: /*lang=json,strict*/
            """{"typeOverrides": {"int4": "MyApp.Inner"}}"""
        );

        run.ShouldBeClean();
        run.Sources[GetUserDtoFile].ShouldContain("    internal sealed record GetUserDto(global::MyApp.Inner Id);\n");
    }

    // The models step names each query's model for the methods, and each query's entry gives its column names.
    [Fact]
    public void Run_TableModelOfTwoQueries_IsAssignedToEach()
    {
        var a = new SqlFile(APath, "-- name: GetA\nSELECT id, name FROM users;\n");
        var b = new SqlFile(BPath, "-- name: GetB\nSELECT id, name FROM users;\n");
        var table = new SidecarTable("public", "users");
        SidecarColumn[] columns = [Column("id"), Column("name", Text)];
        var run = Run(
            Source,
            [
                a,
                Sidecars.Of(a, Entry(a, "GetA", [], columns, table)),
                b,
                Sidecars.Of(b, Entry(b, "GetB", [], columns, table)),
            ]
        );

        run.ShouldBeClean();
        var assignments = StepOutputs.Single<ModelSet>(run, TrackingNames.Models).Assignments;
        var files = StepOutputs.Of<FileModels>(run, TrackingNames.FileModels);
        files.Length.ShouldBe(2);
        assignments.Count.ShouldBe(2);
        foreach (var file in files)
        {
            var query = file.Queries.ShouldHaveSingleItem();
            query.ColumnNames.ShouldBe(columns.Select(column => column.Name));
            var assignment = assignments
                .Where(item => item.NormalizedPath == file.NormalizedPath)
                .ShouldHaveSingleItem();
            assignment.ClaimingType.ShouldBe("App.Sample");
            assignment.QueryIndex.ShouldBe(query.Index);
            assignment.Role.ShouldBe(ModelRole.Output);
            assignment.TypeText.ShouldBe("global::App.UsersDto");
            assignment.Kind.ShouldBe(ModelKind.SealedRecord);
        }
    }

    [Fact]
    public void Run_QueryWithoutRows_HasNoColumnNames()
    {
        var run = Run(Users, Entry(Users, "GetUser", [Parameter("id")], null));

        run.ShouldBeClean();
        ModelsOf(run).Queries.ShouldHaveSingleItem().ColumnNames.ShouldBeNull();
    }

    // A type at Methods and a type at Models, of one namespace, each with a query of one model name.  A property that a
    // library row types is the library's at Methods and the base map's at Models, so the two models of one name differ.
    [Fact]
    public void Run_SharedModelOfMethodsWithLibraryAndModels_IsSQLSRC257()
    {
        var run = Run(TwoOutputsSource, TwoOutputsFiles, references: WithThePlugin);

        run.Problems()
            .ShouldBe([
                $"SQLSRC257 {ModelsEventsName}: The output model 'App.ListEventsDto' of the query 'ListEvents' is not "
                    + $"the "
                    + "same as the output model of that name of the query 'ListEvents' in A.sql: the property 'At' is "
                    + "'System.DateTime' here and 'NodaTime.Instant' there."
                    + Help257,
            ]);
        ModelFiles(run).ShouldBe(["App.ListEventsDto-Model.g.cs"]);
    }

    // The library off at the project's root gives both types the base map's, so the model is shared.
    [Fact]
    public void Run_SharedModelWithLibraryOffAtRoot_IsShared()
    {
        var run = Run(
            TwoOutputsSource,
            TwoOutputsFiles,
            settings: /*lang=json,strict*/
            """{"libraryTypes": {"nodaTime": "off"}}""",
            references: WithThePlugin
        );

        run.ShouldBeClean();
        ModelFiles(run).ShouldBe(["App.ListEventsDto-Model.g.cs"]);
        run.Sources["App.ListEventsDto-Model.g.cs"].ShouldContain("(global::System.DateTime At);");
    }

    // Two queries at Methods of one type, one of which turns the library off: the properties differ as a methods type's
    // and a Models type's do.
    [Fact]
    public void Run_SharedModelOfTwoMethodsQueriesWithLibraryOnAndOff_IsSQLSRC257()
    {
        const string Source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Repo;
            }
            """;
        var a = new SqlFile(APath, "-- name: GetA\n-- output-model: Event\nSELECT at FROM events;\n");
        var b = new SqlFile(
            BPath,
            "-- name: GetB\n-- output-model: Event\n-- library-types: nodatime=off\nSELECT at FROM events;\n"
        );

        var run = Run(
            Source,
            [a, Sidecars.Of(a, EntryOf(a, "GetA")), b, Sidecars.Of(b, EntryOf(b, "GetB"))],
            settings: /*lang=json,strict*/
            """{"output": "Methods"}""",
            references: WithThePlugin
        );

        run.Problems()
            .ShouldBe([
                "SQLSRC257 /app/Repo/B.sql(2,1)-(2,23): The output model 'App.Event' of the query 'GetB' is not the "
                    + "same as the output model of that name of the query 'GetA' in A.sql: the property 'At' is "
                    + $"'System.DateTime' here and 'NodaTime.Instant' there.{Help257}",
            ]);
        ModelFiles(run).ShouldBe(["App.Event-Model.g.cs"]);
    }

    // A type at Methods and a type at Models, each with a query whose @ids is an integer[], of one input model name.
    // The array is an IEnumerable<int> at Methods and an int[] at Models, so the two models of one name differ.
    [Fact]
    public void Run_SharedInputModelOfMethodsAndModelsWithAnArrayParameter_IsSqlsrc257()
    {
        var ids = ArrayOf(Int4, "_int4");
        var a = new SqlFile(
            APath,
            "-- output: methods\n\n-- name: FindA\n-- input-model: IdFilter\nSELECT 1 WHERE 1 = ANY (@ids);\n"
        );
        var b = new SqlFile(BPath, "-- name: FindB\n-- input-model: IdFilter\nSELECT 1 WHERE 1 = ANY (@ids);\n");

        var run = Run(
            TwoOutputsSource,
            [
                a,
                Sidecars.Of(a, Entry(a, "FindA", [Parameter("ids", ids, false)], null)),
                b,
                Sidecars.Of(b, Entry(b, "FindB", [Parameter("ids", ids, false)], null)),
            ]
        );

        run.Problems()
            .ShouldBe([
                "SQLSRC257 /app/Repo/B.sql(2,1)-(2,25): The input model 'App.IdFilter' of the query 'FindB' is not the "
                    + "same as the input model of that name of the query 'FindA' in A.sql: the property 'Ids' is "
                    + "'int[]' "
                    + $"here and 'System.Collections.Generic.IEnumerable<int>' there.{Help257}",
            ]);
        ModelFiles(run).ShouldBe(["App.IdFilter-Model.g.cs"]);
    }

    // The later of two methods queries whose input models of one name differ has no model of its own to take, so it
    // gets no method, and the earlier keeps its own.
    [Fact]
    public void Run_SharedInputModelOfTwoMethodsQueriesWithDifferentParameters_GivesTheLaterNoMethod()
    {
        const string Source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Repo;
            }
            """;
        var a = new SqlFile(APath, "-- name: FindA\n-- input-model: Filter\nSELECT id FROM users WHERE id = @id;\n");
        var b = new SqlFile(
            BPath,
            "-- name: FindB\n-- input-model: Filter\nSELECT id FROM users WHERE name = @name;\n"
        );

        var run = Run(
            Source,
            [
                a,
                Sidecars.Of(a, Entry(a, "FindA", [Parameter("id")], [Column("id")])),
                b,
                Sidecars.Of(b, Entry(b, "FindB", [Parameter("name", Text)], [Column("id")])),
            ],
            settings: /*lang=json,strict*/
            """{"output": "Methods"}"""
        );

        run.Problems()
            .ShouldBe([
                "SQLSRC257 /app/Repo/B.sql(2,1)-(2,23): The input model 'App.Filter' of the query 'FindB' is not the "
                    + "same as the input model of that name of the query 'FindA' in A.sql: its property 1 is 'Name' "
                    + $"here and 'Id' there.{Help257}",
            ]);
        var methods = run.Sources["App.Repo-Methods.g.cs"];
        methods.ShouldContain(" FindA(\n");
        methods.ShouldNotContain(" FindB(");
    }

    // A list is an IEnumerable of its element at Methods and at Models alike, so a model of one name shared by a type
    // at each is one model.
    [Fact]
    public void Run_SharedInputModelOfAListInBothOutputs_IsOneModel()
    {
        var a = new SqlFile(
            APath,
            "-- output: methods\n\n-- name: FindA\n-- input-model: IdFilter\nSELECT 1 FROM t WHERE id IN @ids;\n"
        );
        var b = new SqlFile(BPath, "-- name: FindB\n-- input-model: IdFilter\nSELECT 1 FROM t WHERE id IN @ids;\n");

        var run = Run(
            TwoOutputsSource,
            [
                a,
                Sidecars.Of(a, Entry(a, "FindA", [Parameter("ids")], null)),
                b,
                Sidecars.Of(b, Entry(b, "FindB", [Parameter("ids")], null)),
            ]
        );

        run.ShouldBeClean();
        ModelFiles(run).ShouldBe(["App.IdFilter-Model.g.cs"]);
        run.Sources["App.IdFilter-Model.g.cs"].ShouldContain("IEnumerable<int> Ids");
    }

    // A list is an IEnumerable of its element and a scalar is the element, so a model of one name differs.
    [Fact]
    public void Run_SharedInputModelOfAListAndAScalar_IsSqlsrc257()
    {
        var a = new SqlFile(APath, "-- name: FindA\n-- input-model: IdFilter\nSELECT 1 FROM t WHERE id IN @ids;\n");
        var b = new SqlFile(BPath, "-- name: FindB\n-- input-model: IdFilter\nSELECT 1 FROM t WHERE id = @ids;\n");

        var run = Run(
            Source,
            [
                a,
                Sidecars.Of(a, Entry(a, "FindA", [Parameter("ids")], null)),
                b,
                Sidecars.Of(b, Entry(b, "FindB", [Parameter("ids")], null)),
            ]
        );

        run.Diagnostics.ShouldHaveSingleItem().ShouldStartWith("SQLSRC257 /app/Repo/B.sql(2,1)");
        run.Diagnostics[0]
            .ShouldContain("the property 'Ids' is 'int' here and 'System.Collections.Generic.IEnumerable<int>' there");
    }

    // GetA in A and GetB in B, each with the -- output-model: marker of the name, then the markers given.
    private static (SqlFile A, SqlFile B) OfOneName(string aMarkers, string bMarkers, string name = "UserRow") =>
        (
            new SqlFile(APath, $"-- name: GetA\n-- output-model: {name}\n{aMarkers}SELECT 1;\n"),
            new SqlFile(BPath, $"-- name: GetB\n-- output-model: {name}\n{bMarkers}SELECT 2;\n")
        );

    // GetA in A and GetB in B, of one model name, with the markers and the columns given, are SQLSRC257 at B's
    // marker with the message, and the model is GetA's alone.
    private static void ShouldBeSqlsrc257AtTheLaterMarker(
        string aMarkers,
        string bMarkers,
        SidecarColumn[] aColumns,
        SidecarColumn[] bColumns,
        string message
    )
    {
        var (a, b) = OfOneName(aMarkers, bMarkers);

        var run = Run(Source, [a, Sidecar(a, "GetA", aColumns), b, Sidecar(b, "GetB", bColumns)]);

        run.Problems()
            .ShouldBe([
                "SQLSRC257 /app/Repo/B.sql(2,1)-(2,25): The output model 'App.UserRow' of the query 'GetB' is not the "
                    + "same "
                    + $"as the output model of that name of the query 'GetA' in A.sql: {message}.{Help257}",
            ]);
        run.SeverityOf("SQLSRC257").ShouldBe(DiagnosticSeverity.Error);
        ModelFiles(run).ShouldBe(["App.UserRow-Model.g.cs"]);
        run.Sources["App.UserRow-Model.g.cs"]
            .ShouldContain("    /// A row of the query <c>GetA</c> from <c>A.sql</c>.\n");
    }

    // GetA of the first model and GetB of the second, each a query of Users.sql with its marker, under the source.
    private static GeneratorRun RunModelAndItsNamespacePart(string source, string first, string second)
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            $"-- name: GetA\n-- output-model: {first}\nSELECT 1;\n\n"
                + $"-- name: GetB\n-- output-model: {second}\nSELECT 2;\n"
        );
        return Run(
            source,
            [file, Sidecars.Of(file, Entry(file, "GetA", [], [Column("id")]), Entry(file, "GetB", [], [Column("id")]))]
        );
    }

    // The one error, and no model, so that nothing reaches the compiler.
    private static void AssertUnusable(GeneratorRun run, string diagnostic)
    {
        run.Problems().ShouldBe([diagnostic]);
        ModelFiles(run).ShouldBeEmpty();
    }

    // Users and its sidecar, claimed by the types of the source, under a project's settings file whose input and output
    // suffixes are equal.
    private static GeneratorRun RunWithEqualSuffixes(string source) =>
        Run(
            source,
            [Users, Sidecars.Of(Users, Entry(Users, "GetUser", [Parameter("id")], [Column("id")]))],
            settings: /*lang=json,strict*/
            """{"inputModelSuffix": "Model", "outputModelSuffix": "Model"}"""
        );

    // The sidecar of the file with an entry of the query that has rows of the columns and no parameters.
    private static SqlFile Sidecar(SqlFile file, string name, SidecarColumn[] columns) =>
        Sidecars.Of(file, Entry(file, name, [], columns));
}
