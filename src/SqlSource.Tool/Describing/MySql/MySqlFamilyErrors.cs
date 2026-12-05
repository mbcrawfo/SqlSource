using System.Globalization;
using SqlSource.Diagnostics;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Describers;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// What the server said, or what the describer refuses before it asks, as the failure a run reports at the query.
/// One id for each cause a user mends differently.
/// </summary>
internal static class MySqlFamilyErrors
{
    public const string OpenHelp =
        "check that the server is running, and that the connection string names it, a user it accepts and the database";

    // The help of SQLSRC301.  It never says to add NoBackslashEscapes, on any path: a connection string with it, used
    // by generated code on a session without the mode, lets every string parameter end its literal.
    private const string NoBackslashEscapesHelp =
        "remove NoBackslashEscapes from the connection string: without it no string parameter can end its literal";

    /// <summary>
    /// <c>SQLSRC224</c>: no session.  Every failure of <c>open</c> is this one, whatever its number: a refused login
    /// and a missing database are not the server rejecting a query.
    /// </summary>
    /// <param name="error">The error of <c>open</c>, with the describer's fixed text.</param>
    /// <param name="database">The database.</param>
    public static DescribeFailure Open(MySqlFamilyServerError error, string database) =>
        DescribeFailures.Open(database, ServerLines(error), OpenHelp);

    /// <summary>
    /// <c>SQLSRC300</c>: the server is of the family's other engine.  Nothing of a query is sent, and the failure holds
    /// no server line: the server said nothing wrong.
    /// </summary>
    /// <param name="database">The database.</param>
    /// <param name="server">The flavour of the server's version.</param>
    /// <param name="version">The server's version, as it gave it.</param>
    /// <param name="describer">The flavour of the describer, which the dialect of the database's files chose.</param>
    public static DescribeFailure WrongServer(
        string database,
        MySqlFlavour server,
        string version,
        MySqlFlavour describer
    ) =>
        new(
            ToolDiagnostics.ServerIsAnotherEngine,
            new EquatableArray<string>([
                database,
                server.EngineName,
                version,
                SqlDialectName.Canonical(describer.Dialect),
            ]),
            null,
            EquatableArray<string>.Empty,
            "describe against a "
                + describer.EngineName
                + " server, or set the dialect of the database's files to '"
                + SqlDialectName.Canonical(server.Dialect)
                + "'"
        );

    /// <summary>
    /// <c>SQLSRC301</c>: the connection string sets <c>NoBackslashEscapes</c>, and the session's or the global
    /// <c>sql_mode</c> lacks <c>NO_BACKSLASH_ESCAPES</c>.  The failure holds no server line.
    /// </summary>
    /// <param name="database">The database.</param>
    public static DescribeFailure NoBackslashEscapes(string database) =>
        new(
            ToolDiagnostics.NoBackslashEscapesWithoutTheMode,
            new EquatableArray<string>([database]),
            null,
            EquatableArray<string>.Empty,
            NoBackslashEscapesHelp
        );

    /// <summary>
    /// <c>SQLSRC235</c>: the server is older than its engine's floor.  Nothing of a query is sent, and the failure
    /// holds no server line: the server said nothing.
    /// </summary>
    /// <param name="database">The database.</param>
    /// <param name="flavour">The flavour of the describer and of the server, which are the same here.</param>
    /// <param name="version">The server's version, as it gave it.</param>
    public static DescribeFailure VersionNotSupported(string database, MySqlFlavour flavour, string version) =>
        DescribeFailures.VersionNotSupported(
            database,
            flavour.EngineName,
            version,
            flavour.Floor.ToString(),
            "upgrade the server, or describe against a database of "
                + flavour.EngineName
                + " "
                + flavour.Floor.ToString()
                + " or later"
        );

    /// <summary>
    /// The <c>server:</c> line of an error: <c>Error 1045 (28000): text</c>, without the parentheses when it has no
    /// SQLSTATE, or the text alone for an error of the describer's own, whose number is 0.
    /// </summary>
    public static EquatableArray<string> ServerLines(MySqlFamilyServerError error) =>
        new([
            error switch
            {
                { Number: 0 } => error.Message,
                { SqlState: null } => string.Create(
                    CultureInfo.InvariantCulture,
                    $"Error {error.Number}: {error.Message}"
                ),
                _ => string.Create(
                    CultureInfo.InvariantCulture,
                    $"Error {error.Number} ({error.SqlState}): {error.Message}"
                ),
            },
        ]);
}
