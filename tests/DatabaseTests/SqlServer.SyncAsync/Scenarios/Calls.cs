namespace SqlSource.DatabaseTests.SqlServer.SyncAsync.Scenarios;

// The SELECTs of this engine's tables that the scenario files record; the rest of what they share is
// TestHarness/SyncAsync/ScenarioCalls.
internal static class Calls
{
    // The accounts of "app", without created_at, which the seed writes out but an insert sets to now.
    public const string Accounts = "SELECT id, name, email, status, opened_on, closed_at FROM dbo.accounts ORDER BY id";

    public const string Notes = "SELECT id, account_id, kind, body, written_at, remind_at FROM dbo.notes ORDER BY id";
}
