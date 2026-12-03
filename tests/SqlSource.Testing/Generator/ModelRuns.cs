using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using SqlSource.Generation;
using SqlSource.Generation.Models;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Testing.Snapshot;
using OutputKind = SqlSource.Settings.OutputKind;

namespace SqlSource.Testing.Generator;

// The harness of the model tests of tests/SqlSource.Tests/Generator/: a run at Models under postgres on Npgsql 10, the
// entries written for a query's current hash, and the models the generator gave.
//
// Like the other files of this folder, it stays within Roslyn 4.14.0, since tests/SqlSource.Tests.RoslynFloor
// references this library.
internal static class ModelRuns
{
    // The source most model tests run on: one type that claims the queries.
    public const string Source = """
        using SqlSource;

        namespace App
        {
            [SqlSourceGenerate(Source = ".")]
            public partial class Sample;
        }
        """;

    // The file of the model of GetUser's rows, in the namespace App.
    public const string GetUserDtoFile = "App.GetUserDto-Model.g.cs";

    // A model's file ends in -Model.g.cs, with a hash before .g.cs when its name is made unique.
    private const string ModelMark = "-Model.";

    // The type integer, which a parameter or column has unless another is given.
    public static readonly PostgresType Int4 = TestSidecars.Postgres(name: "integer", internalName: "int4");

    // The type text.
    public static readonly PostgresType Text = TestSidecars.Postgres(name: "text", internalName: "text");

    // The source and files at Models under postgres, on Npgsql 10 unless the references are given.  The output and the
    // dialect are the project's settings file, with the entries of settings, a JSON object, over them.
    public static GeneratorRun Run(
        string source,
        SqlFile[] files,
        string? settings = null,
        MetadataReference[]? references = null
    ) =>
        GeneratorHarness.Run(
            OutputKind.Models,
            [new SourceFile(GeneratorHarness.SourcePath, source)],
            files,
            references: references ?? [NpgsqlReferences.Npgsql10],
            dialect: "postgres",
            settings: settings
        );

    // The file with its sidecar of these entries, run on Source.
    public static GeneratorRun Run(SqlFile file, params SidecarEntry[] entries) => Run(file, entries, null);

    // The same with the settings, a JSON object, in the project's settings file.
    public static GeneratorRun Run(SqlFile file, SidecarEntry[] entries, string? settings) =>
        Run(Source, [file, Sidecars.Of(file, entries)], settings);

    // The file with its sidecar of these entries, run on Source, which fails the test unless it compiles with no
    // warning in the generated code, whatever its diagnostics.
    public static GeneratorRun CleanRun(SqlFile file, params SidecarEntry[] entries)
    {
        var run = Run(file, entries);
        _ = run.Problems();
        return run;
    }

    // An entry of the query for its current hash: with rows when it has columns, and without when they are null.  The
    // parameters and columns are numbered by their place.
    public static SidecarEntry Entry(
        SqlFile file,
        string name,
        SidecarParameter[] parameters,
        SidecarColumn[]? columns,
        SidecarTable? matchesTable = null
    ) =>
        TestSidecars.Entry(
            name,
            Sidecars.HashOf(file, name, SqlDialect.PostgreSql),
            "postgres",
            "main",
            "18.0",
            columns is null ? SidecarResultKind.None : SidecarResultKind.Rows,
            matchesTable: matchesTable,
            parameters: [.. parameters.Select((parameter, ordinal) => parameter with { Ordinal = ordinal })],
            columns: columns?.Select((column, ordinal) => column with { Ordinal = ordinal }).ToArray()
        );

    // The entry of a query GetUser, or the name, with the parameter id and the column id, both int4: in the file, or
    // GeneratorHarness.UsersFile.
    public static SidecarEntry UserEntry(SqlFile? file = null, string name = "GetUser") =>
        Entry(file ?? GeneratorHarness.UsersFile, name, [Parameter("id")], [Column("id")]);

    // A parameter of the name, of int4 unless a type is given, and with its nullability unsaid unless given.
    public static SidecarParameter Parameter(string name, PostgresType? type = null, bool? nullable = null) =>
        TestSidecars.Parameter(0, name, type ?? Int4, nullable);

    // A column of the name, of int4 and not null unless a type or nullability is given.
    public static SidecarColumn Column(
        string name,
        PostgresType? type = null,
        bool? nullable = false,
        SidecarOrigin? origin = null,
        bool? identity = null,
        bool? computed = null
    ) => TestSidecars.Column(0, name, type ?? Int4, nullable, origin: origin, identity: identity, computed: computed);

    // A type of pg_catalog, by its internal name, which is also its name, of the kind given and with the subtype of a
    // range.
    public static PostgresType Catalog(
        string internalName,
        string kind = SidecarValues.Kind.Base,
        PostgresType? subtype = null
    ) => TestSidecars.Postgres(name: internalName, kind: kind, internalName: internalName, subtype: subtype);

    // The array of the element, in its schema, under the name the database gives it.
    public static PostgresType ArrayOf(PostgresType element, string internalName) =>
        TestSidecars.Postgres(
            name: element.Name + "[]",
            kind: SidecarValues.Kind.Array,
            schema: element.Schema,
            internalName: internalName,
            element: element
        );

    // The files of the models the generator added, by name.
    public static string[] ModelFiles(GeneratorRun run) =>
        [
            .. run
                .Sources.Keys.Where(name => name.Contains(ModelMark, StringComparison.Ordinal))
                .OrderBy(name => name, StringComparer.Ordinal),
        ];

    // What the step of the models gave for the one file of the run.
    public static FileModels ModelsOf(GeneratorRun run) =>
        StepOutputs.Single<FileModels>(run, TrackingNames.FileModels);
}
