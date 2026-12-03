using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using static SqlSource.DatabaseTests.TestHarness.EndToEnd.NoteBatches;

namespace SqlSource.DatabaseTests.Postgres.EndToEnd;

// The notes that the batch tests insert, and the temporary table notes they insert them into: the queries' notes names
// it until the connection closes, as PostgreSQL searches the session's temporary tables before public.
internal static class BatchNotes
{
    // The temporary table notes with its key checked at the commit, and not at each insert.
    private const string DeferredTemporaryNotesSql =
        "CREATE TEMPORARY TABLE notes (LIKE public.notes INCLUDING DEFAULTS INCLUDING IDENTITY, "
        + "UNIQUE (id) DEFERRABLE INITIALLY DEFERRED)";

    private const string MaxNoteIdSql = "SELECT max(id) FROM notes";

    // The count of the notes a test added, whose ids are from the parameter, FirstId, on.
    private const string CountAddedNotesSql = "SELECT count(*) FROM notes WHERE id >= $1";

    // Notes with the ids from FirstId on, to the seed's three accounts in turn.
    public static NoteToAdd[] Notes(int count) =>
        [.. Enumerable.Range(0, count).Select(static i => new NoteToAdd(FirstId + i, "Note " + i + ".", (i % 3) + 1))];

    // LaterFailureCount notes whose item SecondChunkFailure, in the second chunk, repeats the first's id.
    public static NoteToAdd[] DuplicateInTheSecondChunk()
    {
        var items = Notes(LaterFailureCount);
        items[SecondChunkFailure] = items[SecondChunkFailure] with { Id = FirstId };
        return items;
    }

    public static BatchNote[] RowsOf(IEnumerable<NoteToAdd> items) =>
        [.. items.Select(static item => new BatchNote(item.Id, item.AccountId, item.Body))];

    // Makes the temporary table notes on the open connection, empty, with the columns, defaults, keys and identity of
    // the seed's.
    public static async Task CreateTemporaryNotesAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var create = new NpgsqlCommand(PostgresTemporaryNotes, connection);
        _ = await create.ExecuteNonQueryAsync(token);
    }

    public static void CreateTemporaryNotes(NpgsqlConnection connection)
    {
        using var create = new NpgsqlCommand(PostgresTemporaryNotes, connection);
        _ = create.ExecuteNonQuery();
    }

    // A connection of the source with the temporary table notes.
    public static async Task<NpgsqlConnection> OpenWithTemporaryNotesAsync(
        NpgsqlDataSource source,
        CancellationToken token
    )
    {
        var connection = await source.OpenConnectionAsync(token);
        await CreateTemporaryNotesAsync(connection, token);
        return connection;
    }

    public static NpgsqlConnection OpenWithTemporaryNotes(NpgsqlDataSource source)
    {
        var connection = source.OpenConnection();
        CreateTemporaryNotes(connection);
        return connection;
    }

    // A connection of the source with the temporary table notes whose key is checked at the commit, and not at each
    // insert.
    public static async Task<NpgsqlConnection> OpenWithDeferredTemporaryNotesAsync(
        NpgsqlDataSource source,
        CancellationToken token
    )
    {
        var connection = await source.OpenConnectionAsync(token);
        await using var create = new NpgsqlCommand(DeferredTemporaryNotesSql, connection);
        _ = await create.ExecuteNonQueryAsync(token);
        return connection;
    }

    public static NpgsqlConnection OpenWithDeferredTemporaryNotes(NpgsqlDataSource source)
    {
        var connection = source.OpenConnection();
        using var create = new NpgsqlCommand(DeferredTemporaryNotesSql, connection);
        _ = create.ExecuteNonQuery();
        return connection;
    }

    public static async Task<long> CountNotesAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var count = new NpgsqlCommand(PostgresCountNotes, connection);
        return (long)(await count.ExecuteScalarAsync(token))!;
    }

    public static long CountNotes(NpgsqlConnection connection)
    {
        using var count = new NpgsqlCommand(PostgresCountNotes, connection);
        return (long)count.ExecuteScalar()!;
    }

    public static async Task<int> MaxNoteIdAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var max = new NpgsqlCommand(MaxNoteIdSql, connection);
        return (int)(await max.ExecuteScalarAsync(token))!;
    }

    public static int MaxNoteId(NpgsqlConnection connection)
    {
        using var max = new NpgsqlCommand(MaxNoteIdSql, connection);
        return (int)max.ExecuteScalar()!;
    }

    // The notes of the seed's table that a test added, whose ids are from FirstId on.
    public static async Task<long> CountAddedNotesAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var count = new NpgsqlCommand(CountAddedNotesSql, connection);
        _ = count.Parameters.Add(new NpgsqlParameter<int> { TypedValue = FirstId });
        return (long)(await count.ExecuteScalarAsync(token))!;
    }

    public static long CountAddedNotes(NpgsqlConnection connection)
    {
        using var count = new NpgsqlCommand(CountAddedNotesSql, connection);
        _ = count.Parameters.Add(new NpgsqlParameter<int> { TypedValue = FirstId });
        return (long)count.ExecuteScalar()!;
    }
}
