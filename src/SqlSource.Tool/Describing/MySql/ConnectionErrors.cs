using System.Security.Authentication;
using MySqlConnector;
using SqlSource.Tool.Describing.Describers;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// What MySqlConnector threw at <c>open</c> (<see cref="AtOpen" />) and at a later call (<see cref="Of" />), as their
/// answers hold it, the describer's own errors (<see cref="Own" />), and the describer's own texts for what a
/// connection of the family cannot do.
/// </summary>
/// <remarks>
/// <para>
/// A session that could not be opened keeps the error's number and SQLSTATE and gets a fixed text of the describer's
/// own, chosen by the number and never by the text.  MySqlConnector's and the server's texts name the user, the
/// client's address, the database or a keyword of the value, and they would reach the output, the log and a capture.
/// </para>
/// <para>
/// A later call keeps the server's message but for a lost connection, a lock waited on too long, a privilege the
/// account lacks and an object refused to the account.  The server checks privileges at prepare, and their messages
/// read "denied to user 'u'@'host'", which would put the account and the client's address into a capture and a bundle.
/// A fixed text replaces the message, and it is not cut out of it: the message's words differ by engine and by the
/// server's language.  The number still says which kind of object, and the query says which.
/// </para>
/// </remarks>
internal static class ConnectionErrors
{
    /// <summary>The error <c>1045</c> at <c>open</c>: a user or a password that the server refused.</summary>
    public const string LoginRefused = "the server refused the login";

    /// <summary>
    /// The error <c>1049</c> at <c>open</c>: the connection string names a database the server lacks.
    /// </summary>
    public const string UnknownDatabase = "the server has no such database";

    /// <summary>
    /// The error <c>1042</c> at <c>open</c>: a server MySqlConnector could not reach, or a TLS connection it could not
    /// make.  The text is this alone, with no reason after it.
    /// </summary>
    /// <remarks>
    /// A refused port and an unknown host give a <c>1042</c> with no inner exception, and so does a server that offers
    /// no TLS to a mode that requires it, as MariaDB 10.11's image does; each takes this text.  A certificate that the
    /// connection string's <c>SslMode</c> refuses, or a handshake that fails otherwise, gives one with an
    /// <c>AuthenticationException</c> inside, and takes <see cref="ConnectionTexts.CertificateRefused" /> instead.
    /// </remarks>
    public const string UnreachablePrefix = "MySqlConnector could not reach the server";

    /// <summary>
    /// The error <c>1044</c> at <c>open</c>: the account may not use the database the connection string names.  The
    /// server's message names the account and its host.
    /// </summary>
    public const string DatabaseRefused = "the server refused the account the database";

    /// <summary>A connection string that <c>MySqlConnectionStringBuilder</c> cannot read.</summary>
    public const string UnreadableConnectionString = "MySqlConnector cannot read the connection string";

    /// <summary>The error <c>1142</c> at a later call: the account lacks a privilege on a table.</summary>
    public const string TableDenied = "the account lacks a privilege on a table the query names";

    /// <summary>The error <c>1143</c> at a later call: the account lacks a privilege on a column.</summary>
    public const string ColumnDenied = "the account lacks a privilege on a column the query names";

    /// <summary>
    /// The error <c>1044</c> at a later call: the account lacks a privilege on a database.  The findings saw it only at
    /// an open, a table of a database the account cannot reach being <c>1142</c>; the row is kept for a server that
    /// differs.
    /// </summary>
    public const string DatabaseDenied = "the account lacks a privilege on a database the query names";

    /// <summary>
    /// The error <c>1045</c> at a later call: the server refused the account an object the query names, as a
    /// <c>SQL SECURITY DEFINER</c> view whose definer no longer exists.  Its message names the account and its host.
    /// </summary>
    public const string ObjectRefused = "the account is refused an object the query names";

    /// <summary>The error <c>1370</c> at a later call: the account lacks a privilege on a routine.</summary>
    public const string RoutineDenied = "the account lacks a privilege on a routine the query names";

    // The numbers of the errors that a later call reads, the same on every image of both engines: ER_LOCK_WAIT_TIMEOUT,
    // which the session's lock_wait_timeout gives a statement that waits on a lock, then ER_TABLEACCESS_DENIED_ERROR,
    // ER_COLUMNACCESS_DENIED_ERROR, ER_DBACCESS_DENIED_ERROR and ER_PROCACCESS_DENIED_ERROR.
    private const int LockWaitTimeout = 1205;
    private const int TableAccessDenied = 1142;
    private const int ColumnAccessDenied = 1143;
    private const int DatabaseAccessDenied = 1044;
    private const int RoutineAccessDenied = 1370;

    // The numbers of the errors that open reads, the same on every image of both engines: ER_ACCESS_DENIED_ERROR,
    // ER_BAD_DB_ERROR, and MySqlConnector's UnableToConnectToHost, which has no SQLSTATE.
    private const int AccessDenied = 1045;
    private const int BadDatabase = 1049;
    private const int UnableToConnectToHost = 1042;

    /// <summary>
    /// What <c>open</c> answers for what MySqlConnector threw: the error's number and SQLSTATE, with the text of
    /// <see cref="TextAtOpen" />.
    /// </summary>
    public static MySqlFamilyServerError AtOpen(MySqlException exception)
    {
        var number = (int)exception.ErrorCode;
        return new MySqlFamilyServerError(
            number,
            exception.SqlState,
            TextAtOpen(number, ExceptionChain.Find<AuthenticationException>(exception) is not null)
        );
    }

    /// <summary>
    /// The fixed text of an error at <c>open</c>, by its number: <see cref="LoginRefused" />,
    /// <see cref="DatabaseRefused" />, <see cref="UnknownDatabase" /> or <see cref="UnreachablePrefix" />, which a
    /// failed TLS handshake replaces with <see cref="ConnectionTexts.CertificateRefused" />, and
    /// <see cref="ConnectionTexts.SessionRefused" /> for any other.
    /// </summary>
    /// <param name="number">The error's number.</param>
    /// <param name="handshakeFailed">Whether an <see cref="AuthenticationException" /> is in the error's chain.</param>
    internal static string TextAtOpen(int number, bool handshakeFailed) =>
        number switch
        {
            AccessDenied => LoginRefused,
            DatabaseAccessDenied => DatabaseRefused,
            BadDatabase => UnknownDatabase,
            UnableToConnectToHost => handshakeFailed ? ConnectionTexts.CertificateRefused : UnreachablePrefix,
            _ => ConnectionTexts.SessionRefused,
        };

    /// <summary>
    /// What a call after <c>open</c> answers for what MySqlConnector threw: the error's number and SQLSTATE, with the
    /// text of <see cref="TextOf" />.
    /// </summary>
    /// <param name="exception">What MySqlConnector threw.</param>
    /// <param name="open">Whether the session's connection is still open.</param>
    public static MySqlFamilyServerError Of(MySqlException exception, bool open)
    {
        var number = (int)exception.ErrorCode;
        return new MySqlFamilyServerError(number, exception.SqlState, TextOf(number, exception.Message, open));
    }

    /// <summary>
    /// The text of an error at a call after <c>open</c>: <see cref="ConnectionTexts.LostConnection" /> on a connection
    /// that is no longer open, whatever the number; <see cref="ConnectionTexts.NoAnswerInTime" /> for <c>1205</c>; the
    /// text of each privilege and of <c>1045</c>; and the server's message for any other.
    /// </summary>
    /// <param name="number">The error's number.</param>
    /// <param name="message">The message of the server or of MySqlConnector.</param>
    /// <param name="open">Whether the session's connection is still open.</param>
    internal static string TextOf(int number, string message, bool open) =>
        !open
            ? ConnectionTexts.LostConnection
            : number switch
            {
                LockWaitTimeout => ConnectionTexts.NoAnswerInTime,
                TableAccessDenied => TableDenied,
                ColumnAccessDenied => ColumnDenied,
                DatabaseAccessDenied => DatabaseDenied,
                RoutineAccessDenied => RoutineDenied,
                AccessDenied => ObjectRefused,
                _ => message,
            };

    /// <summary>An error of the describer's own: number 0, no SQLSTATE, and the text.</summary>
    /// <param name="text">One of the describer's texts.</param>
    public static MySqlFamilyServerError Own(string text) => new(0, null, text);
}
