using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using SqlSource.Tool.Describing.Describers;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// The one thing of the family's describer that holds the connection's value, and the one place that makes a
/// <see cref="MySqlConnection" /> and a <see cref="MySqlCommand" />.  Nothing here runs until a <c>live</c> function
/// asks for it, so a replayed session touches no driver.
/// </summary>
/// <remarks>
/// <para>
/// The session has one <see cref="MySqlConnection" />, opened by the first call that needs it, from the value as
/// <see cref="Read" /> gives it.
/// </para>
/// <para>
/// A text of the user's reaches the server only through <see cref="PrepareAsync" />, which prepares it and returns what
/// the server answered, never the command, so nothing else can execute it.  After each prepare, and when a prepared
/// command of the describer's own is disposed, <see cref="ResetAsync" /> closes every statement of the session: the
/// driver has no public call that closes one.
/// </para>
/// <para>
/// The connection is opened from a <see cref="MySqlDataSource" /> of the session's own, built with the session's
/// <c>driverLog</c> as its logger factory, and disposed with the session.  The data source takes the log and
/// <c>MySqlConnectorLogManager.Provider</c> does not: the provider is the process's and is set once, before the
/// driver's first use, so two describes in parallel, as the tool's tests run them, would write each other's events
/// into one log, and generated code run in the process would log through it too.  A data source's factory is its
/// session's alone.  The cost is that the session's connection leaves the process-wide pool for the data source's,
/// which dies with the session.
/// </para>
/// <para>
/// A command's text is not a constant here, which is what <c>CA2100</c> flags: <c>.editorconfig</c> turns the rule off
/// for this file and says why.  Each caller passes a constant, and a name is passed as a value, never written into
/// the text.
/// </para>
/// </remarks>
/// <param name="connectionString">The connection's value.  It goes to the driver and to nothing else.</param>
/// <param name="driverLog">
/// Where MySqlConnector logs the session's connection, or null for a driver that logs nowhere.  It is the session's
/// alone.
/// </param>
internal sealed class MySqlFamilyConnection(string connectionString, ILoggerFactory? driverLog) : IAsyncDisposable
{
    /// <summary>
    /// The bound of a statement that waits on a metadata lock, in seconds, set at open and after every reset.  Nothing
    /// of MySqlConnector bounds one, neither a command's timeout nor a cancelled token, and the server's own bound is a
    /// year on MySQL and a day on MariaDB; with it the wait ends in error <c>1205</c> and the session stays usable.  30
    /// seconds is the other drivers' default command timeout, which the owner of the project chose for this one.
    /// </summary>
    internal const string LockWaitSql = "SET SESSION lock_wait_timeout = 30";

    // The character set MySqlConnector encodes and decodes with, which it chose at connect and never changes.  MySQL's
    // reset puts the session's back to the server's global one, which may be latin1, so it is set again after every
    // reset; its collation is then utf8mb4's default, which a reset on MariaDB keeps from the connect.
    private const string NamesSql = "SET NAMES utf8mb4";

    private MySqlConnection? _connection;
    private MySqlDataSource? _dataSource;

    /// <summary>
    /// The passwords of a connection string as MySqlConnector reads it, its <c>Password</c> and its
    /// <c>Certificate Password</c> that are not empty, or none when it cannot read it.
    /// </summary>
    /// <remarks>
    /// MySqlConnector 3.0.0 reads no password from an environment variable or a file: its assembly holds none of
    /// <c>MYSQL_PWD</c>, <c>MYSQL_TEST_LOGIN_FILE</c>, <c>my.cnf</c>, <c>.mylogin</c> or a read of the environment
    /// (the findings of the epic, <c>docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md</c>,
    /// "Connection string").  So the host's environment is not asked and the describer ignores it.
    /// </remarks>
    public static IReadOnlyList<string> SecretsOf(string connection)
    {
        if (Read(connection) is not { } builder)
        {
            return [];
        }

        var secrets = new List<string>(2);
        if (builder.Password is { Length: > 0 } password)
        {
            secrets.Add(password);
        }

        if (builder.CertificatePassword is { Length: > 0 } certificatePassword)
        {
            secrets.Add(certificatePassword);
        }

        return secrets;
    }

    /// <summary>
    /// The connection string as MySqlConnector writes it again, with <c>Ignore Prepare=False</c> that
    /// <see cref="Read" /> forces, or null when it cannot read it.  It is the only text the driver is handed, so the
    /// only one an error of the driver's can quote.
    /// </summary>
    public static string? RewriteOf(string connection) => Read(connection)?.ConnectionString;

    /// <summary>The version of the driver, its informational version without the commit after <c>+</c>.</summary>
    public static string? DriverVersion { get; } =
        typeof(MySqlConnection)
            .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
            is { } version
            ? version.Split('+')[0]
            : null;

    /// <summary>
    /// Whether the value sets <c>NoBackslashEscapes</c>, under which MySqlConnector writes a backslash of an
    /// unprepared value raw for the connection's whole life: false by default, and for a value it cannot read.
    /// </summary>
    public bool NoBackslashEscapes => Read(connectionString)?.NoBackslashEscapes ?? false;

    /// <summary>
    /// A builder of the value with <c>IgnorePrepare</c> set to false and nothing else changed, or null when
    /// MySqlConnector cannot read the value.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Under <c>IgnorePrepare=true</c> the driver's <c>Prepare()</c> does nothing, and the describer's prepare and its
    /// own commands rest on it.  Setting it writes <c>Ignore Prepare=False</c> into the builder's string even where it
    /// is already the default.
    /// </para>
    /// <para>
    /// The builder's constructor reads the text and nothing else, and throws an <see cref="ArgumentException" /> for a
    /// keyword it does not know, a text that is no list of keywords and values, and a value not of its keyword's kind
    /// or out of its range.  Whatever it throws is about the value, but for an <see cref="OutOfMemoryException" />,
    /// which is the process's, so any other is taken as a value it cannot read.
    /// </para>
    /// </remarks>
    internal static MySqlConnectionStringBuilder? Read(string connection)
    {
        try
        {
            return new MySqlConnectionStringBuilder(connection) { IgnorePrepare = false };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>Whether the session's connection has been opened and is open still.</summary>
    public bool IsOpen => _connection?.State == ConnectionState.Open;

    /// <summary>
    /// Prepares <paramref name="sql" /> on the server and gives what it answered, then resets the session, whatever
    /// the prepare's outcome, so that no statement stays open.  The one place that sends a text of the user's.
    /// </summary>
    /// <remarks>
    /// The command is made of the text with <see cref="CommandType.Text" /> and one parameter of no value for each
    /// name, so that it states what the describer means: the driver makes every <c>@name</c> a <c>?</c> whether the
    /// command holds it or not.  It never leaves this method, so nothing executes it.
    /// </remarks>
    /// <param name="sql">The text.</param>
    /// <param name="parameters">The names of its parameters, without their prefix.</param>
    /// <param name="cancellationToken">Ends the run.</param>
    /// <exception cref="MySqlException">The server refused the text, or the connection failed.</exception>
    /// <exception cref="UnusableException">
    /// The connection string is one MySqlConnector cannot read, or the connection is lost.
    /// </exception>
    /// <exception cref="System.IO.IOException">The server ended the session during the prepare.</exception>
    /// <exception cref="InvalidOperationException">The metadata could not be read: a bug of the pin.</exception>
    public async Task<PreparedRead> PrepareAsync(
        string sql,
        IReadOnlyList<string> parameters,
        CancellationToken cancellationToken
    )
    {
        var connection = await OpenAsync(cancellationToken);
        try
        {
            await using var command = new MySqlCommand(sql, connection) { CommandType = CommandType.Text };
            foreach (var name in parameters)
            {
                _ = command.Parameters.Add(new MySqlParameter { ParameterName = name });
            }

            await command.PrepareAsync(cancellationToken);
            return PreparedMetadata.Read(connection, sql);
        }
        finally
        {
            if (IsOpen)
            {
                await ResetAsync(cancellationToken);
            }
        }
    }

    /// <summary>
    /// Resets the session, which closes every statement it prepared, empties the driver's map of prepared texts, sets
    /// the session's character set to utf8mb4 again, and bounds the wait on a metadata lock again.
    /// </summary>
    /// <remarks>
    /// <c>ResetConnectionAsync</c> sends <c>COM_RESET_CONNECTION</c>, which closes the session's statements, clears its
    /// user variables and puts back the global <c>sql_mode</c> and every other session variable; it keeps
    /// <c>DATABASE()</c> and does not run <c>init_connect</c> again.  On MySQL it also puts the character set back to
    /// the server's global one, which MySqlConnector does not follow: it encodes and decodes utf8mb4 whatever the
    /// session says, so the session is set to utf8mb4 again.  It leaves the driver's map of the texts it prepared, so a
    /// text prepared again would send nothing and executing it would fail with <c>1243</c>:
    /// <see cref="PreparedMetadata.ClearPreparedStatements" /> empties it (the findings of the epic,
    /// <c>docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md</c>, "Reflection").
    /// </remarks>
    /// <param name="cancellationToken">Ends the run.</param>
    /// <exception cref="MySqlException">The connection failed.</exception>
    public async Task ResetAsync(CancellationToken cancellationToken)
    {
        var connection = await OpenAsync(cancellationToken);
        await connection.ResetConnectionAsync(cancellationToken);
        PreparedMetadata.ClearPreparedStatements(connection);
        await using (var names = new MySqlCommand(NamesSql, connection))
        {
            _ = await names.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var bound = new MySqlCommand(LockWaitSql, connection);
        _ = await bound.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// A command of the describer's own on the session's connection, with <paramref name="values" /> added.  One that
    /// carries a value is prepared before it is handed out, so that the value travels in the binary protocol and is
    /// never written into a text the driver sends.  Its caller disposes it, which resets the session when the command
    /// was prepared, so that its statement is closed too.
    /// </summary>
    /// <param name="text">The command's text, a constant of the caller's.</param>
    /// <param name="values">The command's parameters, none for a command that carries no value.</param>
    /// <param name="cancellationToken">Ends the run.</param>
    /// <exception cref="MySqlException">The server could not be reached or refused.</exception>
    /// <exception cref="UnusableException">The connection string is one MySqlConnector cannot read.</exception>
    public async Task<MySqlFamilyOwnCommand> OwnCommandAsync(
        string text,
        IReadOnlyList<MySqlParameter> values,
        CancellationToken cancellationToken
    )
    {
        var command = new MySqlCommand(text, await OpenAsync(cancellationToken));
        try
        {
            foreach (var value in values)
            {
                _ = command.Parameters.Add(value);
            }

            if (values.Count > 0)
            {
                await command.PrepareAsync(cancellationToken);
            }
        }
        catch
        {
            await command.DisposeAsync();
            throw;
        }

        return new MySqlFamilyOwnCommand(command, values.Count > 0 ? ResetAsync : null);
    }

    // The session's connection, opened by the first call.  The value is read here, so that a value MySqlConnector
    // cannot read is the answer of the call that needed the connection, with the describer's own text.  A connection
    // that is no longer open, which the server or the driver ended, is never opened again: every later call is refused
    // as lost, as MySqlConnector would refuse it with an exception of no number.
    private async Task<MySqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        if (_connection is not null)
        {
            return _connection.State == ConnectionState.Open
                ? _connection
                : throw new UnusableException(ConnectionTexts.LostConnection);
        }

        var builder =
            Read(connectionString) ?? throw new UnusableException(ConnectionErrors.UnreadableConnectionString);
        var source = new MySqlDataSourceBuilder(builder.ConnectionString);
        if (driverLog is not null)
        {
            _ = source.UseLoggerFactory(driverLog);
        }

        var dataSource = source.Build();
        MySqlConnection? connection = null;
        try
        {
            connection = dataSource.CreateConnection();
            await connection.OpenAsync(cancellationToken);
        }
        catch
        {
            if (connection is not null)
            {
                await connection.DisposeAsync();
            }

            await dataSource.DisposeAsync();
            throw;
        }

        _dataSource = dataSource;
        _connection = connection;
        return connection;
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        if (_dataSource is not null)
        {
            await _dataSource.DisposeAsync();
        }
    }

    /// <summary>The connection without its value.</summary>
    public override string ToString() => nameof(MySqlFamilyConnection);

    /// <summary>
    /// Why the connection cannot be used, in the describer's own words: one of the texts of
    /// <see cref="ConnectionErrors" />.  MySqlConnector's <see cref="MySqlException" /> has no public constructor, so
    /// the describer's own refusals are this.
    /// </summary>
    /// <remarks>
    /// It derives from <see cref="InvalidOperationException" /> and has the standard constructors for the reasons
    /// <c>DescriberFaultException</c> gives: S3871, CA1515 and CA1032.  It holds no inner exception.
    /// </remarks>
    internal sealed class UnusableException : InvalidOperationException
    {
        public UnusableException()
            : base(ConnectionErrors.UnreadableConnectionString) { }

        public UnusableException(string message)
            : base(message) { }

        public UnusableException(string message, Exception innerException)
            : base(message)
        {
            // Dropped, as the class says: MySqlConnector's text may quote the value.
            _ = innerException;
        }
    }
}

/// <summary>
/// A command of the describer's own, made by <see cref="MySqlFamilyConnection.OwnCommandAsync" />, which shows how to
/// execute it and nothing of the <see cref="MySqlCommand" /> inside it.
/// </summary>
/// <remarks>
/// Unprepared, MySqlConnector writes each value into the text of a <c>COM_QUERY</c> itself, and under
/// <c>NoBackslashEscapes=true</c> on a session without the mode a value can end its own string (the findings of the
/// epic, <c>docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md</c>, "The describer's own SQL and
/// backslash escapes").  So executing one that holds a value and is not prepared is a bug, refused before anything is
/// sent.
/// </remarks>
internal sealed class MySqlFamilyOwnCommand : IAsyncDisposable
{
    private readonly MySqlCommand _command;
    private readonly Func<CancellationToken, Task>? _reset;

    /// <summary>A command of the describer's own, with what closes its statement.</summary>
    /// <param name="command">The command, prepared when it carries a value.</param>
    /// <param name="reset">
    /// What closes the statement once the command is disposed, or null when it is not prepared.
    /// </param>
    internal MySqlFamilyOwnCommand(MySqlCommand command, Func<CancellationToken, Task>? reset)
    {
        _command = command;
        _reset = reset;
    }

    /// <summary>
    /// A command of the text and the values on no connection, which is never prepared: for a test of the refusal,
    /// which needs no server.
    /// </summary>
    internal static MySqlFamilyOwnCommand Unprepared(string text, IReadOnlyList<MySqlParameter> values)
    {
        var command = new MySqlCommand(text);
        foreach (var value in values)
        {
            _ = command.Parameters.Add(value);
        }

        return new MySqlFamilyOwnCommand(command, null);
    }

    /// <summary>Executes the command and reads its rows.  Its caller disposes the reader.</summary>
    /// <param name="cancellationToken">Ends the run.</param>
    /// <exception cref="InvalidOperationException">
    /// The command holds a value and is not prepared: a bug, refused before anything is sent.
    /// </exception>
    /// <exception cref="MySqlException">The server refused the command, or the connection failed.</exception>
    public async Task<MySqlDataReader> ExecuteReaderAsync(CancellationToken cancellationToken)
    {
        if (_command.Parameters.Count > 0 && !_command.IsPrepared)
        {
            throw new InvalidOperationException(
                "The describer's own command holds a value and is not prepared, so the driver would write the value "
                    + "into its text."
            );
        }

        return await _command.ExecuteReaderAsync(cancellationToken);
    }

    /// <summary>
    /// Disposes the command and, when it was prepared, resets the session, which closes its statement on the server.
    /// The reader is disposed first, by its caller.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await _command.DisposeAsync();
        if (_reset is not null && _command.Connection?.State == ConnectionState.Open)
        {
            await _reset(CancellationToken.None);
        }
    }
}
