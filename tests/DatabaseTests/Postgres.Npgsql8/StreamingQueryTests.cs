using System.Linq;
using System.Threading.Tasks;
using Npgsql;
using Shouldly;
using SqlSource.DatabaseTests.TestHarness.EndToEnd;
using Xunit;

namespace SqlSource.DatabaseTests.Postgres.Npgsql8;

// The streaming method on Npgsql 8, the oldest driver that is supported, which drains a reader that is disposed by its
// own code: the end-to-end project proves the method on Npgsql 10, and this class holds the two things that depend on
// that code, that a stream yields every row and that a break partway through many rows does not cancel the command.
[Collection(UsesApp.Name)]
public sealed class StreamingQueryTests(AppContainer app)
{
    // The seed's three accounts.
    private static readonly CollectedAccount[] Accounts = [new(1, "alice"), new(2, "bob"), new(3, "carol")];

    [Fact]
    public async Task StreamAccounts_EveryAccount_YieldsEveryRow()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = NpgsqlDataSource.Create(app.ConnectionString);
        await using var connection = source.CreateConnection();

        var streamed = await connection.StreamAccounts(cancellationToken: token).ToListAsync(token);

        streamed.ShouldBe(Accounts);
    }

    // The break ends the stream while the transaction is open and the server is still sending rows: the stream's reader
    // is closed and its command is not cancelled, which would abort the transaction, so the commit that follows commits
    // what the transaction did.  A temporary table keeps what the transaction writes out of the seed, which every test
    // of the collection shares, and lives as long as the connection.
    [Fact]
    public async Task StreamNumbers_BreakPartwayInATransaction_TheTransactionCommits()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = NpgsqlDataSource.Create(app.ConnectionString);
        await using var connection = await source.OpenConnectionAsync(token);
        await using (var create = new NpgsqlCommand(StreamingBreaks.PostgresCreateStreamed, connection))
        {
            _ = await create.ExecuteNonQueryAsync(token);
        }

        await using var transaction = await connection.BeginTransactionAsync(token);
        await using (var insert = new NpgsqlCommand(StreamingBreaks.PostgresInsertStreamed, connection, transaction))
        {
            _ = await insert.ExecuteNonQueryAsync(token);
        }

        var rows = 0;
        await foreach (
            var row in connection.StreamNumbers(
                new StreamNumbersArgs(StreamingBreaks.ManyRows),
                transaction: transaction,
                cancellationToken: token
            )
        )
        {
            if (++rows == 10)
            {
                break;
            }
        }

        await transaction.CommitAsync(token);

        rows.ShouldBe(10);
        await using var select = new NpgsqlCommand(StreamingBreaks.PostgresSelectStreamed, connection);
        (await select.ExecuteScalarAsync(token)).ShouldBe(7);
    }
}
