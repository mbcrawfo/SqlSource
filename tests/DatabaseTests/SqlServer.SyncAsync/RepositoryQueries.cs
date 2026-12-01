using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace SqlSource.DatabaseTests.SqlServer.SyncAsync;

// The repositories of Queries/Repository.sql, one for each source kind and one of factories whose connection is closed,
// each serving the synchronous methods and the
// asynchronous ones.

[SqlSourceGenerate(Source = "obj/Mirror/EndToEnd/Queries/Repository.sql")]
internal sealed partial class ConnectionStringRepository(string connectionString);

// A pair of factories: the task for the asynchronous methods and the connection for the synchronous ones.
[SqlSourceGenerate(Source = "obj/Mirror/EndToEnd/Queries/Repository.sql")]
internal sealed partial class FactoryRepository(string connectionString)
{
    [SqlSourceConnection]
    private async ValueTask<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    [SqlSourceConnection]
    private SqlConnection Open()
    {
        var connection = new SqlConnection(connectionString);
        connection.Open();
        return connection;
    }
}

// A pair of factories that hand over a connection they did not open.
[SqlSourceGenerate(Source = "obj/Mirror/EndToEnd/Queries/Repository.sql")]
internal sealed partial class ClosedFactoryRepository(string connectionString)
{
    [SqlSourceConnection]
    private Task<SqlConnection> CreateAsync() => Task.FromResult(Create());

    [SqlSourceConnection]
    private SqlConnection Create() => new(connectionString);
}

[SqlSourceGenerate(Source = "obj/Mirror/EndToEnd/Queries/Repository.sql")]
internal sealed partial class BorrowedRepository(DbConnection connection)
{
    [SqlSourceConnection]
    public DbConnection Connection { get; } = connection;
}
