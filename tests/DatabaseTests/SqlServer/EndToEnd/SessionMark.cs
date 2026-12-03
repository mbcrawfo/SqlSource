using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using SqlSource.DatabaseTests.TestHarness.EndToEnd;

namespace SqlSource.DatabaseTests.SqlServer.EndToEnd;

// The clear and the read of the mark of SessionMarkTexts, the first byte of the session's context, on an open
// connection.  Clear and Read are the same for a test of a synchronous method.
internal static class SessionMark
{
    public static void Clear(SqlConnection connection)
    {
        using var clear = new SqlCommand(SessionMarkTexts.Clear, connection);
        _ = clear.ExecuteNonQuery();
    }

    public static object? Read(SqlConnection connection)
    {
        using var select = new SqlCommand(SessionMarkTexts.Read, connection);
        return select.ExecuteScalar();
    }

    public static async Task ClearAsync(SqlConnection connection, CancellationToken token)
    {
        await using var clear = new SqlCommand(SessionMarkTexts.Clear, connection);
        _ = await clear.ExecuteNonQueryAsync(token);
    }

    public static async Task<object?> ReadAsync(SqlConnection connection, CancellationToken token)
    {
        await using var select = new SqlCommand(SessionMarkTexts.Read, connection);
        return await select.ExecuteScalarAsync(token);
    }
}
