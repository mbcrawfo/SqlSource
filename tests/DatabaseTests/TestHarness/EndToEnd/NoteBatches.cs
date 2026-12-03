using SqlSource.Generation.Emitting.QueryMethods.CollectionMethods;

namespace SqlSource.DatabaseTests.TestHarness.EndToEnd;

// The numbers and driver-free SQL of the tests that insert notes through a collection method, which the batch tests of
// several projects share, so that a change to the generator's chunk size reaches each test that crosses a chunk.
internal static class NoteBatches
{
    // The size of a chunk, the generator's constant.
    public const int ChunkSize = BatchWriter.ChunkSize;

    // The number of items of a failure in the second chunk: one chunk and a half.
    public const int LaterFailureCount = ChunkSize + (ChunkSize / 2);

    // The index of the item that fails in the second chunk when it is not the last, a fifth of the way into the chunk.
    public const int SecondChunkFailure = ChunkSize + (ChunkSize / 5);

    // The id of the first note a test adds, past the seed's.
    public const int FirstId = 101;

    // PostgreSQL's temporary table notes, empty, with the columns, defaults, keys and identity of the seed's, which a
    // query's notes names until the connection closes.
    public const string PostgresTemporaryNotes = "CREATE TEMPORARY TABLE notes (LIKE public.notes INCLUDING ALL)";

    // PostgreSQL's count of notes.
    public const string PostgresCountNotes = "SELECT count(*) FROM notes";

    // SQL Server's temporary table that a test's inserts write into, by their token notes, which ends with the
    // session.
    public const string SqlServerTemporaryNotes = "#notes";

    // The columns of dbo.notes that SQL Server's inserts write, after the key id, with no identity, so that an insert
    // writes the id it is given.
    public const string SqlServerNoteColumns =
        "account_id int NOT NULL, kind varchar(10) NOT NULL, body nvarchar(max) NOT NULL, "
        + "written_at datetime2(3) NOT NULL";

    // SQL Server's temporary table notes, empty, with those columns.
    public const string SqlServerCreateTemporaryNotes =
        "CREATE TABLE " + SqlServerTemporaryNotes + " (id int PRIMARY KEY, " + SqlServerNoteColumns + ")";

    // SQL Server's count of the notes of the temporary table.
    public const string SqlServerCountNotes = "SELECT COUNT(*) FROM " + SqlServerTemporaryNotes;
}
