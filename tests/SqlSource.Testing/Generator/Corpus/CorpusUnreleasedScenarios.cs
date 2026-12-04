using System;
using System.Collections.Generic;
using System.Globalization;
using SqlSource.Parsing;

namespace SqlSource.Testing.Generator.Corpus;

// The part of the golden corpus of query methods that records what a `mysql` and a `mariadb` file give while the
// engines are not released: two cases outside the engines' rows, `unreleased-off/mysql` and `unreleased-off/mariadb`,
// each one run with no MSBuild property.  They hold the output of the commit that added them, so that no later change
// to the build switch for the unreleased engines changes it.  QueryMethodCorpus.cs lists the cases.
//
// Like the other files of this folder, it stays within Roslyn 4.14.0, since tests/SqlSource.Tests.RoslynFloor
// references this library.
internal static partial class QueryMethodCorpus
{
    // The cases outside the engines' rows, each with its golden file under `unreleased-off/`.
    public static IReadOnlyList<(string Name, Func<GeneratorRun> Run)> UnreleasedOff { get; } =
    [
        ("unreleased-off/mysql", () => UnreleasedOffRun("mysql", SqlDialect.MySql)),
        ("unreleased-off/mariadb", () => UnreleasedOffRun("mariadb", SqlDialect.MariaDb)),
    ];

    // One type for each output, each claiming its own folder or file of two queries, read under the dialect, and a
    // file at Models/ that its header reads as postgres.
    private const string UnreleasedSource = """
        using SqlSource;

        namespace App
        {
            [SqlSourceGenerate(Source = "SqlQueries.sql")]
            public partial class SqlQueries;

            [SqlSourceGenerate(Source = "Models")]
            public partial class ModelQueries;

            [SqlSourceGenerate(Source = "MethodQueries.sql")]
            public partial class MethodQueries;

            [SqlSourceGenerate(Source = "RepositoryQueries.sql")]
            public partial class RepositoryQueries(string connectionString);
        }
        """;

    private static GeneratorRun UnreleasedOffRun(string engineName, SqlDialect dialect)
    {
        // The keys of the sql file's header that only PostgreSQL reads.
        var sql = new SqlFile(
            GeneratorHarness.PathOf("SqlQueries.sql"),
            "-- output: sql\n-- type-override: int4=long\n-- type-override: text[]=string[]\n\n"
                + "-- name: GetUser\nSELECT id, name FROM users WHERE id = @id;\n\n"
                + "-- name: ListUsers\nSELECT id, name FROM users;\n"
        );
        var models = new SqlFile(
            GeneratorHarness.PathOf("Models/UserQueries.sql"),
            "-- output: models\n\n"
                + "-- name: GetUser -> one\nSELECT id, name FROM users WHERE id = @id;\n\n"
                + "-- name: ListUsers\nSELECT id, name FROM users;\n"
        );

        // A parameter written in two spellings, and a list parameter under NOT inside an aggregate.
        var methods = new SqlFile(
            GeneratorHarness.PathOf("MethodQueries.sql"),
            "-- output: methods\n\n"
                + "-- name: FindUser -> one\nSELECT id, name FROM users WHERE id = @id OR parent_id = @Id;\n\n"
                + "-- name: CountOutside\nSELECT SUM(CASE WHEN NOT (id IN (@ids)) THEN 1 END) FROM users;\n"
        );
        var repository = new SqlFile(
            GeneratorHarness.PathOf("RepositoryQueries.sql"),
            "-- output: repository\n\n"
                + "-- name: GetUser -> one\nSELECT id, name FROM users WHERE id = @id;\n\n"
                + "-- name: ListUsers\nSELECT id, name FROM users;\n"
        );
        var postgres = new SqlFile(
            GeneratorHarness.PathOf("Models/PostgresQueries.sql"),
            "-- dialect: postgres\n-- output: models\n\n"
                + "-- name: GetAccount -> one\nSELECT id, name FROM users WHERE id = @id;\n"
        );
        return GeneratorHarness.Run(
            output: null,
            // The run needs a driver, and the files hold no query that a driver is chosen for.
            [new SourceFile(GeneratorHarness.SourcePath, UnreleasedSource)],
            [
                sql,
                models,
                UnreleasedSidecar(models, "GetUser", dialect, engineName),
                methods,
                repository,
                postgres,
                UnreleasedSidecar(postgres, "GetAccount", SqlDialect.PostgreSql, engineName),
            ],
            references: [NpgsqlReferences.Npgsql10],
            dialect: engineName
        );
    }

    // The sidecar of the file with one entry of its first query, written by hand, as a person would keep one a
    // describer of the engine would write: `engine` the name given, no `describerRevision`, `toolVersion` `0.1.0`,
    // and type objects that hold `name` alone.  Sidecars.HandEdited cannot write it: it fixes the tool version to this
    // build's, writes the type records of PostgreSQL and SQL Server, and gives an entry its engine's revision.  The
    // hash is the query's under the dialect the file is read by.
    private static SqlFile UnreleasedSidecar(SqlFile file, string query, SqlDialect dialect, string engineName)
    {
        var hash = Sidecars.HashOf(file, query, dialect);
        return Sidecars.Raw(
            file,
            string.Format(
                CultureInfo.InvariantCulture,
                """
                {{
                    "formatVersion": 1,
                    "toolVersion": "0.1.0",
                    "queries": {{
                        "{2}": {{
                            "hash": "{0}",
                            "toolVersion": "0.1.0",
                            "database": "main",
                            "engine": "{1}",
                            "serverVersion": "8.4.3",
                            "resultKind": "rows",
                            "parameters": [
                                {{ "ordinal": 0, "name": "id", "type": {{ "name": "int" }}, "nullable": false }}
                            ],
                            "columns": [
                                {{ "ordinal": 0, "name": "id", "type": {{ "name": "int" }}, "nullable": false }},
                                {{ "ordinal": 1, "name": "name", "type": {{ "name": "varchar" }}, "nullable": true }}
                            ]
                        }}
                    }}
                }}
                """,
                hash,
                engineName,
                query
            )
        );
    }
}
