using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Shouldly;
using Xunit;

namespace SqlSource.DatabaseTests.SqlServer.EndToEnd;

// The methods of the CallerOpens copies, under open-connection=off: each refuses a connection of the caller's that is
// not open, an argument, a borrowed connection or a factory's, runs on one that is, and leaves it as it found it.  A
// connection string is the method's own to open.  A collection method refuses the connection of no items too, and a
// stream refuses it when its loop starts.  A connection that closed completed its transaction, and the connection is
// what the exception names.
[Collection(UsesSqlServer.Name)]
public sealed class OpenConnectionTests(SqlServerDatabases sqlServer)
{
    private const int FirstId = 101;

    // The table the inserts are given by their token, a temporary one of the test's connection.
    private const string TemporaryNotes = "#notes";

    private const string CreateNotes =
        "CREATE TABLE "
        + TemporaryNotes
        + " (id int PRIMARY KEY, account_id int NOT NULL, kind varchar(10) NOT NULL, "
        + "body nvarchar(max) NOT NULL, written_at datetime2(3) NOT NULL)";

    private const string CountOfNotes = "SELECT count(*) FROM " + TemporaryNotes;

    private static readonly CollectedAccount[] Accounts = [new(1, "alice"), new(2, "bob"), new(3, "carol")];

    private static readonly RepositoryNote[] Notes =
    [
        new(1, 1, "Asked for a larger plan.", new TimeSpan(9, 30, 0)),
        new(2, 1, "Sent the quote.", null),
        new(3, 2, "Closed the account on site.", null),
    ];

    [Fact]
    public async Task TouchAccountCallerOpens_ClosedConnection_ThrowsAndStaysClosed()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            connection.TouchAccountCallerOpens(new TouchAccountCallerOpensArgs(1), cancellationToken: token)
        );

        ShouldBeRefused(thrown, "TouchAccountCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public void TouchAccountCallerOpensSync_ClosedConnection_ThrowsAndStaysClosed()
    {
        using var connection = EndToEndSources.App(sqlServer);

        var thrown = Should.Throw<InvalidOperationException>(() =>
            connection.TouchAccountCallerOpensSync(new TouchAccountCallerOpensSyncArgs(1))
        );

        ShouldBeRefused(thrown, "TouchAccountCallerOpensSync", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public async Task TouchAccountCallerOpens_OpenConnection_RunsAndLeavesItOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);
        await connection.OpenAsync(token);
        await using var transaction = await connection.BeginTransactionAsync(token);

        var count = await connection.TouchAccountCallerOpens(
            new TouchAccountCallerOpensArgs(1),
            transaction,
            cancellationToken: token
        );

        count.ShouldBe(1);
        connection.State.ShouldBe(ConnectionState.Open);
        await transaction.RollbackAsync(token);
    }

    [Fact]
    public void TouchAccountCallerOpensSync_OpenConnection_RunsAndLeavesItOpen()
    {
        using var connection = EndToEndSources.App(sqlServer);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        var count = connection.TouchAccountCallerOpensSync(new TouchAccountCallerOpensSyncArgs(1), transaction);

        count.ShouldBe(1);
        connection.State.ShouldBe(ConnectionState.Open);
        transaction.Rollback();
    }

    // The call returns the stream, and the first MoveNextAsync refuses the connection.
    [Fact]
    public async Task StreamAccountsCallerOpens_ClosedConnection_ThrowsWhenTheLoopStarts()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);

        await using var rows = connection.StreamAccountsCallerOpens(cancellationToken: token).GetAsyncEnumerator(token);
        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => rows.MoveNextAsync().AsTask());

        ShouldBeRefused(thrown, "StreamAccountsCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public async Task StreamAccountsCallerOpens_OpenedAfterTheCall_ReadsTheRowsAndLeavesItOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);
        var stream = connection.StreamAccountsCallerOpens(cancellationToken: token);

        await connection.OpenAsync(token);

        (await stream.ToListAsync(token)).ShouldBe(Accounts);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Fact]
    public async Task StreamAccountsCallerOpens_ClosedAfterTheCall_Throws()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);
        await connection.OpenAsync(token);
        var stream = connection.StreamAccountsCallerOpens(cancellationToken: token);

        await connection.CloseAsync();

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => stream.ToListAsync(token).AsTask());
        ShouldBeRefused(thrown, "StreamAccountsCallerOpens", ConnectionState.Closed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task InsertNoteCallerOpens_ClosedConnection_Throws(int count)
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            connection.InsertNoteCallerOpens(Items(count), TemporaryNotes, cancellationToken: token)
        );

        ShouldBeRefused(thrown, "InsertNoteCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void InsertNoteCallerOpensSync_ClosedConnection_Throws(int count)
    {
        using var connection = EndToEndSources.App(sqlServer);

        var thrown = Should.Throw<InvalidOperationException>(() =>
            connection.InsertNoteCallerOpensSync(Items(count), TemporaryNotes)
        );

        ShouldBeRefused(thrown, "InsertNoteCallerOpensSync", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public async Task InsertNoteCallerOpens_OpenConnection_AddsTheNotesAndLeavesItOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);
        await connection.OpenAsync(token);
        await CreateTemporaryNotesAsync(connection, token);

        var rows = await connection.InsertNoteCallerOpens(Items(2), TemporaryNotes, cancellationToken: token);

        rows.ShouldBe([new BatchNote(FirstId, 1, "Note 0."), new BatchNote(FirstId + 1, 2, "Note 1.")]);
        (await CountNotesAsync(connection, token)).ShouldBe(2);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task InsertNoteInRepositoryCallerOpens_ClosedConnection_Throws(int count)
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            new BatchQueries(connection).InsertNoteInRepositoryCallerOpens(Items(count), TemporaryNotes, token)
        );

        ShouldBeRefused(thrown, "InsertNoteInRepositoryCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public async Task GetNoteCallerOpens_BorrowedClosed_ThrowsAndStaysClosed()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            new BorrowedRepository(connection).GetNoteCallerOpens(new GetNoteCallerOpensArgs(2), token)
        );

        ShouldBeRefused(thrown, "GetNoteCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public void GetNoteCallerOpensSync_BorrowedClosed_ThrowsAndStaysClosed()
    {
        using var connection = EndToEndSources.App(sqlServer);

        var thrown = Should.Throw<InvalidOperationException>(() =>
            new BorrowedRepository(connection).GetNoteCallerOpensSync(new GetNoteCallerOpensSyncArgs(2))
        );

        ShouldBeRefused(thrown, "GetNoteCallerOpensSync", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public async Task GetNoteCallerOpens_BorrowedOpen_ReadsTheRowAndLeavesItOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);
        await connection.OpenAsync(token);

        var note = await new BorrowedRepository(connection).GetNoteCallerOpens(new GetNoteCallerOpensArgs(2), token);

        note.ShouldBe(Notes[1]);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Fact]
    public async Task GetNoteCallerOpens_ConnectionString_ReadsTheRow()
    {
        var repository = new ConnectionStringRepository(EndToEndSources.AppConnectionString(sqlServer));

        var note = await repository.GetNoteCallerOpens(
            new GetNoteCallerOpensArgs(2),
            TestContext.Current.CancellationToken
        );

        note.ShouldBe(Notes[1]);
    }

    // The factory's connection is the method's to dispose, which its Disposed event, raised once, shows.
    [Fact]
    public async Task GetNoteCallerOpens_FactoryClosed_ThrowsAndDisposesTheConnection()
    {
        var token = TestContext.Current.CancellationToken;
        var repository = new ClosedFactoryRepository(EndToEndSources.AppConnectionString(sqlServer));

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            repository.GetNoteCallerOpens(new GetNoteCallerOpensArgs(2), token)
        );

        ShouldBeRefused(thrown, "GetNoteCallerOpens", ConnectionState.Closed);
        var connection = repository.Connections.ShouldHaveSingleItem();
        repository.Disposed.ShouldBe([connection]);
    }

    [Fact]
    public void GetNoteCallerOpensSync_FactoryClosed_ThrowsAndDisposesTheConnection()
    {
        var repository = new ClosedFactoryRepository(EndToEndSources.AppConnectionString(sqlServer));

        var thrown = Should.Throw<InvalidOperationException>(() =>
            repository.GetNoteCallerOpensSync(new GetNoteCallerOpensSyncArgs(2))
        );

        ShouldBeRefused(thrown, "GetNoteCallerOpensSync", ConnectionState.Closed);
        var connection = repository.Connections.ShouldHaveSingleItem();
        repository.Disposed.ShouldBe([connection]);
    }

    [Fact]
    public async Task GetNoteCallerOpens_FactoryOpen_ReadsTheRow()
    {
        var token = TestContext.Current.CancellationToken;

        var note = await new FactoryRepository(EndToEndSources.AppConnectionString(sqlServer)).GetNoteCallerOpens(
            new GetNoteCallerOpensArgs(2),
            token
        );

        note.ShouldBe(Notes[1]);
    }

    [Fact]
    public async Task ListNotesCallerOpens_BorrowedClosed_ThrowsWhenTheLoopStarts()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);

        await using var rows = new BorrowedRepository(connection).ListNotesCallerOpens(token).GetAsyncEnumerator(token);
        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => rows.MoveNextAsync().AsTask());

        ShouldBeRefused(thrown, "ListNotesCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public void InsertNoteCallerOpensSync_OpenConnection_AddsTheNotesAndLeavesItOpen()
    {
        using var connection = EndToEndSources.App(sqlServer);
        connection.Open();
        CreateTemporaryNotes(connection);

        var rows = connection.InsertNoteCallerOpensSync(Items(2), TemporaryNotes);

        rows.ShouldBe([new BatchNote(FirstId, 1, "Note 0."), new BatchNote(FirstId + 1, 2, "Note 1.")]);
        CountNotes(connection).ShouldBe(2);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Fact]
    public async Task InsertNoteInRepositoryCallerOpens_OpenConnection_AddsTheNotesAndLeavesItOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);
        await connection.OpenAsync(token);
        await CreateTemporaryNotesAsync(connection, token);

        var rows = await new BatchQueries(connection).InsertNoteInRepositoryCallerOpens(
            Items(2),
            TemporaryNotes,
            token
        );

        rows.ShouldBe([new BatchNote(FirstId, 1, "Note 0."), new BatchNote(FirstId + 1, 2, "Note 1.")]);
        (await CountNotesAsync(connection, token)).ShouldBe(2);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Fact]
    public void GetNoteCallerOpensSync_BorrowedOpen_ReadsTheRowAndLeavesItOpen()
    {
        using var connection = EndToEndSources.App(sqlServer);
        connection.Open();

        var note = new BorrowedRepository(connection).GetNoteCallerOpensSync(new GetNoteCallerOpensSyncArgs(2));

        note.ShouldBe(Notes[1]);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Fact]
    public async Task ListNotesCallerOpens_BorrowedOpen_ReadsTheRowsAndLeavesItOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);
        await connection.OpenAsync(token);

        var notes = await new BorrowedRepository(connection).ListNotesCallerOpens(token).ToListAsync(token);

        notes.ShouldBe(Notes);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    // SqlClient completes the transaction of a connection that closes, so without the connection's check first the
    // method would blame the transaction.
    [Fact]
    public async Task TouchAccountCallerOpens_ClosedWithItsTransaction_SaysTheConnectionIsNotOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.App(sqlServer);
        await connection.OpenAsync(token);
        await using var transaction = await connection.BeginTransactionAsync(token);
        await connection.CloseAsync();
        transaction.Connection.ShouldBeNull();

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            connection.TouchAccountCallerOpens(
                new TouchAccountCallerOpensArgs(1),
                transaction,
                cancellationToken: token
            )
        );

        ShouldBeRefused(thrown, "TouchAccountCallerOpens", ConnectionState.Closed);
    }

    // The method begins a transaction of its own at read committed and sets the session's level back after it, though
    // the connection stays open.  The test reads the session's level, serializable, after the call alone, which a
    // transaction that left the level alone would leave the same; the level the transaction runs at is shown by
    // InsertNoteAtALevel_OnAnOpenConnection_LeavesTheSessionsLevelAsItFound of BatchQueryTests.  The connection is not
    // pooled, so the level ends with its session.
    [Fact]
    public async Task InsertNoteCallerOpens_OpenConnection_RestoresTheSessionsIsolationLevel()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = EndToEndSources.AppUnpooled(sqlServer);
        await connection.OpenAsync(token);
        await CreateTemporaryNotesAsync(connection, token);
        await using (var set = new SqlCommand("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE", connection))
        {
            _ = await set.ExecuteNonQueryAsync(token);
        }

        var rows = await connection.InsertNoteCallerOpens(Items(2), TemporaryNotes, cancellationToken: token);

        rows.Count.ShouldBe(2);
        (await SessionLevelAsync(connection, token)).ShouldBe(4);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    private static void ShouldBeRefused(InvalidOperationException thrown, string query, ConnectionState state) =>
        thrown.Message.ShouldBe($"The connection given to the query '{query}' is not open; its state is {state}.");

    private static NoteToAdd[] Items(int count) =>
        [.. Enumerable.Range(0, count).Select(static i => new NoteToAdd(FirstId + i, "Note " + i + ".", (i % 3) + 1))];

    // Makes TemporaryNotes on the connection, as BatchQueryTests does.
    private static async Task CreateTemporaryNotesAsync(SqlConnection connection, CancellationToken token)
    {
        await using var create = new SqlCommand(CreateNotes, connection);
        _ = await create.ExecuteNonQueryAsync(token);
    }

    private static void CreateTemporaryNotes(SqlConnection connection)
    {
        using var create = new SqlCommand(CreateNotes, connection);
        _ = create.ExecuteNonQuery();
    }

    // The rows the method committed: the method begins its own transaction, and one that it disposed uncommitted would
    // have rolled them back.
    private static async Task<long> CountNotesAsync(SqlConnection connection, CancellationToken token)
    {
        await using var count = new SqlCommand(CountOfNotes, connection);
        return (int)await count.ExecuteScalarAsync(token);
    }

    private static long CountNotes(SqlConnection connection)
    {
        using var count = new SqlCommand(CountOfNotes, connection);
        return (int)count.ExecuteScalar();
    }

    // The session's level, as sys.dm_exec_sessions numbers it: 4 is serializable.
    private static async Task<int> SessionLevelAsync(SqlConnection connection, CancellationToken token)
    {
        await using var read = new SqlCommand(
            "SELECT transaction_isolation_level FROM sys.dm_exec_sessions WHERE session_id = @@SPID",
            connection
        );
        return (short)await read.ExecuteScalarAsync(token);
    }
}
