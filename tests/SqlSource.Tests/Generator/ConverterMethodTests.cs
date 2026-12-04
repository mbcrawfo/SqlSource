// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using System;
using Shouldly;
using SqlSource.Testing.Generator;
using SqlSource.Testing.Snapshot;
using Xunit;
using static SqlSource.Testing.Generator.ConverterCases;
using static SqlSource.Testing.Generator.ModelRuns;
using OutputKind = SqlSource.Settings.OutputKind;

namespace SqlSource.Tests.Generator;

// The converter that each column and parameter of a methods query is read and bound through, where a type override
// chose its type: SQLSRC280 for a type without the direction the query needs, SQLSRC279 for a foreign type whose
// converters are of another type, and SQLSRC277 at the query for a converter of a referenced assembly.  A query with
// one gets no method and keeps its models.  Each run is at Methods under postgres on Npgsql 10 unless it says
// otherwise.
public sealed class ConverterMethodTests
{
    private const string FromDatabase =
        "[SqlSourceConverter] public static Email FromDatabase(string value) => new(value);";

    private const string ToDatabase =
        "[SqlSourceConverter] public static string ToDatabase(Email email) => email.Value;";

    // The type Email with the converters given, and UserId with those of int.
    private const string EmailSource = """
        using SqlSource;

        namespace App
        {
            [SqlSourceGenerate(Source = ".")]
            public partial class Sample;
        }

        namespace MyApp
        {
            public readonly record struct Email(string Value)
            {
                CONVERTERS
            }

            public readonly record struct UserId(long Value);

            public static class Ids
            {
                [SqlSourceConverter]
                public static UserId ToUserId(int value) => new(value);

                [SqlSourceConverter]
                public static int FromUserId(UserId id) => (int)id.Value;
            }
        }
        """;

    // The generic Id<T>, whose converters are of Id<long>.
    private const string GenericIdSource = """
        using SqlSource;

        namespace App
        {
            [SqlSourceGenerate(Source = ".")]
            public partial class Sample;

            public readonly record struct Id<T>(T Value);

            public static class Ids
            {
                [SqlSourceConverter]
                public static Id<long> ToId(long value) => new(value);

                [SqlSourceConverter]
                public static long FromId(Id<long> id) => (long)id.Value;
            }
        }
        """;

    private const string EmailMarker = "-- type-override: public.email=MyApp.Email\n";

    [Fact]
    public void Run_ColumnWithoutTheReadConverter_ReportsSqlsrc280AndGivesNoMethod()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            EmailMarker + "-- name: GetEmail\nSELECT email FROM users;\n\n-- name: CountUsers\nSELECT 1 AS n;\n"
        );

        var run = MethodRuns.Run(
            file,
            [Entry(file, "GetEmail", [], [Column("email", Email)]), Entry(file, "CountUsers", [], [Column("n")])],
            SourceWith(ToDatabase)
        );

        run.Problems()
            .ShouldBe([
                "SQLSRC280 /app/Repo/Users.sql(2,10)-(2,18): The column 'email' has type 'MyApp.Email', which has a "
                    + "converter to 'string' but none from it, which a column needs.  Add a static method marked "
                    + "[SqlSourceConverter] that takes 'string' and returns 'MyApp.Email'.",
            ]);
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(" CountUsers(\n");
        methods.ShouldNotContain(" GetEmail(");
        ModelFiles(run).ShouldContain("App.GetEmailDto-Model.g.cs");
    }

    // Two converters of one edge of the project's own source are reported where they are, at the converters, and block
    // every column that needs the edge: a query with two of them has no method, whichever of its columns count.
    [Fact]
    public void Run_TwoColumnsOfAnEdgeThatTwoConvertersHave_GiveNoMethod()
    {
        var source = AppSourceOf(Struct)
            .Replace(
                "        public static long FromUserId(UserId id) => id.Value;",
                "        public static long FromUserId(UserId id) => id.Value;\n\n"
                    + "        [SqlSourceConverter]\n        public static Email EmailOf(string value) => new(value);",
                StringComparison.Ordinal
            );
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: public.email=App.Email\n-- name: GetEmails\nSELECT email, backup FROM users;\n\n"
                + "-- name: CountUsers\nSELECT 1 AS n;\n"
        );

        var run = MethodRuns.Run(
            file,
            [
                Entry(file, "GetEmails", [], [Column("email", Email), Column("backup", Email)]),
                Entry(file, "CountUsers", [], [Column("n")]),
            ],
            source
        );

        run.Problems().ShouldAllBe(problem => problem.StartsWith("SQLSRC278 ", StringComparison.Ordinal));
        run.Problems().Count.ShouldBe(2);
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(" CountUsers(\n");
        methods.ShouldNotContain(" GetEmails(");
    }

    [Fact]
    public void Run_ParameterWithoutTheWriteConverter_ReportsSqlsrc280()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            EmailMarker + "-- name: DeleteUser\nDELETE FROM users WHERE email = @email;\n"
        );

        var run = MethodRuns.Run(
            file,
            [Entry(file, "DeleteUser", [Parameter("email", Email)], null)],
            SourceWith(FromDatabase)
        );

        run.Problems()
            .ShouldBe([
                "SQLSRC280 /app/Repo/Users.sql(2,10)-(2,20): The parameter 'email' has type 'MyApp.Email', which has "
                    + "a converter from 'string' but none to it, which a parameter needs.  Add a static method marked "
                    + "[SqlSourceConverter] that takes 'MyApp.Email' and returns 'string'.",
            ]);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    // No cast narrows a bigint into the int that UserId's converters take: an int converter on a bigint column is an
    // error, not a cast.
    [Fact]
    public void Run_BigintColumnWithAnIntConverter_ReportsSqlsrc279()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: int8=MyApp.UserId\n-- name: GetId\nSELECT id FROM users;\n"
        );

        var run = MethodRuns.Run(
            file,
            [Entry(file, "GetId", [], [Column("id", Catalog("int8"))])],
            SourceWith(FromDatabase, ToDatabase)
        );

        run.Problems()
            .ShouldBe([
                "SQLSRC279 /app/Repo/Users.sql(2,10)-(2,15): The column 'id' has type 'MyApp.UserId', whose "
                    + "converters convert from and to 'int', and not from and to 'long', the type the database type "
                    + "'int8' is read as.  Add a converter between 'MyApp.UserId' and 'long'.",
            ]);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    // A query gets every problem it has, its converters' beside the others.
    [Fact]
    public void Run_ShapeThatNeedsRowsAndAParameterWithoutTheWriteConverter_ReportsBoth()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            EmailMarker + "-- name: SetEmail -> one\nUPDATE users SET email = @email;\n"
        );

        var run = MethodRuns.Run(
            file,
            [Entry(file, "SetEmail", [Parameter("email", Email)], null)],
            SourceWith(FromDatabase)
        );

        run.Problems()
            .ShouldBe([
                "SQLSRC272 /app/Repo/Users.sql(2,10)-(2,18): The query 'SetEmail' has the shape 'one', and its "
                    + "statement returns no rows.  Remove the shape, or write 'rowcount' or 'none'.",
                "SQLSRC280 /app/Repo/Users.sql(2,10)-(2,18): The parameter 'email' has type 'MyApp.Email', which has "
                    + "a converter from 'string' but none to it, which a parameter needs.  Add a static method marked "
                    + "[SqlSourceConverter] that takes 'MyApp.Email' and returns 'string'.",
            ]);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    // Without the engine's driver no method is generated, which SQLSRC273 says, so no converter is decided either:
    // date has no C# type of its own without Npgsql, and is not SQLSRC279.
    [Fact]
    public void Run_ProjectWithoutTheDriver_ReportsNoConverterProblem()
    {
        const string Source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Sample;
            }

            namespace MyApp
            {
                public readonly record struct Day(System.DateOnly Value)
                {
                    [SqlSourceConverter] public static Day FromDatabase(System.DateOnly value) => new(value);

                    [SqlSourceConverter] public static System.DateOnly ToDatabase(Day day) => day.Value;
                }
            }
            """;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: date=MyApp.Day\n-- name: GetDay\nSELECT born FROM users;\n"
        );

        var run = MethodRuns.Run(file, [Entry(file, "GetDay", [], [Column("born", Catalog("date"))])], Source, []);

        run.Diagnostics.ShouldHaveSingleItem().ShouldStartWith("SQLSRC273 ");
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    // A Models project uses no converter, so its queries are never reported.
    [Fact]
    public void Run_ModelsProjectWithConverters_ReportsNoQueryDiagnostic()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            EmailMarker + "-- name: GetEmail\nSELECT email FROM users;\n"
        );

        var run = Run(
            SourceWith(ToDatabase),
            [file, Sidecars.Of(file, Entry(file, "GetEmail", [], [Column("email", Email)]))]
        );

        run.ShouldBeClean();
        ModelFiles(run).ShouldContain("App.GetEmailDto-Model.g.cs");
    }

    // An override with no converter is read and bound as the driver reads and binds the type.
    [Fact]
    public void Run_ProjectWithoutConverters_ReadsAndBindsTheTypeAsTheDriverDoes()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            EmailMarker + "-- name: FindEmail\nSELECT email FROM users WHERE email = @email;\n"
        );

        var run = MethodRuns.Run(
            file,
            [Entry(file, "FindEmail", [Parameter("email", Email)], [Column("email", Email, nullable: true)])],
            SourceWith()
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(
            "var parameter = new global::Npgsql.NpgsqlParameter<global::MyApp.Email>();\n",
            Case.Sensitive
        );
        methods.ShouldContain("parameter.TypedValue = parameters.Email;\n", Case.Sensitive);
        methods.ShouldContain(
            "reader.IsDBNull(0) ? default(global::MyApp.Email?) : reader.GetFieldValue<global::MyApp.Email>(0)",
            Case.Sensitive
        );
    }

    // A library's converter that is no converter is reported at the query that would use it, which the project can
    // change, since the method has no place in the project.
    [Fact]
    public void Run_ReferencedConverterWithAFault_ReportsSqlsrc277AtTheQuery()
    {
        var library = GeneratorHarness.CreateReference(
            OutputKind.Sql,
            "Lib",
            """
            namespace Lib;

            public readonly record struct Email(string Value)
            {
                [SqlSource.SqlSourceConverter]
                public Email FromDatabase(string value) => new(value);

                [SqlSource.SqlSourceConverter]
                public static string ToDatabase(Email email) => email.Value;
            }
            """
        );
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: public.email=Lib.Email\n-- name: GetEmail\nSELECT email FROM users;\n"
        );

        var run = MethodRuns.Run(
            file,
            [Entry(file, "GetEmail", [], [Column("email", Email)])],
            references: [NpgsqlReferences.Npgsql10, library]
        );

        run.Problems()
            .ShouldBe([
                "SQLSRC277 /app/Repo/Users.sql(2,10)-(2,18): The method 'Lib.Email.FromDatabase(string)' is marked "
                    + "[SqlSourceConverter], but it is not static.  A converter is a static method of one argument "
                    + "that returns the converted value.",
            ]);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
        ModelFiles(run).ShouldContain("App.GetEmailDto-Model.g.cs");
    }

    [Fact]
    public void Run_NotNullColumnOfAValueType_ReadsTheBaseTypeAndConverts()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: int8=App.UserId\n-- name: GetId\nSELECT id FROM users;\n"
        );

        var run = MethodRuns.Run(
            file,
            [Entry(file, "GetId", [], [Column("id", Catalog("int8"))])],
            AppSourceOf(Struct)
        );

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile]
            .ShouldContain("(global::App.Conversions.ToUserId(reader.GetFieldValue<long>(0)))");
    }

    [Fact]
    public void Run_NullableColumnOfAValueType_ChecksForNullFirst()
    {
        var run = RunEmailColumn(Struct);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain(NullableEmailRead);
    }

    [Fact]
    public void Run_NullableColumnOfAReferenceType_ChecksForNullFirst()
    {
        var run = RunEmailColumn(Class);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain(NullableEmailRead);
    }

    [Fact]
    public void Run_NotNullParameterOfAValueType_ConvertsTheValue()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: int8=App.UserId\n-- name: DeleteUser\nDELETE FROM users WHERE id = @id;\n"
        );

        var run = MethodRuns.Run(
            file,
            [Entry(file, "DeleteUser", [Parameter("id", Catalog("int8"), nullable: false)], null)],
            AppSourceOf(Struct)
        );

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile]
            .ShouldContain("parameter.TypedValue = global::App.Conversions.FromUserId(parameters.Id);\n");
    }

    [Fact]
    public void Run_NullableParameter_BindsNullForNull()
    {
        var run = RunEmailParameter(Struct, nullable: true);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain(EmailWrite);
    }

    // A caller can pass null for a property of a reference type that cannot be null, so it is checked as well.
    [Fact]
    public void Run_NotNullParameterOfAReferenceType_BindsNullForNull()
    {
        var run = RunEmailParameter(Class, nullable: false);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain(EmailWrite);
    }

    // One converter from DateTime to DateTime is the edge of both directions.
    [Fact]
    public void Run_OneTypeToItself_ConvertsBothWays()
    {
        const string Source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Sample;

                public static class Moments
                {
                    [SqlSourceConverter]
                    public static System.DateTime Kind(System.DateTime value) =>
                        System.DateTime.SpecifyKind(value, System.DateTimeKind.Utc);
                }
            }
            """;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: timestamp=System.DateTime\n-- name: FindAt\nSELECT at FROM events WHERE at = @at;\n"
        );

        var run = MethodRuns.Run(
            file,
            [
                Entry(
                    file,
                    "FindAt",
                    [Parameter("at", Catalog("timestamp"), nullable: false)],
                    [Column("at", Catalog("timestamp"))]
                ),
            ],
            Source
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain("parameter.TypedValue = global::App.Moments.Kind(parameters.At);\n");
        methods.ShouldContain("(global::App.Moments.Kind(reader.GetFieldValue<global::System.DateTime>(0)))");
    }

    // A keyword type is one type by either name: an override that writes it by its framework name, inside a type
    // argument too, matches the converters that write it as the keyword, and the model keeps the name as written.
    // So does System.Nullable<T>, which the converters write T?.
    [Theory]
    [InlineData("App.Id<long>", "global::App.Id<long>", "long")]
    [InlineData("App.Id<System.Int64>", "global::App.Id<global::System.Int64>", "long")]
    [InlineData("global::App.Id<global::System.Int64>", "global::App.Id<global::System.Int64>", "long")]
    [InlineData("App.Id<System.Nullable<long>>", "global::App.Id<global::System.Nullable<long>>", "long?")]
    public void Run_OverrideThatNamesAKeywordTypeByItsFrameworkName_ConvertsAsTheKeyword(
        string written,
        string property,
        string argument
    )
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: int8=" + written + "\n-- name: FindId\nSELECT id FROM users WHERE id = @id;\n"
        );

        var run = MethodRuns.Run(
            file,
            [
                Entry(
                    file,
                    "FindId",
                    [Parameter("id", Catalog("int8"), nullable: false)],
                    [Column("id", Catalog("int8"))]
                ),
            ],
            GenericIdSource.Replace("Id<long>", "Id<" + argument + ">", StringComparison.Ordinal)
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain("parameter.TypedValue = global::App.Ids.FromId(parameters.Id);\n");
        methods.ShouldContain("(global::App.Ids.ToId(reader.GetFieldValue<long>(0)))");
        run.Sources["App.FindIdDto-Model.g.cs"].ShouldContain(property + " Id");
    }

    // An array whose element is written by the framework name is converted element by element, and the method writes
    // the element as the converters do.
    [Fact]
    public void Run_ArrayOfAnElementNamedByItsFrameworkName_ConvertsEachElement()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: int8=App.Id<System.Int64>\n-- name: GetIds\nSELECT ids FROM teams;\n"
        );

        var run = MethodRuns.Run(
            file,
            [Entry(file, "GetIds", [], [Column("ids", ArrayOf(Catalog("int8"), "_int8"))])],
            GenericIdSource
        );

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile]
            .ShouldContain(
                "global::System.Array.ConvertAll<long?, global::App.Id<long>>("
                    + "reader.GetFieldValue<long?[]>(0), static element => element is { } item ? "
                    + "global::App.Ids.ToId(item) : "
            );
    }

    // A converter of decimal to itself serves an override that names the type System.Decimal.
    [Theory]
    [InlineData("decimal")]
    [InlineData("System.Decimal")]
    public void Run_TopLevelOverrideByTheFrameworkName_ConvertsAsTheKeyword(string written)
    {
        const string Source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Sample;

                public static class Money
                {
                    [SqlSourceConverter]
                    public static decimal Round(decimal value) => decimal.Round(value, 2);
                }
            }
            """;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: numeric="
                + written
                + "\n-- name: FindPrice\n"
                + "SELECT price FROM items WHERE price = @price;\n"
        );

        var run = MethodRuns.Run(
            file,
            [
                Entry(
                    file,
                    "FindPrice",
                    [Parameter("price", Catalog("numeric"), nullable: false)],
                    [Column("price", Catalog("numeric"))]
                ),
            ],
            Source
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain("parameter.TypedValue = global::App.Money.Round(parameters.Price);\n");
        methods.ShouldContain("(global::App.Money.Round(reader.GetFieldValue<decimal>(0)))");
    }

    // SqlClient reads a NULL of vector as SqlVector<float>.Null, which the converter must never see: the value is read
    // into a local, refused when it IsNull, and converted in the row.
    [Fact]
    public void RunSqlServer_NotNullVectorColumnWithAConverter_ChecksIsNullBeforeConverting()
    {
        const string Source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Sample;

                public sealed record Embedding(float[] Values)
                {
                    [SqlSourceConverter]
                    public static Embedding FromDatabase(Microsoft.Data.SqlTypes.SqlVector<float> value) =>
                        new(value.Memory.ToArray());

                    [SqlSourceConverter]
                    public static Microsoft.Data.SqlTypes.SqlVector<float> ToDatabase(Embedding embedding) =>
                        new(embedding.Values);
                }
            }
            """;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: vector=App.Embedding\n-- name: GetEmbedding\nSELECT embedding FROM documents;\n"
        );

        var run = MethodRuns.RunSqlServer(
            file,
            [
                MethodRuns.SqlServerEntry(
                    file,
                    "GetEmbedding",
                    [],
                    [TestSidecars.Column(0, "embedding", TestSidecars.SqlServer("vector(3)", 20, 0))]
                ),
            ],
            Source
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(
            "var value0 = reader.GetFieldValue<global::Microsoft.Data.SqlTypes.SqlVector<float>>(0);\n"
        );
        methods.ShouldContain("if (value0.IsNull)\n");
        methods.ShouldContain("(global::App.Embedding.FromDatabase(value0))");
    }

    // SqlClient reads a NULL of sql_variant as DBNull.Value, which the converter must never see: the value is read
    // into a local, refused when it is DBNull, and converted in the row.
    [Fact]
    public void RunSqlServer_NotNullSqlVariantColumnWithAConverter_ChecksDbNullBeforeConverting()
    {
        const string Source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Sample;

                public sealed record Setting(object Value)
                {
                    [SqlSourceConverter]
                    public static Setting FromDatabase(object value) => new(value);

                    [SqlSourceConverter]
                    public static object ToDatabase(Setting setting) => setting.Value;
                }
            }
            """;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: sql_variant=App.Setting\n-- name: GetSetting\nSELECT value FROM settings;\n"
        );

        var run = MethodRuns.RunSqlServer(
            file,
            [
                MethodRuns.SqlServerEntry(
                    file,
                    "GetSetting",
                    [],
                    [TestSidecars.Column(0, "value", TestSidecars.SqlServer("sql_variant", 8016, 0))]
                ),
            ],
            Source
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain("var value0 = reader.GetFieldValue<object>(0);\n");
        methods.ShouldContain("if (value0 is global::System.DBNull)\n");
        methods.ShouldContain("(global::App.Setting.FromDatabase(value0))");
    }

    // SqlClient reads date and time as DateOnly and TimeOnly when asked, so the override to either is no foreign type,
    // and converters between it and string do not touch a date or time column.
    [Fact]
    public void RunSqlServer_DateOnlyAndTimeOnlyOverridesWithConvertersOfString_ReadThemAsTheDriverDoes()
    {
        const string Source = """
            using System;
            using System.Globalization;
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Sample;

                public static class IsoText
                {
                    [SqlSourceConverter]
                    public static DateOnly ToDate(string value) => DateOnly.Parse(value, CultureInfo.InvariantCulture);

                    [SqlSourceConverter]
                    public static string FromDate(DateOnly value) => value.ToString("O", CultureInfo.InvariantCulture);

                    [SqlSourceConverter]
                    public static TimeOnly ToTime(string value) => TimeOnly.Parse(value, CultureInfo.InvariantCulture);

                    [SqlSourceConverter]
                    public static string FromTime(TimeOnly value) => value.ToString("O", CultureInfo.InvariantCulture);
                }
            }
            """;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: date=System.DateOnly\n-- type-override: time=System.TimeOnly\n-- name: FindBorn\n"
                + "SELECT born, woke FROM users WHERE born = @born AND woke = @woke;\n"
        );
        var date = TestSidecars.SqlServer("date", 3, 10);
        var time = TestSidecars.SqlServer("time", 5, 16, 7);

        var run = MethodRuns.RunSqlServer(
            file,
            [
                MethodRuns.SqlServerEntry(
                    file,
                    "FindBorn",
                    [TestSidecars.Parameter(0, "born", date, false), TestSidecars.Parameter(0, "woke", time, false)],
                    [TestSidecars.Column(0, "born", date), TestSidecars.Column(0, "woke", time)]
                ),
            ],
            Source
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(
            "(reader.GetFieldValue<global::System.DateOnly>(0), reader.GetFieldValue<global::System.TimeOnly>(1))"
        );
        methods.ShouldContain("parameter.Value = parameters.Born;\n");
        methods.ShouldContain("parameter.Value = parameters.Woke;\n");
        methods.ShouldNotContain("IsoText");
    }

    // A converter whose argument may be null is the edge of the type without its ?, and is called with the value,
    // which converts to its argument's type.
    [Fact]
    public void Run_WriteConverterWhoseArgumentMayBeNull_IsUsed()
    {
        const string Source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Sample;

                public readonly record struct UserId(long Value);

                public sealed record Email(string Value);

                public static class Conversions
                {
                    [SqlSourceConverter]
                    public static long FromUserId(UserId? id) => id?.Value ?? 0;

                    [SqlSourceConverter]
                    public static string FromEmail(Email? email) => email?.Value ?? string.Empty;
                }
            }
            """;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: int8=App.UserId\n-- type-override: public.email=App.Email\n-- name: DeleteUser\n"
                + "DELETE FROM users WHERE id = @id OR email = @email OR id = ANY(@ids);\n"
        );

        var run = MethodRuns.Run(
            file,
            [
                Entry(
                    file,
                    "DeleteUser",
                    [
                        Parameter("id", Catalog("int8"), nullable: false),
                        Parameter("email", Email, nullable: false),
                        Parameter("ids", ArrayOf(Catalog("int8"), "_int8"), nullable: false),
                    ],
                    null
                ),
            ],
            Source
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain("parameter.TypedValue = global::App.Conversions.FromUserId(parameters.Id);\n");
        methods.ShouldContain(
            "parameter.TypedValue = parameters.Email is { } value ? global::App.Conversions.FromEmail(value) : null;\n"
        );
        methods.ShouldContain(
            "value ? global::System.Array.ConvertAll<global::App.UserId, long>(value as global::App.UserId[] ?? "
                + "global::System.Linq.Enumerable.ToArray(value), "
                + "static element => global::App.Conversions.FromUserId(element))"
        );
    }

    private static string SourceWith(params string[] converters) =>
        EmailSource.Replace("CONVERTERS", string.Join("\n\n        ", converters), StringComparison.Ordinal);
}
