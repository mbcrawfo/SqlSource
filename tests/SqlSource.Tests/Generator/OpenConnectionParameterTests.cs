// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using Shouldly;
using SqlSource.Testing.Generator;
using Xunit;

namespace SqlSource.Tests.Generator;

// The generator parameter open-connection: carried to the query's method as QueryMethod.OpensConnection, true unless it
// is off.
public sealed class OpenConnectionParameterTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("open-connection", true)]
    [InlineData("open-connection=default", true)]
    [InlineData("open-connection=off", false)]
    [InlineData("OPEN-CONNECTION=OFF", false)]
    public void Run_OpenConnection_ReachesTheMethodAsOpensConnection(string? parameter, bool expected)
    {
        var run = MethodRuns.ListUsers([File(parameter)], null);

        run.ShouldBeClean();
        MethodRuns.SingleMethod(run).OpensConnection.ShouldBe(expected);
    }

    // The project leaves every connection to the caller, and the query opens its own again.
    [Fact]
    public void Run_OpenConnectionOffInTheSettingsFile_IsOverriddenByTheQuery()
    {
        var run = MethodRuns.ListUsers([File("open-connection=on")], "open-connection=off");

        run.ShouldBeClean();
        MethodRuns.SingleMethod(run).OpensConnection.ShouldBeTrue();
    }

    [Fact]
    public void Run_OpenConnectionOffInTheSettingsFile_ReachesTheMethod()
    {
        var run = MethodRuns.ListUsers([File(null)], "open-connection=off");

        run.ShouldBeClean();
        MethodRuns.SingleMethod(run).OpensConnection.ShouldBeFalse();
    }

    // A repository that is a struct captures its source for the iterator, which the check reads in it.
    [Fact]
    public void Run_OpenConnectionOffInAStructRepositoryThatStreams_Compiles()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: ListUsers\n-- generator: open-connection=off\n-- collection-type: IAsyncEnumerable\n"
                + "SELECT id, name FROM users;\n"
        );

        var run = RepositoryRuns.Run(
            file,
            [ModelRuns.Entry(file, "ListUsers", [], [ModelRuns.Column("id"), ModelRuns.Column("name")])],
            """
            using System.Data.Common;
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public readonly partial struct Sample(DbConnection connection)
                {
                    [SqlSourceConnection]
                    public DbConnection Connection { get; } = connection;
                }
            }
            """
        );

        run.ShouldBeClean();
        MethodRuns.SingleMethod(run).RequiresOpenConnection.ShouldBeTrue();
        run.Sources[MethodRuns.MethodsFile].ShouldContain("ConnectionState.Open)");
    }

    private static SqlFile File(string? parameter) =>
        new(
            GeneratorHarness.UsersPath,
            "-- name: ListUsers\n"
                + (parameter is null ? string.Empty : "-- generator: " + parameter + "\n")
                + "SELECT id, name FROM users;\n"
        );
}
