using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace SqlSource.DatabaseTests.Postgres.EndToEnd;

// A connection that wraps another and reports a state of the test's choosing, as a profiler's wrapper may, for the
// states that Npgsql's own State never gives.  Everything else is the inner connection's.
internal sealed class StatedConnection(DbConnection inner, ConnectionState state) : DbConnection
{
    public override ConnectionState State => state;

    [AllowNull]
    public override string ConnectionString
    {
        get => inner.ConnectionString;
        set => inner.ConnectionString = value;
    }

    public override string Database => inner.Database;

    public override string DataSource => inner.DataSource;

    public override string ServerVersion => inner.ServerVersion;

    public override void ChangeDatabase(string databaseName) => inner.ChangeDatabase(databaseName);

    public override void Close() => inner.Close();

    public override void Open() => inner.Open();

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
        inner.BeginTransaction(isolationLevel);

    protected override DbCommand CreateDbCommand() => inner.CreateCommand();
}
