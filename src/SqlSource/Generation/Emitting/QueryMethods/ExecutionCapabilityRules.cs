using SqlSource.Generation.Emitting.QueryMethods.CollectionMethods;
using SqlSource.Generation.Methods;
using SqlSource.Parsing;
using SqlSource.Settings;

namespace SqlSource.Generation.Emitting.QueryMethods;

/// <summary>
/// Decides the <see cref="ExecutionCapabilities" /> of a query's method, from its engine, its shape, whether it
/// streams, whether it takes a transaction and whether it is a collection method.  It runs in the output step, as the
/// method is written, and its result is never cached.
/// </summary>
internal static class ExecutionCapabilityRules
{
    // The flags that check or refuse the transaction a method takes.
    private const ExecutionCapabilities TransactionFlags =
        ExecutionCapabilities.RefusesCompletedTransaction
        | ExecutionCapabilities.ChecksRollbackAtRead
        | ExecutionCapabilities.ChecksRollbackAfterDatabaseError;

    /// <summary>
    /// The method's capabilities, from one switch over its engine.  A new engine adds its row here, and a new flag is
    /// for a new behaviour, named for the behaviour: a body that differs by engine is an arm of the writer's switch,
    /// not a flag of its own; see <c>docs/architecture/generator.md</c>, "Adding a database engine".
    /// </summary>
    /// <remarks>
    /// <para>
    /// A PostgreSQL query is one statement, so its reader has no later result, and Npgsql's disposal of the reader
    /// throws an error the rest of the query raised, so it needs none of them.
    /// </para>
    /// <para>
    /// A MySQL or MariaDB query is one statement too, so it has no later result to drain, and needs none of them.
    /// </para>
    /// <para>
    /// SQL Server, <see cref="ExecutionCapabilities.RefusesCompletedTransaction" />, on every method: a transaction
    /// that has completed, whose <c>Connection</c> is null, given to a command runs it outside any transaction, which
    /// commits on its own, and the rollback check would blame the query for a rollback it did not cause.  A streaming
    /// method refuses it when its loop starts, so a transaction that completes between the call and the loop is
    /// refused too.
    /// </para>
    /// <para>
    /// SQL Server, <see cref="ExecutionCapabilities.DrainsLaterResults" />, on a method that reads rows: SqlClient
    /// raises an error that a later statement of the batch holds only when <c>NextResultAsync</c> reaches it, and
    /// drops it when the reader is disposed.  The method's own throws do not drain, so that a later statement's error
    /// never replaces one.  A method that reads no rows runs <c>ExecuteNonQueryAsync</c>, which reads every result.
    /// </para>
    /// <para>
    /// SQL Server, <see cref="ExecutionCapabilities.ChecksRollbackAtRead" />, on a method that reads rows: an exception
    /// of the method's own leaves the rest of the batch to the reader's disposal, which drops an error there that rolls
    /// back the transaction unannounced, so a catch reports it.
    /// </para>
    /// <para>
    /// SQL Server, <see cref="ExecutionCapabilities.ChecksRollbackAfterDatabaseError" />, on a method that reads rows:
    /// a database error at a row, or one that a drain of the later results throws, before a return, after a stream's
    /// loop or at its early exit, leaves the rest of the batch unread, and a later error there can roll the
    /// transaction back.  The transaction's <c>Connection</c> is still set when
    /// the read throws, even when that error itself rolled it back, so a catch reads the rest of the batch, disposes
    /// the reader, and reports the rollback only when a later error was raised and the <c>Connection</c> is then
    /// null; otherwise the database's error is thrown as it is.
    /// </para>
    /// <para>
    /// SQL Server, <see cref="ExecutionCapabilities.DrainsWhenLeftAtARow" />, on a method that streams: a break, a
    /// throw in the loop's body or a disposal disposes the iterator at its yield, and the rest of the batch can hold
    /// an error that the caller is to see, which the reader's disposal would drop.
    /// </para>
    /// <para>
    /// A collection method, whose <see cref="QueryMethod.Batch" /> is set, on SQL Server, has
    /// <see cref="ExecutionCapabilities.RefusesCompletedTransaction" />, and neither drain: each result set of its
    /// batch is an item's, so it has no later result to drain, and it never streams.  One that reads rows has
    /// <see cref="ExecutionCapabilities.ChecksRollbackAtRead" /> and
    /// <see cref="ExecutionCapabilities.ChecksRollbackAfterDatabaseError" />, for the caller's transaction, as a query
    /// method has them: an item's error or an exception of the method's own leaves the rest of the chunk's batch to be
    /// read, and an error there can roll the transaction back.  The transaction it begins itself is rolled back by its
    /// body, <see cref="BatchWriter" />, whatever the flags.
    /// </para>
    /// <para>
    /// SQL Server, <see cref="ExecutionCapabilities.ChecksResultSetsMatchItems" />, on a collection method that reads
    /// rows: a statement of the query can return a result set of its own, which the reader cannot tell from the next
    /// item's, so a result set without the output's columns, a command without one, or one after the last command's
    /// is refused.  A method that reads no rows runs <c>ExecuteNonQueryAsync</c>, whose result sets do not matter.
    /// </para>
    /// <para>
    /// A collection method on PostgreSQL, <see cref="ExecutionCapabilities.FindsFailedItemByCompletion" />, of every
    /// shape: Npgsql 10 names the command of a database error, <c>BatchCommand</c>, only when the connection string
    /// sets <c>Include Failed Batched Command</c>, where Npgsql 8 and 9 always name it.  Npgsql sets a command's
    /// <c>StatementType</c> when the command completes, and leaves the failed command and every command after it at
    /// <c>Unknown</c>, with or without a reader, so the first command still at <c>Unknown</c> is the failed one.
    /// </para>
    /// <para>
    /// SQL Server, <see cref="ExecutionCapabilities.RestoresSessionIsolation" />, on a collection method whose mode
    /// begins a transaction of its own, every mode but <see cref="TransactionMode.Off" />:
    /// <c>BeginTransactionAsync</c> sets the session's level, to the level it names or, under
    /// <see cref="TransactionMode.On" />, to read committed, SqlClient's default, which SQL Server keeps after the
    /// transaction ends, and the pool keeps when the connection is closed and opened again, so every later statement
    /// outside a transaction on that session would run at the method's level.  The method reads the level before it
    /// begins its transaction and sets it back after.  PostgreSQL's level is the transaction's alone.
    /// </para>
    /// <para>
    /// A repository's method, whose <see cref="QueryMethod.Source" /> gives its connection, takes no transaction, so it
    /// has none of the flags about one, <see cref="TransactionFlags" />; it keeps the drains, and the restore of the
    /// session's level, which is about the transaction it begins itself.
    /// </para>
    /// </remarks>
    public static ExecutionCapabilities Of(QueryMethod method)
    {
        var capabilities = OfEngine(method);
        return method.Source is null ? capabilities : capabilities & ~TransactionFlags;
    }

    private static ExecutionCapabilities OfEngine(QueryMethod method)
    {
        var readsRows = method.Shape is ResultShape.Many or ResultShape.One or ResultShape.OneOptional;
        return method.Engine switch
        {
            DatabaseEngine.PostgreSql when method.Batch is not null =>
                ExecutionCapabilities.FindsFailedItemByCompletion,
            DatabaseEngine.PostgreSql => ExecutionCapabilities.None,
            DatabaseEngine.SqlServer when method.Batch is { } batch => ExecutionCapabilities.RefusesCompletedTransaction
                | (
                    readsRows
                        ? ExecutionCapabilities.ChecksRollbackAtRead
                            | ExecutionCapabilities.ChecksRollbackAfterDatabaseError
                            | ExecutionCapabilities.ChecksResultSetsMatchItems
                        : ExecutionCapabilities.None
                )
                | (
                    BeginsItsOwn(batch.Transaction)
                        ? ExecutionCapabilities.RestoresSessionIsolation
                        : ExecutionCapabilities.None
                ),
            DatabaseEngine.SqlServer => ExecutionCapabilities.RefusesCompletedTransaction
                | (
                    readsRows
                        ? ExecutionCapabilities.DrainsLaterResults
                            | ExecutionCapabilities.ChecksRollbackAtRead
                            | ExecutionCapabilities.ChecksRollbackAfterDatabaseError
                        : ExecutionCapabilities.None
                )
                | (method.Streams ? ExecutionCapabilities.DrainsWhenLeftAtARow : ExecutionCapabilities.None),
            DatabaseEngine.MySql or DatabaseEngine.MariaDb when method.Batch is not null =>
                throw UnreleasedEngines.FilledBy("3-4"),
            // Which flags about the transaction a read needs is unit 3-3's.
            DatabaseEngine.MySql or DatabaseEngine.MariaDb => ExecutionCapabilities.None,
            _ => throw UnexpectedEnumValueException.Of(method.Engine),
        };
    }

    // Whether the mode begins a transaction of the method's own when the caller has none.
    private static bool BeginsItsOwn(TransactionMode mode) =>
        mode switch
        {
            TransactionMode.Off => false,
            TransactionMode.On
            or TransactionMode.ReadUncommitted
            or TransactionMode.ReadCommitted
            or TransactionMode.RepeatableRead
            or TransactionMode.Serializable
            or TransactionMode.Snapshot => true,
            _ => throw UnexpectedEnumValueException.Of(mode),
        };

    /// <summary>
    /// Whether <paramref name="capabilities" /> holds <paramref name="flag" />, without the boxing of
    /// <c>Enum.HasFlag</c> on <c>netstandard2.0</c>.
    /// </summary>
    public static bool Has(this ExecutionCapabilities capabilities, ExecutionCapabilities flag) =>
        (capabilities & flag) == flag;
}
