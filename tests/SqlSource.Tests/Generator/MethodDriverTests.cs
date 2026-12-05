// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Testing.Generator;
using SqlSource.Testing.Snapshot;
using Xunit;
using static SqlSource.Testing.Generator.ModelRuns;
using OutputKind = SqlSource.Settings.OutputKind;

namespace SqlSource.Tests.Generator;

// The driver a query's method needs: without it, SQLSRC273 once for the project and engine; below the floor,
// SQLSRC247 or SQLSRC267.  Either way the models are emitted and no method is.  Each run is at Methods, but the
// repository's, which is at Repository.
public sealed class MethodDriverTests
{
    private static readonly SqlFile Users = new(
        GeneratorHarness.UsersPath,
        "-- name: GetUser\nSELECT id FROM users;\n-- name: ListUsers\nSELECT id FROM users;\n"
    );

    private static readonly SidecarEntry[] PostgresEntries =
    [
        Entry(Users, "GetUser", [], [Column("id")]),
        Entry(Users, "ListUsers", [], [Column("id")]),
    ];

    private static readonly SidecarEntry[] SqlServerEntries =
    [
        MethodRuns.SqlServerEntry(Users, "GetUser", [], [TestSidecars.Column(0, "id", TestSidecars.SqlServer())]),
        MethodRuns.SqlServerEntry(Users, "ListUsers", [], [TestSidecars.Column(0, "id", TestSidecars.SqlServer())]),
    ];

    private const string PostgresNotReferenced =
        "SQLSRC273 (1,1)-(1,1): A query for PostgreSQL has the output methods or repository, and this project does not "
        + "reference Npgsql, which its method needs.  Reference Npgsql, or set the output to models.";

    private const string SqlServerNotReferenced =
        "SQLSRC273 (1,1)-(1,1): A query for SQL Server has the output methods or repository, and this project does not "
        + "reference Microsoft.Data.SqlClient, which its method needs.  Reference Microsoft.Data.SqlClient, or set the "
        + "output to models.";

    [Fact]
    public void Run_PostgresMethodsWithoutNpgsql_IsSqlsrc273OnceAndModelsAreEmitted()
    {
        var run = MethodRuns.Run(Users, PostgresEntries, references: []);

        run.Problems().ShouldBe([PostgresNotReferenced]);
        run.Sources.Keys.ShouldContain(GetUserDtoFile);
        run.Sources.Keys.ShouldContain("App.ListUsersDto-Model.g.cs");
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    [Fact]
    public void Run_SqlServerMethodsWithoutSqlClient_IsSqlsrc273OnceAndModelsAreEmitted()
    {
        var run = MethodRuns.RunSqlServer(Users, SqlServerEntries, references: []);

        run.Problems().ShouldBe([SqlServerNotReferenced]);
        run.Sources.Keys.ShouldContain(GetUserDtoFile);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    // MySqlConnector is the driver of both engines of the family.  The query reads no rows and takes no parameter, so
    // nothing of it needs a type of the family.
    [Theory]
    [InlineData("mysql", (int)SqlDialect.MySql, "MySQL")]
    [InlineData("mariadb", (int)SqlDialect.MariaDb, "MariaDB")]
    public void Run_MySqlFamilyMethodsWithoutMySqlConnector_IsSqlsrc273NamingIt(
        string engine,
        int dialect,
        string database
    )
    {
        var deletes = new SqlFile(GeneratorHarness.UsersPath, "-- name: DeleteUsers -> rowcount\nDELETE FROM users;\n");
        var entry = Sidecars.Entry("DeleteUsers", Sidecars.HashOf(deletes, "DeleteUsers", (SqlDialect)dialect), engine);

        var run = GeneratorHarness.Run(
            OutputKind.Methods,
            [new SourceFile(GeneratorHarness.SourcePath, MethodRuns.Source)],
            [deletes, Sidecars.Of(deletes, entry)],
            references: [],
            dialect: engine,
            properties: new Dictionary<string, string?> { [UnreleasedEngines.PropertyName] = "true" }
        );

        run.Problems()
            .ShouldBe([
                $"SQLSRC273 (1,1)-(1,1): A query for {database} has the output methods or repository, and this "
                    + "project does not reference MySqlConnector, which its method needs.  Reference MySqlConnector, "
                    + "or set the output to models.",
            ]);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    // With MySqlConnector referenced, a query of the family that reads an int and a string by an int and a string
    // parameter gets its method, which compiles, binds by value and names no type of the driver.
    [Theory]
    [InlineData("mysql", (int)SqlDialect.MySql)]
    [InlineData("mariadb", (int)SqlDialect.MariaDb)]
    public void Run_MySqlFamilyMethodsWithMySqlConnector_CompilesTheMethod(string engine, int dialect)
    {
        var users = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetUser\nSELECT id, name FROM users WHERE id = @id AND name = @name;\n"
        );
        var varchar = TestSidecars.MySql("varchar(100)", length: 100);
        var entry = TestSidecars.Entry(
            "GetUser",
            Sidecars.HashOf(users, "GetUser", (SqlDialect)dialect),
            engine,
            "main",
            "8.4.7",
            parameters:
            [
                TestSidecars.Parameter(0, "id", TestSidecars.MySql()),
                TestSidecars.Parameter(1, "name", varchar),
            ],
            columns: [TestSidecars.Column(0, "id", TestSidecars.MySql()), TestSidecars.Column(1, "name", varchar)]
        );

        var run = GeneratorHarness.Run(
            OutputKind.Methods,
            [new SourceFile(GeneratorHarness.SourcePath, MethodRuns.Source)],
            [users, Sidecars.Of(users, entry)],
            references: [MySqlConnectorReferences.MySqlConnector3],
            dialect: engine,
            properties: new Dictionary<string, string?> { [UnreleasedEngines.PropertyName] = "true" }
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(" GetUser(\n");
        methods.ShouldContain("parameter.Value = parameters.Id;\n");
        methods.ShouldNotContain("MySqlConnector");
    }

    // A repository's method runs on the driver too.
    [Fact]
    public void Run_PostgresRepositoryWithoutNpgsql_IsSqlsrc273()
    {
        var run = RepositoryRuns.Run(
            Users,
            PostgresEntries,
            "using SqlSource;\n\nnamespace App\n{\n    [SqlSourceGenerate(Source = \".\")]\n"
                + "    public partial class Sample(string connectionString);\n}\n",
            references: []
        );

        run.Problems().ShouldBe([PostgresNotReferenced]);
        run.Sources.Keys.ShouldContain(GetUserDtoFile);

        // The file holds the type's interface alone, empty, which names no type of the driver.
        run.Sources[MethodRuns.MethodsFile].ShouldContain("    public partial interface ISample\n    {\n    }\n");
        run.Sources[MethodRuns.MethodsFile].ShouldNotContain(" async ");
        run.Sources[MethodRuns.MethodsFile].ShouldNotContain("Npgsql");
    }

    // A dialect the describer does not know has no entry and no method, so it needs no driver: SQLSRC209 alone.
    [Fact]
    public void Run_AnsiMethodsWithoutDrivers_IsSqlsrc209AndNotSqlsrc273()
    {
        var run = MethodRuns.Run(Users, [], references: [], dialect: "ansi");

        run.Diagnostics.ShouldNotContain(diagnostic => diagnostic.StartsWith("SQLSRC273", StringComparison.Ordinal));
        run.Diagnostics.Count(diagnostic => diagnostic.StartsWith("SQLSRC209", StringComparison.Ordinal)).ShouldBe(1);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    // Once for each engine whose queries need a driver the project does not reference.
    [Fact]
    public void Run_MethodsOfBothEnginesWithNeitherDriver_IsSqlsrc273OnceForEach()
    {
        var orders = new SqlFile(
            GeneratorHarness.PathOf("Orders.sql"),
            "-- dialect: mssql\n-- name: GetOrder\nSELECT id FROM orders;\n"
        );
        var ordersEntry = MethodRuns.SqlServerEntry(
            orders,
            "GetOrder",
            [],
            [TestSidecars.Column(0, "id", TestSidecars.SqlServer())]
        );

        var run = GeneratorHarness.Run(
            OutputKind.Methods,
            [new SourceFile(GeneratorHarness.SourcePath, MethodRuns.Source)],
            [Users, Sidecars.Of(Users, PostgresEntries), orders, Sidecars.Of(orders, ordersEntry)],
            references: [],
            dialect: "postgres"
        );

        run.Diagnostics.ShouldBe([PostgresNotReferenced, SqlServerNotReferenced]);
        run.CompilationErrors.ShouldBeEmpty();
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    [Fact]
    public void Run_TwoTypesOfOneEngineWithoutTheDriver_IsSqlsrc273Once()
    {
        const string Source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class First;

                [SqlSourceGenerate(Source = ".")]
                public partial class Second;
            }
            """;

        var run = MethodRuns.Run(Users, PostgresEntries, Source, references: []);

        run.Diagnostics.ShouldBe([PostgresNotReferenced]);
        run.CompilationErrors.ShouldBeEmpty();
    }

    [Fact]
    public void Run_NpgsqlBelowTheFloor_GivesNoMethod()
    {
        var driver = NpgsqlReferences.Synthetic("7.0.4", slimBuilder: false, cube: false);

        var run = MethodRuns.Run(Users, PostgresEntries, references: [driver]);

        run.Problems()
            .ShouldBe([
                "SQLSRC247 (1,1)-(1,1): This project references Npgsql 7.0.4, and SqlSource needs Npgsql 8.0 or later, "
                    + "so no query method is generated.  Update the package.",
            ]);
        run.Sources.Keys.ShouldContain(GetUserDtoFile);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }

    [Fact]
    public void Run_SqlClientBelowTheFloor_GivesNoMethod()
    {
        var run = MethodRuns.RunSqlServer(Users, SqlServerEntries, references: [SqlClientReferences.SqlClient60]);

        run.Problems()
            .ShouldBe([
                "SQLSRC267 (1,1)-(1,1): This project references Microsoft.Data.SqlClient 6.0.5, and SqlSource needs "
                    + "Microsoft.Data.SqlClient 6.1 or later, so no query method is generated.  Update the package.",
            ]);
        run.Sources.Keys.ShouldContain(GetUserDtoFile);
        run.Sources.Keys.ShouldNotContain(MethodRuns.MethodsFile);
    }
}
