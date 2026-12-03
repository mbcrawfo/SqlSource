using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using static SqlSource.DatabaseTests.TestHarness.EndToEnd.NoteBatches;

namespace SqlSource.DatabaseTests.SqlServer.EndToEnd;

// The notes that the batch tests insert, and the table they insert them into, which each insert names by its token
// notes: TemporaryNotes, a temporary table of the test's connection, or a table of app that a test names and drops.
internal static class BatchNotes
{
    // The temporary table that the inserts write into, by their token.
    public const string TemporaryNotes = SqlServerTemporaryNotes;

    private const string MaxNoteIdSql = "SELECT MAX(id) FROM " + TemporaryNotes;

    // The ids of the notes of the temporary table, in order.
    private const string NoteIdsSql = "SELECT id FROM " + TemporaryNotes + " ORDER BY id";

    // The table of the name, a temporary one or one of app, made as the temporary table notes is.
    private static string CreateNotesSql(string table) =>
        "CREATE TABLE " + table + " (id int PRIMARY KEY, " + SqlServerNoteColumns + ")";

    // Notes with the ids from FirstId on, to the seed's three accounts in turn.
    public static NoteToAdd[] Items(int count) =>
        [.. Enumerable.Range(0, count).Select(static i => new NoteToAdd(FirstId + i, "Note " + i + ".", (i % 3) + 1))];

    // Four notes whose third repeats the first's id.
    public static NoteToAdd[] DuplicateAtItemTwo()
    {
        var items = Items(4);
        items[2] = items[2] with { Id = FirstId };
        return items;
    }

    // LaterFailureCount notes whose item SecondChunkFailure, in the second chunk, repeats the first's id.
    public static NoteToAdd[] DuplicateInTheSecondChunk()
    {
        var items = Items(LaterFailureCount);
        items[SecondChunkFailure] = items[SecondChunkFailure] with { Id = FirstId };
        return items;
    }

    public static BatchNote[] RowsOf(IEnumerable<NoteToAdd> items) =>
        [.. items.Select(static item => new BatchNote(item.Id, item.AccountId, item.Body))];

    // Makes TemporaryNotes on the open connection, empty, with the columns of dbo.notes that the inserts write, and no
    // identity, so that an insert writes the id it is given.
    public static async Task CreateTemporaryNotesAsync(SqlConnection connection, CancellationToken token)
    {
        await using var create = new SqlCommand(SqlServerCreateTemporaryNotes, connection);
        _ = await create.ExecuteNonQueryAsync(token);
    }

    public static void CreateTemporaryNotes(SqlConnection connection)
    {
        using var create = new SqlCommand(SqlServerCreateTemporaryNotes, connection);
        _ = create.ExecuteNonQuery();
    }

    // Opens the connection and makes TemporaryNotes on it.
    public static Task<SqlConnection> OpenWithTemporaryNotesAsync(SqlConnection connection, CancellationToken token) =>
        OpenWithNotesAsync(connection, TemporaryNotes, token);

    public static SqlConnection OpenWithTemporaryNotes(SqlConnection connection) =>
        OpenWithNotes(connection, TemporaryNotes);

    // Opens the connection and makes the table of the name on it, as TemporaryNotes is made: a temporary one, or one of
    // app.
    public static async Task<SqlConnection> OpenWithNotesAsync(
        SqlConnection connection,
        string notes,
        CancellationToken token
    )
    {
        await connection.OpenAsync(token);
        await using var create = new SqlCommand(CreateNotesSql(notes), connection);
        _ = await create.ExecuteNonQueryAsync(token);
        return connection;
    }

    public static SqlConnection OpenWithNotes(SqlConnection connection, string notes)
    {
        connection.Open();
        using var create = new SqlCommand(CreateNotesSql(notes), connection);
        _ = create.ExecuteNonQuery();
        return connection;
    }

    // Drops the table of the name.
    public static async Task DropAsync(SqlConnection connection, string table, CancellationToken token)
    {
        await using var drop = new SqlCommand("DROP TABLE " + table, connection);
        _ = await drop.ExecuteNonQueryAsync(token);
    }

    public static void Drop(SqlConnection connection, string table)
    {
        using var drop = new SqlCommand("DROP TABLE " + table, connection);
        _ = drop.ExecuteNonQuery();
    }

    // The notes of TemporaryNotes, read in the transaction given, if any.
    public static async Task<int> CountNotesAsync(
        SqlConnection connection,
        DbTransaction? transaction,
        CancellationToken token
    )
    {
        await using var count = new SqlCommand(SqlServerCountNotes, connection, (SqlTransaction?)transaction);
        return (int)await count.ExecuteScalarAsync(token);
    }

    public static int CountNotes(SqlConnection connection, DbTransaction? transaction)
    {
        using var count = new SqlCommand(SqlServerCountNotes, connection, (SqlTransaction?)transaction);
        return (int)count.ExecuteScalar();
    }

    public static async Task<int> MaxNoteIdAsync(SqlConnection connection, CancellationToken token)
    {
        await using var max = new SqlCommand(MaxNoteIdSql, connection);
        return (int)await max.ExecuteScalarAsync(token);
    }

    public static int MaxNoteId(SqlConnection connection)
    {
        using var max = new SqlCommand(MaxNoteIdSql, connection);
        return (int)max.ExecuteScalar();
    }

    // The ids of TemporaryNotes in order, read in the transaction given, if any.
    public static async Task<List<int>> IdsAsync(
        SqlConnection connection,
        DbTransaction? transaction,
        CancellationToken token
    )
    {
        await using var select = new SqlCommand(NoteIdsSql, connection, (SqlTransaction?)transaction);
        await using var reader = await select.ExecuteReaderAsync(token);
        var ids = new List<int>();
        while (await reader.ReadAsync(token))
        {
            ids.Add(reader.GetInt32(0));
        }

        return ids;
    }

    public static List<int> Ids(SqlConnection connection, DbTransaction? transaction)
    {
        using var select = new SqlCommand(NoteIdsSql, connection, (SqlTransaction?)transaction);
        using var reader = select.ExecuteReader();
        var ids = new List<int>();
        while (reader.Read())
        {
            ids.Add(reader.GetInt32(0));
        }

        return ids;
    }
}
