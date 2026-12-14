using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using MySqlConnector;
using SqlSource.Tool.Describing.Describers;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// What runs on a session's connection: the SQL the describer sends, and the function that asks the server each call
/// of the describer.  A function of this class is the <c>live</c> one of its call, and under a replay none runs.
/// </summary>
/// <remarks>
/// In each function, what the server or MySqlConnector can cause is the answer's error, through
/// <see cref="ConnectionErrors" />.  A session the server ended reaches a function as an <see cref="IOException" />,
/// MySqlConnector's <c>MySqlEndOfStreamException</c>, or, when the socket's read is aborted, as the socket's own
/// <see cref="SocketException" />, which MySqlConnector passes on as it is: on Windows a session that MariaDB 10.11
/// killed gives one.  Neither is a <see cref="MySqlException" />, and each is the lost connection.  Any of them thrown
/// once the token is cancelled is the cancellation, and passes through as one.  Anything else is a bug.
/// </remarks>
internal sealed class MySqlFamilyLive(MySqlFamilyConnection connection, MySqlFlavour flavour)
{
    /// <summary>The name of the session's <c>sql_mode</c> among the settings of <c>open</c>.</summary>
    public const string SessionMode = "sql_mode";

    /// <summary>
    /// The name of the global <c>sql_mode</c> among the settings of <c>open</c>, to which a reset puts the session's
    /// back.
    /// </summary>
    public const string GlobalMode = "GLOBAL.sql_mode";

    /// <summary>The name of the session's <c>collation_connection</c> among the settings of <c>open</c>.</summary>
    public const string Collation = "collation_connection";

    // The server's version, the session's and the global sql_mode, the session's collation, which the one after the
    // reset replaces, and its database, in the order of the answer of "open".  VERSION() and not the handshake's
    // version, which starts with 5.5.5- on MariaDB before 11.0; the global mode because a connection that a pool hands
    // out again has been reset to it.
    private const string OpenSql =
        "SELECT VERSION(), @@SESSION.sql_mode, @@GLOBAL.sql_mode, @@SESSION.collation_connection, DATABASE()";

    // The session's collation after open's reset, which sets utf8mb4 again: the one every prepare runs under.
    private const string CollationSql = "SELECT @@SESSION.collation_connection";

    /// <summary>
    /// Opens the connection, bounds the wait on a metadata lock, and reads the server, the settings and the
    /// database; then resets the session, which bounds the wait again.  Neither command carries a value, so neither is
    /// prepared.
    /// </summary>
    /// <remarks>
    /// The answer is read first, as the session was set up at connect, since the refusal of <c>NoBackslashEscapes</c>
    /// needs the mode <c>init_connect</c> left.  The reset then puts the session on the global <c>sql_mode</c> the
    /// answer also holds, so every prepare, the first included, runs under that mode: without it the first prepare of a
    /// run would read the session as <c>init_connect</c> left it, and each later one, after a reset, the global mode.
    /// The collation is read after the reset, which sets utf8mb4 again, so it is the one the prepares run under.
    /// </remarks>
    /// <param name="token">Ends the call.</param>
    public Task<MySqlFamilyOpenAnswer> OpenAsync(CancellationToken token) =>
        AnswerAsync(
            async () =>
            {
                await using (
                    var setting = await connection.OwnCommandAsync(MySqlFamilyConnection.LockWaitSql, [], token)
                )
                {
                    await using var settingRows = await setting.ExecuteReaderAsync(token);
                }

                var answer = await ReadOpenAsync(token);
                await connection.ResetAsync(token);
                return answer with
                {
                    Settings =
                    [
                        answer.Settings![0],
                        answer.Settings[1],
                        new MySqlFamilySetting(Collation, await ReadCollationAsync(token)),
                    ],
                };
            },
            ConnectionErrors.AtOpen,
            static error => new MySqlFamilyOpenAnswer(null, null, null, null, null, error),
            token
        );

    /// <summary>
    /// Prepares the request's text and gives the definitions the server answered, or why it refused.  The session is
    /// reset after it, whatever its outcome (<see cref="MySqlFamilyConnection.PrepareAsync" />).
    /// </summary>
    /// <param name="request">The text and the names of its parameters.</param>
    /// <param name="token">Ends the call.</param>
    public Task<MySqlFamilyPrepareAnswer> PrepareAsync(MySqlFamilyPrepareRequest request, CancellationToken token) =>
        AnswerAsync(
            async () =>
            {
                var read = await connection.PrepareAsync(request.Sql, request.Parameters, token);
                return new MySqlFamilyPrepareAnswer(read.Statements, read.Columns, read.Parameters, null);
            },
            exception => ConnectionErrors.Of(exception, connection.IsOpen, flavour),
            static error => new MySqlFamilyPrepareAnswer(null, null, null, error),
            token
        );

    // The collation of the session after its reset, under which every prepare runs.
    private async Task<string> ReadCollationAsync(CancellationToken token)
    {
        await using var command = await connection.OwnCommandAsync(CollationSql, [], token);
        await using var reader = await command.ExecuteReaderAsync(token);
        return await reader.ReadAsync(token)
            ? reader.GetString(0)
            : throw new InvalidOperationException("The server answered the collation of 'open' with no row.");
    }

    // The answer of "open", read before the session is reset; its collation is replaced by the one after.
    private async Task<MySqlFamilyOpenAnswer> ReadOpenAsync(CancellationToken token)
    {
        await using var command = await connection.OwnCommandAsync(OpenSql, [], token);
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token))
        {
            throw new InvalidOperationException("The server answered 'open' with no row.");
        }

        return new MySqlFamilyOpenAnswer(
            reader.GetString(0),
            MySqlFamilyConnection.DriverVersion,
            [
                new MySqlFamilySetting(SessionMode, reader.GetString(1)),
                new MySqlFamilySetting(GlobalMode, reader.GetString(2)),
                new MySqlFamilySetting(Collation, reader.GetString(3)),
            ],
            await reader.IsDBNullAsync(4, token) ? null : reader.GetString(4),
            connection.NoBackslashEscapes,
            null
        );
    }

    /// <summary>
    /// Runs a call and gives its answer, or the answer of the error the server, MySqlConnector or the connection gave.
    /// A <see cref="MySqlException" /> thrown once the token is cancelled is the cancellation.  Internal for the
    /// container tests, which give it a call that the server refuses, with its token cancelled and not.
    /// </summary>
    /// <param name="call">What the call runs.</param>
    /// <param name="errorOf">
    /// What the call's answer keeps of a <see cref="MySqlException" />: <see cref="ConnectionErrors.AtOpen" /> for
    /// <c>open</c>, <see cref="ConnectionErrors.Of" /> for a later call.
    /// </param>
    /// <param name="failed">The call's answer that holds an error.</param>
    /// <param name="token">The token the call runs under.</param>
    internal static async Task<TAnswer> AnswerAsync<TAnswer>(
        Func<Task<TAnswer>> call,
        Func<MySqlException, MySqlFamilyServerError> errorOf,
        Func<MySqlFamilyServerError, TAnswer> failed,
        CancellationToken token
    )
    {
        try
        {
            return await call();
        }
        catch (MySqlException) when (token.IsCancellationRequested)
        {
            throw new OperationCanceledException(token);
        }
        catch (MySqlException exception)
        {
            return failed(errorOf(exception));
        }
        catch (MySqlFamilyConnection.UnusableException exception)
        {
            return failed(ConnectionErrors.Own(exception.Message));
        }
        catch (Exception exception)
            when ((exception is IOException or SocketException) && token.IsCancellationRequested)
        {
            throw new OperationCanceledException(token);
        }
        catch (Exception exception) when (exception is IOException or SocketException)
        {
            return failed(ConnectionErrors.Own(ConnectionTexts.LostConnection));
        }
    }
}
