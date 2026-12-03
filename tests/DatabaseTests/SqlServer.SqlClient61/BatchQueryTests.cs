using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Shouldly;
using Xunit;
using static SqlSource.DatabaseTests.TestHarness.EndToEnd.NoteBatches;

namespace SqlSource.DatabaseTests.SqlServer.SqlClient61;

// The collection methods on SqlClient 6.1, the oldest driver that is supported, which names the command of a database
// error in a batch, BatchCommand: the end-to-end project proves the methods on SqlClient 7, and this class holds that
// the method takes the item that SqlClient 6.1 names, with a reader and without one, from the repository's copy, and
// from the synchronous collection methods of the copies under method-type=sync, which run the batch through SqlClient
// 6.1's synchronous calls.  Each test makes a temporary table #notes on its own connection, which the inserts' token
// names, so that the method's own transaction leaves the seed as it was.
[Collection(UsesApp.Name)]
public sealed class BatchQueryTests(AppContainer app)
{
    // The error number of a duplicate key.
    private const int DuplicateKey = 2627;

    // The third item repeats the first's id, which the primary key refuses, and the rollback takes the others.
    private static readonly NoteToAdd[] Items =
    [
        new(FirstId, "First.", 1),
        new(FirstId + 1, "Second.", 2),
        new(FirstId, "Again.", 3),
        new(FirstId + 3, "Fourth.", 1),
    ];

    [Fact]
    public async Task InsertNote_DuplicateKeyAtItemTwo_ThrowsCollectionItemExceptionAtTwo()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = await OpenWithTemporaryNotesAsync(token);

        var thrown = await Should.ThrowAsync<CollectionItemException>(() =>
            connection.InsertNote(Items, SqlServerTemporaryNotes, cancellationToken: token)
        );

        thrown.ItemIndex.ShouldBe(2);
        thrown.InnerException.ShouldBeOfType<SqlException>().Number.ShouldBe(DuplicateKey);
        (await CountNotesAsync(connection, token)).ShouldBe(0);
    }

    // The same failure, from a method that runs its batch without a reader.
    [Fact]
    public async Task InsertNoteRowCount_DuplicateKeyAtItemTwo_ThrowsCollectionItemExceptionAtTwo()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = await OpenWithTemporaryNotesAsync(token);

        var thrown = await Should.ThrowAsync<CollectionItemException>(() =>
            connection.InsertNoteRowCount(Items, SqlServerTemporaryNotes, cancellationToken: token)
        );

        thrown.ItemIndex.ShouldBe(2);
        thrown.InnerException.ShouldBeOfType<SqlException>().Number.ShouldBe(DuplicateKey);
        (await CountNotesAsync(connection, token)).ShouldBe(0);
    }

    // The same failure, from the repository's copy, which runs on the borrowed connection in a transaction of its own.
    [Fact]
    public async Task InsertNoteInRepository_DuplicateKeyAtItemTwo_ThrowsCollectionItemExceptionAtTwo()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = await OpenWithTemporaryNotesAsync(token);

        var thrown = await Should.ThrowAsync<CollectionItemException>(() =>
            new BatchQueries(connection).InsertNoteInRepository(Items, SqlServerTemporaryNotes, token)
        );

        thrown.ItemIndex.ShouldBe(2);
        thrown.InnerException.ShouldBeOfType<SqlException>().Number.ShouldBe(DuplicateKey);
        (await CountNotesAsync(connection, token)).ShouldBe(0);
    }

    // The duplicate key at item 2, from the synchronous collection method of InsertNote's copy.
    [Fact]
    public void InsertNoteSync_DuplicateKeyAtItemTwo_ThrowsCollectionItemExceptionAtTwo()
    {
        using var connection = OpenWithTemporaryNotes();

        var thrown = Should.Throw<CollectionItemException>(() =>
            connection.InsertNoteSync(Items, SqlServerTemporaryNotes)
        );

        thrown.ItemIndex.ShouldBe(2);
        thrown.InnerException.ShouldBeOfType<SqlException>().Number.ShouldBe(DuplicateKey);
        CountNotes(connection).ShouldBe(0);
    }

    // The same failure, from the synchronous collection method that runs its batch without a reader.
    [Fact]
    public void InsertNoteRowCountSync_DuplicateKeyAtItemTwo_ThrowsCollectionItemExceptionAtTwo()
    {
        using var connection = OpenWithTemporaryNotes();

        var thrown = Should.Throw<CollectionItemException>(() =>
            connection.InsertNoteRowCountSync(Items, SqlServerTemporaryNotes)
        );

        thrown.ItemIndex.ShouldBe(2);
        thrown.InnerException.ShouldBeOfType<SqlException>().Number.ShouldBe(DuplicateKey);
        CountNotes(connection).ShouldBe(0);
    }

    // A connection of "app" with an empty #notes, with the columns of dbo.notes that the inserts write and no identity,
    // which ends with the session.
    private async Task<SqlConnection> OpenWithTemporaryNotesAsync(CancellationToken token)
    {
        var connection = new SqlConnection(app.ConnectionString);
        await connection.OpenAsync(token);
        await using var create = new SqlCommand(SqlServerCreateTemporaryNotes, connection);
        _ = await create.ExecuteNonQueryAsync(token);
        return connection;
    }

    private static async Task<int> CountNotesAsync(SqlConnection connection, CancellationToken token)
    {
        await using var count = new SqlCommand(SqlServerCountNotes, connection);
        return (int)await count.ExecuteScalarAsync(token);
    }

    private SqlConnection OpenWithTemporaryNotes()
    {
        var connection = new SqlConnection(app.ConnectionString);
        connection.Open();
        using var create = new SqlCommand(SqlServerCreateTemporaryNotes, connection);
        _ = create.ExecuteNonQuery();
        return connection;
    }

    private static int CountNotes(SqlConnection connection)
    {
        using var count = new SqlCommand(SqlServerCountNotes, connection);
        return (int)count.ExecuteScalar();
    }
}
