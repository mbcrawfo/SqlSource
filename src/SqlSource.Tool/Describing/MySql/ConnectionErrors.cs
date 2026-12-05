using MySqlConnector;
using SqlSource.Tool.Describing.Describers;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// What MySqlConnector threw at <c>open</c>, as its answer holds it (<see cref="AtOpen" />), the describer's own errors
/// (<see cref="Own" />), and the describer's own texts for what a connection of the family cannot do.
/// </summary>
/// <remarks>
/// A session that could not be opened keeps the error's number and SQLSTATE and gets a fixed text of the describer's
/// own, chosen by the number and never by the text.  MySqlConnector's and the server's texts name the user, the
/// client's address, the database or a keyword of the value, and they would reach the output, the log and a capture.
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
    /// A refused port and an unknown host give a <c>1042</c> with no inner exception.  A certificate that the
    /// connection string's <c>SslMode</c> refuses gives one with an <c>AuthenticationException</c> inside, and a
    /// server that offers no TLS to a mode that requires it, as MariaDB 10.11's image does, one with none.  Each takes
    /// this text by its number.
    /// </remarks>
    public const string UnreachablePrefix = "MySqlConnector could not reach the server";

    /// <summary>A connection string that <c>MySqlConnectionStringBuilder</c> cannot read.</summary>
    public const string UnreadableConnectionString = "MySqlConnector cannot read the connection string";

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
        return new MySqlFamilyServerError(number, exception.SqlState, TextAtOpen(number));
    }

    /// <summary>
    /// The fixed text of an error at <c>open</c>, by its number: <see cref="LoginRefused" />,
    /// <see cref="UnknownDatabase" /> or <see cref="UnreachablePrefix" />, and
    /// <see cref="ConnectionTexts.SessionRefused" /> for any other.
    /// </summary>
    /// <param name="number">The error's number.</param>
    internal static string TextAtOpen(int number) =>
        number switch
        {
            AccessDenied => LoginRefused,
            BadDatabase => UnknownDatabase,
            UnableToConnectToHost => UnreachablePrefix,
            _ => ConnectionTexts.SessionRefused,
        };

    /// <summary>An error of the describer's own: number 0, no SQLSTATE, and the text.</summary>
    /// <param name="text">One of the describer's texts.</param>
    public static MySqlFamilyServerError Own(string text) => new(0, null, text);
}
