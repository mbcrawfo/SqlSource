using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using Shouldly;
using Xunit;

namespace SqlSource.DatabaseTests.Postgres.EndToEnd;

// The methods of the CallerOpens copies, under open-connection=off: each refuses a connection of the caller's that is
// not open, an argument, a borrowed connection or a factory's, runs on one that is, and leaves it as it found it.  A
// connection string and a data source are the method's own to open.  A collection method refuses the connection of no
// items too, and a stream refuses it when its loop starts.
[Collection(UsesPostgres.Name)]
public sealed class OpenConnectionTests(PostgresDatabases postgres)
{
    private const int FirstId = 101;

    private const string CreateNotes = "CREATE TEMPORARY TABLE notes (LIKE public.notes INCLUDING ALL)";

    private const string CountOfNotes = "SELECT count(*) FROM notes";

    private static readonly CollectedAccount[] Accounts = [new(1, "alice"), new(2, "bob"), new(3, "carol")];

    private static readonly RepositoryNote[] Notes =
    [
        new(1, 1, "Asked for a larger plan.", 5_000_000_001),
        new(2, 1, "Sent the quote.", null),
        new(3, 2, "Closed the account on site.", 5_000_000_003),
    ];

    [Fact]
    public async Task TouchAccountCallerOpens_ClosedConnection_ThrowsAndStaysClosed()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = source.CreateConnection();

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            connection.TouchAccountCallerOpens(new TouchAccountCallerOpensArgs(1), cancellationToken: token)
        );

        ShouldBeRefused(thrown, "TouchAccountCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public void TouchAccountCallerOpensSync_ClosedConnection_ThrowsAndStaysClosed()
    {
        using var source = EndToEndSources.App(postgres);
        using var connection = source.CreateConnection();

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
        await using var source = EndToEndSources.App(postgres);
        await using var connection = await source.OpenConnectionAsync(token);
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
        using var source = EndToEndSources.App(postgres);
        using var connection = source.OpenConnection();
        using var transaction = connection.BeginTransaction();

        var count = connection.TouchAccountCallerOpensSync(new TouchAccountCallerOpensSyncArgs(1), transaction);

        count.ShouldBe(1);
        connection.State.ShouldBe(ConnectionState.Open);
        transaction.Rollback();
    }

    // Id 99 is no account's, so the method runs and writes nothing.
    [Theory]
    [InlineData(ConnectionState.Open | ConnectionState.Fetching)]
    [InlineData(ConnectionState.Open | ConnectionState.Executing)]
    public async Task TouchAccountCallerOpens_OpenWithAnotherFlag_Runs(ConnectionState state)
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var inner = await source.OpenConnectionAsync(token);
        await using var connection = new StatedConnection(inner, state);

        var count = await connection.TouchAccountCallerOpens(
            new TouchAccountCallerOpensArgs(99),
            cancellationToken: token
        );

        count.ShouldBe(0);
    }

    [Theory]
    [InlineData(ConnectionState.Connecting)]
    [InlineData(ConnectionState.Broken)]
    public async Task TouchAccountCallerOpens_NeitherOpenNorClosed_ThrowsNamingTheState(ConnectionState state)
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var inner = await source.OpenConnectionAsync(token);
        await using var connection = new StatedConnection(inner, state);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            connection.TouchAccountCallerOpens(new TouchAccountCallerOpensArgs(99), cancellationToken: token)
        );

        ShouldBeRefused(thrown, "TouchAccountCallerOpens", state);
    }

    // The call returns the stream, and the first MoveNextAsync refuses the connection.
    [Fact]
    public async Task StreamAccountsCallerOpens_ClosedConnection_ThrowsWhenTheLoopStarts()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = source.CreateConnection();

        await using var rows = connection.StreamAccountsCallerOpens(cancellationToken: token).GetAsyncEnumerator(token);
        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => rows.MoveNextAsync().AsTask());

        ShouldBeRefused(thrown, "StreamAccountsCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public async Task StreamAccountsCallerOpens_OpenedAfterTheCall_ReadsTheRowsAndLeavesItOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = source.CreateConnection();
        var stream = connection.StreamAccountsCallerOpens(cancellationToken: token);

        await connection.OpenAsync(token);

        (await stream.ToListAsync(token)).ShouldBe(Accounts);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Fact]
    public async Task StreamAccountsCallerOpens_ClosedAfterTheCall_Throws()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = await source.OpenConnectionAsync(token);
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
        await using var source = EndToEndSources.App(postgres);
        await using var connection = source.CreateConnection();

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            connection.InsertNoteCallerOpens(Items(count), cancellationToken: token)
        );

        ShouldBeRefused(thrown, "InsertNoteCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void InsertNoteCallerOpensSync_ClosedConnection_Throws(int count)
    {
        using var source = EndToEndSources.App(postgres);
        using var connection = source.CreateConnection();

        var thrown = Should.Throw<InvalidOperationException>(() => connection.InsertNoteCallerOpensSync(Items(count)));

        ShouldBeRefused(thrown, "InsertNoteCallerOpensSync", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public async Task InsertNoteCallerOpens_OpenConnection_AddsTheNotesAndLeavesItOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = await source.OpenConnectionAsync(token);
        await CreateTemporaryNotesAsync(connection, token);

        var rows = await connection.InsertNoteCallerOpens(Items(2), cancellationToken: token);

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
        await using var source = EndToEndSources.App(postgres);
        await using var connection = source.CreateConnection();

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            new BatchQueries(connection).InsertNoteInRepositoryCallerOpens(Items(count), token)
        );

        ShouldBeRefused(thrown, "InsertNoteInRepositoryCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public async Task GetNoteCallerOpens_BorrowedClosed_ThrowsAndStaysClosed()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = source.CreateConnection();

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            new BorrowedRepository(connection).GetNoteCallerOpens(new GetNoteCallerOpensArgs(2), token)
        );

        ShouldBeRefused(thrown, "GetNoteCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public void GetNoteCallerOpensSync_BorrowedClosed_ThrowsAndStaysClosed()
    {
        using var source = EndToEndSources.App(postgres);
        using var connection = source.CreateConnection();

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
        await using var source = EndToEndSources.App(postgres);
        await using var connection = await source.OpenConnectionAsync(token);

        var note = await new BorrowedRepository(connection).GetNoteCallerOpens(new GetNoteCallerOpensArgs(2), token);

        note.ShouldBe(Notes[1]);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Fact]
    public async Task GetNoteCallerOpens_DataSource_ReadsTheRow()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);

        var note = await new DataSourceRepository(source).GetNoteCallerOpens(new GetNoteCallerOpensArgs(2), token);

        note.ShouldBe(Notes[1]);
    }

    [Fact]
    public async Task GetNoteCallerOpens_ConnectionString_ReadsTheRow()
    {
        var repository = new ConnectionStringRepository(EndToEndSources.AppConnectionString(postgres));

        var note = await repository.GetNoteCallerOpens(
            new GetNoteCallerOpensArgs(2),
            TestContext.Current.CancellationToken
        );

        note.ShouldBe(Notes[1]);
    }

    // The factory's connection is the method's to dispose, and Npgsql raises no Disposed event, so the disposal shows
    // as the ObjectDisposedException of an open after it.
    [Fact]
    public async Task GetNoteCallerOpens_FactoryClosed_ThrowsAndDisposesTheConnection()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        var repository = new ClosedFactoryRepository(source);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() =>
            repository.GetNoteCallerOpens(new GetNoteCallerOpensArgs(2), token)
        );

        ShouldBeRefused(thrown, "GetNoteCallerOpens", ConnectionState.Closed);
        var connection = repository.Connections.ShouldHaveSingleItem();
        _ = await Should.ThrowAsync<ObjectDisposedException>(() => connection.OpenAsync(token));
    }

    [Fact]
    public void GetNoteCallerOpensSync_FactoryClosed_ThrowsAndDisposesTheConnection()
    {
        using var source = EndToEndSources.App(postgres);
        var repository = new ClosedFactoryRepository(source);

        var thrown = Should.Throw<InvalidOperationException>(() =>
            repository.GetNoteCallerOpensSync(new GetNoteCallerOpensSyncArgs(2))
        );

        ShouldBeRefused(thrown, "GetNoteCallerOpensSync", ConnectionState.Closed);
        var connection = repository.Connections.ShouldHaveSingleItem();
        _ = Should.Throw<ObjectDisposedException>(connection.Open);
    }

    [Fact]
    public async Task GetNoteCallerOpens_FactoryOpen_ReadsTheRow()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);

        var note = await new FactoryRepository(source).GetNoteCallerOpens(new GetNoteCallerOpensArgs(2), token);

        note.ShouldBe(Notes[1]);
    }

    [Fact]
    public async Task ListNotesCallerOpens_BorrowedClosed_ThrowsWhenTheLoopStarts()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = source.CreateConnection();

        await using var rows = new BorrowedRepository(connection).ListNotesCallerOpens(token).GetAsyncEnumerator(token);
        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => rows.MoveNextAsync().AsTask());

        ShouldBeRefused(thrown, "ListNotesCallerOpens", ConnectionState.Closed);
        connection.State.ShouldBe(ConnectionState.Closed);
    }

    [Fact]
    public void InsertNoteCallerOpensSync_OpenConnection_AddsTheNotesAndLeavesItOpen()
    {
        using var source = EndToEndSources.App(postgres);
        using var connection = source.OpenConnection();
        CreateTemporaryNotes(connection);

        var rows = connection.InsertNoteCallerOpensSync(Items(2));

        rows.ShouldBe([new BatchNote(FirstId, 1, "Note 0."), new BatchNote(FirstId + 1, 2, "Note 1.")]);
        CountNotes(connection).ShouldBe(2);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Fact]
    public async Task InsertNoteInRepositoryCallerOpens_OpenConnection_AddsTheNotesAndLeavesItOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = await source.OpenConnectionAsync(token);
        await CreateTemporaryNotesAsync(connection, token);

        var rows = await new BatchQueries(connection).InsertNoteInRepositoryCallerOpens(Items(2), token);

        rows.ShouldBe([new BatchNote(FirstId, 1, "Note 0."), new BatchNote(FirstId + 1, 2, "Note 1.")]);
        (await CountNotesAsync(connection, token)).ShouldBe(2);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Fact]
    public void GetNoteCallerOpensSync_BorrowedOpen_ReadsTheRowAndLeavesItOpen()
    {
        using var source = EndToEndSources.App(postgres);
        using var connection = source.OpenConnection();

        var note = new BorrowedRepository(connection).GetNoteCallerOpensSync(new GetNoteCallerOpensSyncArgs(2));

        note.ShouldBe(Notes[1]);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    [Fact]
    public async Task ListNotesCallerOpens_BorrowedOpen_ReadsTheRowsAndLeavesItOpen()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = await source.OpenConnectionAsync(token);

        var notes = await new BorrowedRepository(connection).ListNotesCallerOpens(token).ToListAsync(token);

        notes.ShouldBe(Notes);
        connection.State.ShouldBe(ConnectionState.Open);
    }

    private static void ShouldBeRefused(InvalidOperationException thrown, string query, ConnectionState state) =>
        thrown.Message.ShouldBe($"The connection given to the query '{query}' is not open; its state is {state}.");

    private static NoteToAdd[] Items(int count) =>
        [.. Enumerable.Range(0, count).Select(static i => new NoteToAdd(FirstId + i, "Note " + i + ".", (i % 3) + 1))];

    // A temporary table notes of the connection, empty, which the query's notes names until the connection closes.
    private static async Task CreateTemporaryNotesAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var create = new NpgsqlCommand(CreateNotes, connection);
        _ = await create.ExecuteNonQueryAsync(token);
    }

    private static void CreateTemporaryNotes(NpgsqlConnection connection)
    {
        using var create = new NpgsqlCommand(CreateNotes, connection);
        _ = create.ExecuteNonQuery();
    }

    // The rows the method committed: the method begins its own transaction, and one that it disposed uncommitted would
    // have rolled them back.
    private static async Task<long> CountNotesAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var count = new NpgsqlCommand(CountOfNotes, connection);
        return (long)(await count.ExecuteScalarAsync(token))!;
    }

    private static long CountNotes(NpgsqlConnection connection)
    {
        using var count = new NpgsqlCommand(CountOfNotes, connection);
        return (long)count.ExecuteScalar()!;
    }
}
