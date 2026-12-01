using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;

namespace SqlSource.DatabaseTests.Postgres.SyncAsync;

// The repositories of Queries/Repository.sql, one for each source kind and one of factories whose connection is closed,
// each serving the synchronous methods and the
// asynchronous ones.

[SqlSourceGenerate(Source = "obj/Mirror/EndToEnd/Queries/Repository.sql")]
internal sealed partial class DataSourceRepository(NpgsqlDataSource dataSource);

[SqlSourceGenerate(Source = "obj/Mirror/EndToEnd/Queries/Repository.sql")]
internal sealed partial class ConnectionStringRepository(string connectionString);

// A pair of factories: the task for the asynchronous methods and the connection for the synchronous ones.
[SqlSourceGenerate(Source = "obj/Mirror/EndToEnd/Queries/Repository.sql")]
internal sealed partial class FactoryRepository(NpgsqlDataSource dataSource)
{
    [SqlSourceConnection]
    private ValueTask<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken) =>
        dataSource.OpenConnectionAsync(cancellationToken);

    [SqlSourceConnection]
    private NpgsqlConnection Open() => dataSource.OpenConnection();
}

// A pair of factories that hand over a connection they did not open.
[SqlSourceGenerate(Source = "obj/Mirror/EndToEnd/Queries/Repository.sql")]
internal sealed partial class ClosedFactoryRepository(NpgsqlDataSource dataSource)
{
    [SqlSourceConnection]
    private Task<NpgsqlConnection> CreateAsync() => Task.FromResult(dataSource.CreateConnection());

    [SqlSourceConnection]
    private NpgsqlConnection Create() => dataSource.CreateConnection();
}

[SqlSourceGenerate(Source = "obj/Mirror/EndToEnd/Queries/Repository.sql")]
internal sealed partial class BorrowedRepository(DbConnection connection)
{
    [SqlSourceConnection]
    public DbConnection Connection { get; } = connection;
}
