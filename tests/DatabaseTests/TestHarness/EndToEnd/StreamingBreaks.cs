namespace SqlSource.DatabaseTests.TestHarness.EndToEnd;

// The number and driver-free SQL of the tests that break out of a stream partway through many rows, which the
// end-to-end projects and the projects of the oldest drivers share.
internal static class StreamingBreaks
{
    // The count of the numbers a stream is asked for, nearly all of which a break leaves unread.  The query sorts them,
    // so the server has all of them before it sends the first and is still sending when the loop stops: a stream that
    // cancelled its command on the break would abort the transaction of the caller on PostgreSQL, and keep SQL Server
    // from the statement after the numbers.  With 10,000 rows the server has sent them all by then and a cancel changes
    // nothing.
    public const int ManyRows = 1_000_000;

    // PostgreSQL's temporary table that the transaction around a stream writes into, which keeps the write out of the
    // seed and lives as long as the connection.
    public const string PostgresCreateStreamed = "CREATE TEMPORARY TABLE streamed (n integer)";

    // The row that the transaction writes, the 7 that the read after its commit finds.
    public const string PostgresInsertStreamed = "INSERT INTO streamed (n) VALUES (7)";

    // The read of that row.
    public const string PostgresSelectStreamed = "SELECT n FROM streamed";
}
