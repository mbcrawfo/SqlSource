namespace SqlSource.DatabaseTests.Postgres.SyncAsync.Scenarios;

// The SELECTs of this engine's tables that the scenario files record; the rest of what they share is
// TestHarness/SyncAsync/ScenarioCalls.
internal static class Calls
{
    // The notes of "app", without written_at, which AddNote sets to now().
    public const string Notes = "SELECT id, account_id, kind, body, ref FROM notes ORDER BY id";
}
