namespace SqlSource.DatabaseTests.TestHarness.EndToEnd;

// SQL Server's texts of the mark of the queries that set SET CONTEXT_INFO before a later statement: the first byte of
// the session's context, which stays on an open connection and which the pool resets when the connection is returned
// to it.  A test clears it, runs the query on the same open connection, and reads it back to see how far the batch ran.
internal static class SessionMarkTexts
{
    public const string Clear = "SET CONTEXT_INFO 0x00";

    public const string Read = "SELECT CAST(SUBSTRING(CONTEXT_INFO(), 1, 1) AS int)";
}
