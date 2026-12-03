namespace SqlSource.DatabaseTests.SqlServer.EndToEnd;

// What StreamingQueryTests, StreamingBatchTests, SynchronousMethodTests, OpenConnectionTests and MethodCollectionTests
// read.
internal static class StreamingRows
{
    // The seed's three accounts.
    internal static readonly CollectedAccount[] Accounts = [new(1, "alice"), new(2, "bob"), new(3, "carol")];

    // The number of SQL Server's error "Divide by zero error encountered.".
    internal const int DivideByZero = 8134;
}
