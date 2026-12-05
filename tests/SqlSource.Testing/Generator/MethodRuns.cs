using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using SqlSource.Generation;
using SqlSource.Generation.Methods;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Testing.Snapshot;
using OutputKind = SqlSource.Settings.OutputKind;

namespace SqlSource.Testing.Generator;

// The harness of the method tests of tests/SqlSource.Tests/Generator/: a run at Methods, under postgres on Npgsql 10 or
// under mssql on SqlClient 7, the entries written for a query's current hash, and the methods the generator gave.
//
// Like the other files of this folder, it stays within Roslyn 4.14.0, since tests/SqlSource.Tests.RoslynFloor
// references this library.
internal static class MethodRuns
{
    // The source most method tests run on: one public type that claims the queries, whose methods go into the
    // extension class SampleExtensions.
    public const string Source = ModelRuns.Source;

    // The name of the file of Source's methods.
    public const string MethodsFile = "App.Sample-Methods.g.cs";

    // The source and the file with its sidecar of these entries, at Methods under postgres, on Npgsql 10 unless the
    // references are given.  The output and the dialect are the project's settings file, with the entries of settings,
    // a JSON object, over them, and the other files are the run's beside the file and its sidecar.
    public static GeneratorRun Run(
        SqlFile file,
        SidecarEntry[] entries,
        string source = Source,
        MetadataReference[]? references = null,
        string dialect = "postgres",
        LanguageVersion languageVersion = LanguageVersion.CSharp12,
        string? settings = null,
        SqlFile[]? otherFiles = null
    ) =>
        GeneratorHarness.Run(
            OutputKind.Methods,
            [new SourceFile(GeneratorHarness.SourcePath, source)],
            [file, Sidecars.Of(file, entries), .. otherFiles ?? []],
            languageVersion: languageVersion,
            references: references ?? [NpgsqlReferences.Npgsql10],
            dialect: dialect,
            settings: settings
        );

    // The source and these files, each sidecar among them, at Methods under postgres on Npgsql 10: the run of a test
    // with more than one file.
    public static GeneratorRun Run(string source, params SqlFile[] files) =>
        GeneratorHarness.Run(
            OutputKind.Methods,
            [new SourceFile(GeneratorHarness.SourcePath, source)],
            files,
            references: [NpgsqlReferences.Npgsql10],
            dialect: "postgres"
        );

    // The first of the files, a .sql file, with its sidecar, and the others, at Methods under postgres on Npgsql 10, on
    // App.Sample, with the generator parameters of the project's settings file.  The entry of ListUsers has the rows id
    // and name, or none.
    public static GeneratorRun ListUsers(SqlFile[] files, string? generatorParameters, bool hasRows = true)
    {
        var file = files[0];
        SidecarColumn[]? rows = hasRows
            ? [ModelRuns.Column("id"), ModelRuns.Column("name", ModelRuns.Text, nullable: true)]
            : null;

        return GeneratorHarness.Run(
            OutputKind.Methods,
            [new SourceFile(GeneratorHarness.SourcePath, Source)],
            [.. files, Sidecars.Of(file, ModelRuns.Entry(file, "ListUsers", [], rows))],
            references: [NpgsqlReferences.Npgsql10],
            generatorParameters: generatorParameters,
            dialect: "postgres"
        );
    }

    // The one method the run planned for App.Sample.
    public static QueryMethod SingleMethod(GeneratorRun run) =>
        StepOutputs.Single<TypeMethods>(run, TrackingNames.TypeMethods).Methods.ShouldHaveSingleItem();

    // The first Run under mssql, on SqlClient 7 unless the references are given.
    public static GeneratorRun RunSqlServer(
        SqlFile file,
        SidecarEntry[] entries,
        string source = Source,
        MetadataReference[]? references = null,
        string? settings = null,
        SqlFile[]? otherFiles = null
    ) =>
        Run(
            file,
            entries,
            source,
            references ?? [SqlClientReferences.SqlClient7],
            "mssql",
            settings: settings,
            otherFiles: otherFiles
        );

    // An entry of an mssql query for its current hash: with rows when it has columns, and without when they are null.
    // The parameters and columns are numbered by their place.
    public static SidecarEntry SqlServerEntry(
        SqlFile file,
        string name,
        SidecarParameter[] parameters,
        SidecarColumn[]? columns
    ) =>
        TestSidecars.Entry(
            name,
            Sidecars.HashOf(file, name, SqlDialect.SqlServer),
            SidecarValues.Engine.SqlServer,
            "main",
            "17.0",
            columns is null ? SidecarResultKind.None : SidecarResultKind.Rows,
            parameters: [.. parameters.Select((parameter, ordinal) => parameter with { Ordinal = ordinal })],
            columns: columns?.Select((column, ordinal) => column with { Ordinal = ordinal }).ToArray()
        );

    // An entry of a mysql or mariadb query, by the engine's name and the dialect the file is read by, for its current
    // hash: with rows when it has columns, and without when they are null.  The parameters and columns are numbered by
    // their place.
    public static SidecarEntry FamilyEntry(
        string engine,
        SqlDialect dialect,
        SqlFile file,
        string name,
        SidecarParameter[] parameters,
        SidecarColumn[]? columns
    ) =>
        TestSidecars.Entry(
            name,
            Sidecars.HashOf(file, name, dialect),
            engine,
            "main",
            engine == SidecarValues.Engine.MySql ? "8.4.3" : "11.4.2",
            columns is null ? SidecarResultKind.None : SidecarResultKind.Rows,
            parameters: [.. parameters.Select((parameter, ordinal) => parameter with { Ordinal = ordinal })],
            columns: columns?.Select((column, ordinal) => column with { Ordinal = ordinal }).ToArray()
        );

    // The source of RunTokenNamed: App.Sample, and App.UserId with its converters, which int4 is read and bound as.
    private const string TokenSource = """
        using SqlSource;

        namespace App
        {
            [SqlSourceGenerate(Source = ".")]
            public partial class Sample;

            public readonly record struct UserId(int Value)
            {
                [SqlSourceConverter]
                public static UserId FromDatabase(int value) => new(value);

                [SqlSourceConverter]
                public static int ToDatabase(UserId id) => id.Value;
            }
        }
        """;

    // Four queries whose token has the name, beside a parameter that can be null, an array and a list with a null
    // test, each bound through a converter, each with its collection method: Probe reads many rows, ProbeOne one and
    // ProbeStream streams its rows, each into a model of a column read through a converter and an array read through it
    // element by element, and ProbeCount counts them, so that the token sits beside every local, local function and
    // lambda's parameter a method can have.  Under the method-type given, the file's, ProbeStream, which a synchronous
    // method never is, stays asynchronous.
    public static GeneratorRun RunTokenNamed(string token, LanguageVersion languageVersion, string methodType = "async")
    {
        var where = "}} WHERE id = @id OR id = ANY(@ids) OR (@members IS NULL OR id IN @members);\n";
        var tokenMarker = "-- token: {{" + token + ":users}}\n";
        var body = tokenMarker + "SELECT id, ids FROM {{" + token + where;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- type-override: int4=App.UserId\n-- generator: collection-method method-type="
                + methodType
                + "\n-- name: Probe\n"
                + body
                + "-- name: ProbeOne -> one\n"
                + body
                + "-- name: ProbeStream\n-- collection-type: IAsyncEnumerable\n-- generator: method-type=async\n"
                + body
                + "-- name: ProbeCount -> rowcount\n"
                + tokenMarker
                + "UPDATE {{"
                + token
                + "}} SET id = id"
                + where[2..]
        );
        var ids = ModelRuns.ArrayOf(ModelRuns.Int4, "_int4");
        SidecarParameter[] parameters =
        [
            ModelRuns.Parameter("id", nullable: true),
            ModelRuns.Parameter("ids", ids, nullable: false),
            ModelRuns.Parameter("members"),
        ];
        SidecarColumn[] columns = [ModelRuns.Column("id"), ModelRuns.Column("ids", ids)];
        return Run(
            file,
            [
                ModelRuns.Entry(file, "Probe", parameters, columns),
                ModelRuns.Entry(file, "ProbeOne", parameters, columns),
                ModelRuns.Entry(file, "ProbeStream", parameters, columns),
                ModelRuns.Entry(file, "ProbeCount", parameters, null),
            ],
            TokenSource,
            languageVersion: languageVersion
        );
    }

    // A streaming query under mssql, on SqlClient 7, whose token has the name, beside a parameter, and a query whose
    // collection method begins its transaction at a level: SQL Server's iterator has locals of its own, the flag of a
    // row being yielded among them, and its collection method the session's isolation level and the command that reads
    // and restores it, which RunTokenNamed's run has not.  Under the method-type given, the file's, ProbeStream stays
    // asynchronous.
    public static GeneratorRun RunSqlServerTokenNamed(
        string token,
        LanguageVersion languageVersion,
        string methodType = "async"
    )
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- generator: method-type="
                + methodType
                + "\n\n-- name: ProbeStream\n-- collection-type: IAsyncEnumerable\n-- generator: method-type=async\n"
                + "-- token: {{"
                + token
                + ":users}}\nSELECT id FROM {{"
                + token
                + "}} WHERE id = @id;\n"
                + "-- name: ProbeLevel -> rowcount\n-- generator: collection-method transaction=serializable\n"
                + "-- token: {{"
                + token
                + ":users}}\nUPDATE {{"
                + token
                + "}} SET id = id WHERE id = @id;\n"
        );
        var stream = SqlServerEntry(
            file,
            "ProbeStream",
            [TestSidecars.Parameter(0, "id", TestSidecars.SqlServer())],
            [TestSidecars.Column(0, "id", TestSidecars.SqlServer())]
        );
        var level = SqlServerEntry(
            file,
            "ProbeLevel",
            [TestSidecars.Parameter(0, "id", TestSidecars.SqlServer())],
            null
        );
        return Run(
            file,
            [stream, level],
            references: [SqlClientReferences.SqlClient7],
            dialect: "mssql",
            languageVersion: languageVersion
        );
    }

    // The source of the runs of ParameterKinds: App.Sample, and App.UserId with its converters of long.
    public const string KindsSource = """
        using SqlSource;

        namespace App
        {
            [SqlSourceGenerate(Source = ".")]
            public partial class Sample;

            public readonly record struct UserId(long Value)
            {
                [SqlSourceConverter]
                public static UserId FromDatabase(long value) => new(value);

                [SqlSourceConverter]
                public static long ToDatabase(UserId id) => id.Value;
            }
        }
        """;

    // The marker that converts the parameter "converted" of ParameterKinds, an int8, through App.UserId.
    public const string KindsOverride = "-- type-override: int8=App.UserId\n";

    // A parameter's type of each kind that PostgreSQL binds, by the name of its kind, with the bindName the tool writes
    // for it and the canonical name the method binds it by: a base type, an array, an enum, a domain, a range, a
    // multirange, and an int8 converted under KindsOverride.
    public static readonly (string Kind, PostgresType Type, string DataTypeName)[] ParameterKinds =
    [
        ("base", ModelRuns.Int4 with { BindName = "integer" }, "pg_catalog.int4"),
        ("array", ModelRuns.ArrayOf(ModelRuns.Int4, "_int4") with { BindName = "integer[]" }, "pg_catalog._int4"),
        (
            "enum",
            TestSidecars.Postgres(
                name: "mood",
                kind: SidecarValues.Kind.Enum,
                schema: "public",
                internalName: "mood",
                labels: ["happy", "sad"],
                bindName: "public.mood"
            ),
            "public.mood"
        ),
        (
            "domain",
            TestSidecars.Postgres(
                name: "email",
                kind: SidecarValues.Kind.Domain,
                schema: "public",
                internalName: "email",
                baseType: ModelRuns.Text,
                bindName: "public.email"
            ),
            "public.email"
        ),
        ("range", Int4Range with { BindName = "int4range" }, "pg_catalog.int4range"),
        (
            "multirange",
            TestSidecars.Postgres(
                name: "int4multirange",
                kind: SidecarValues.Kind.Multirange,
                internalName: "int4multirange",
                subtype: Int4Range,
                bindName: "int4multirange"
            ),
            "pg_catalog.int4multirange"
        ),
        ("converted", ModelRuns.Catalog("int8") with { Name = "bigint", BindName = "bigint" }, "pg_catalog.int8"),
    ];

    // The type int4range, as a multirange nests it, without a bindName.
    private static PostgresType Int4Range =>
        TestSidecars.Postgres(
            name: "int4range",
            kind: SidecarValues.Kind.Range,
            internalName: "int4range",
            subtype: ModelRuns.Int4
        );
}
