using System.Threading.Tasks;
using Npgsql;
using SqlSource.DatabaseTests.TestHarness;
using Xunit;

namespace SqlSource.DatabaseTests.Postgres.Realistic;

// The database "realistic", as a test of the corpus asks it a question of its own.
internal static class RealisticDatabase
{
    // The one value of a query, on a connection of its own.
    public static async Task<object?> ScalarAsync(string connection, string sql)
    {
        await using var source = NpgsqlDataSource.Create(connection);
        return await TestDatabases.ScalarAsync(source, sql, TestContext.Current.CancellationToken);
    }
}
