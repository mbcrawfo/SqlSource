namespace SqlSource.DatabaseTests.TestHarness.EndToEnd;

// PostgreSQL's check of whether the open transaction wrote the account of the parameter's id: an update that changes
// no value still writes a new version of the row, whose xmin is the transaction's id.  An xmin is the low 32 bits of
// the transaction's 64-bit id.
internal static class XminCheck
{
    public const string UpdatedInThisTransaction =
        "SELECT xmin::text::bigint = pg_current_xact_id()::text::bigint % 4294967296 FROM accounts WHERE id = $1";
}
