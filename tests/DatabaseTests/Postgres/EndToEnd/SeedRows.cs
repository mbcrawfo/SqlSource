namespace SqlSource.DatabaseTests.Postgres.EndToEnd;

// What StreamingQueryTests, OpenConnectionTests, CollectionQueryTests and SynchronousMethodTests read.
internal static class SeedRows
{
    // The seed's three accounts.
    internal static readonly CollectedAccount[] Accounts = [new(1, "alice"), new(2, "bob"), new(3, "carol")];
}
