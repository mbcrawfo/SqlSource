using System.Globalization;
using SqlSource.Diagnostics;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql.Columns;
using SqlSource.Tool.Describing.MySql.Statements;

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

    // The numbers that HelpOf reads on both engines: ER_NON_UNIQ_ERROR, ER_NO_SUCH_TABLE, the four privileges the
    // server checks at prepare and ER_LOCK_WAIT_TIMEOUT.
    private const int AmbiguousColumn = 1052;
    private const int NoSuchTable = 1146;
    private const int TableAccessDenied = 1142;
    private const int ColumnAccessDenied = 1143;
    private const int RoutineAccessDenied = 1370;
    private const int DatabaseAccessDenied = 1044;
    private const int LockWaitTimeout = 1205;

    private const string AmbiguousColumnHelp = "name the column with its table or its alias";

    private const string NoSuchTableHelp =
        "a table is looked up in the connection's database: name a table of another database with its database, "
        + "db.table";

    private const string GrantHelp =
        "grant the account of the connection string what the query reads, or describe with an account that has it";

    private const string LockHelp =
        "another session holds a lock on a table the query names, as an ALTER TABLE does; describe again once it ends";

    // The help of SQLSRC226 at "describe parameters" and of SQLSRC262.
    private const string DeclareHelp = "declare the parameter's type with -- param:";

    // The help of SQLSRC226 for a parameter in a select list.
    private const string SelectListHelp =
        "a parameter in a select list gives its column a type that the value sent may not have; keep the parameter "
        + "out of the select list";

    // The help of SQLSRC228: the types DeclaredType reads.
    private const string DeclaredTypeHelp =
        "declare tinyint, smallint, mediumint, int or bigint, each with unsigned or not, char(n), varchar(n) or text";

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
    /// <c>SQLSRC228</c> for a declaration that <see cref="DeclaredType.Read" /> does not read.  Nothing of the query is
    /// sent, so there is no server line.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="parameter">The declared parameter.</param>
    /// <param name="written">The parameter as the SQL writes it, its prefix included.</param>
    public static DescribeFailure DeclaredTypeRefused(
        DescribeRequest query,
        SqlQueryParameter parameter,
        string written
    ) =>
        DescribeFailures.DeclaredType(
            query,
            new DeclaredParameter(written, parameter.Type),
            DeclaredType.NotRead,
            DescribeStep.ResolveType,
            EquatableArray<string>.Empty,
            DeclaredTypeHelp
        );

    /// <summary>
    /// <c>SQLSRC225</c>: the server or MySqlConnector refused the prepare, with the message's text and its line.  The
    /// text is the one <see cref="ConnectionErrors.TextOf" /> chose by the error's number, and the help is the one
    /// <see cref="HelpOf" /> chose by the same number and the engine's rows: the map of an error to its failure.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="error">The error of <c>prepare</c>.</param>
    /// <param name="flavour">The engine of the describer, whose rows hold the help of a number it alone gives.</param>
    public static DescribeFailure Rejected(DescribeRequest query, MySqlFamilyServerError error, MySqlFlavour flavour) =>
        new(
            ToolDiagnostics.ServerRejectedQuery,
            new EquatableArray<string>([query.Name, error.Message]),
            DescribeStep.DescribeColumns,
            ServerLines(error),
            HelpOf(error, flavour)
        );

    /// <summary>
    /// The help that mends an error of <c>prepare</c>, chosen by its number: none for a lost connection, whose text is
    /// the describer's own whatever the number, then the help of the numbers both engines give, then the flavour's own
    /// row, and none for any other number.
    /// </summary>
    /// <param name="error">The error of <c>prepare</c>.</param>
    /// <param name="flavour">The engine of the describer.</param>
    internal static string? HelpOf(MySqlFamilyServerError error, MySqlFlavour flavour) =>
        error.Message == ConnectionTexts.LostConnection
            ? null
            : error.Number switch
            {
                AmbiguousColumn => AmbiguousColumnHelp,
                NoSuchTable => NoSuchTableHelp,
                TableAccessDenied or ColumnAccessDenied or RoutineAccessDenied or DatabaseAccessDenied => GrantHelp,
                LockWaitTimeout => LockHelp,
                _ => flavour.ServerErrorOf(error.Number)?.Help,
            };

    /// <summary>
    /// <c>SQLSRC230</c>: the driver made more than one statement of the text.  It prepared each and ran none, and the
    /// server raised nothing, so there is no server line.
    /// </summary>
    /// <param name="query">The query.</param>
    public static DescribeFailure SeveralStatements(DescribeRequest query) =>
        new(
            ToolDiagnostics.QueryHasSeveralStatements,
            new EquatableArray<string>([query.Name]),
            DescribeStep.DescribeColumns,
            EquatableArray<string>.Empty,
            "make the query one statement"
        );

    /// <summary>
    /// <c>SQLSRC231</c> at <c>check parameters</c>: the lexer reads another number of parameter uses in the text than
    /// MySqlConnector sent the server.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="uses">The uses the lexer reads.</param>
    /// <param name="definitions">The parameters' definitions that the prepare answered.</param>
    public static DescribeFailure ParametersDiffer(DescribeRequest query, int uses, int definitions) =>
        new(
            ToolDiagnostics.ParametersReadDifferently,
            new EquatableArray<string>([
                MySqlFamilySession.DriverName,
                query.Name,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"SqlSource reads {uses} uses of parameters and {MySqlFamilySession.DriverName} {definitions}"
                ),
            ]),
            DescribeStep.CheckParameters,
            EquatableArray<string>.Empty,
            "a -- variable: marker or a versioned comment can make the two read the text differently: write the text "
                + "so that both read the same parameters"
        );

    /// <summary>
    /// <c>SQLSRC226</c> at <c>describe columns</c>: a parameter is used in the select list of a statement with
    /// columns, whose column the server types from the marker and not from the value sent.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="written">The parameter as the SQL writes it, its prefix included.</param>
    public static DescribeFailure ParameterInSelectList(DescribeRequest query, string written) =>
        new(
            ToolDiagnostics.ParameterTypeNotDetermined,
            new EquatableArray<string>([written, query.Name]),
            DescribeStep.DescribeColumns,
            EquatableArray<string>.Empty,
            SelectListHelp
        );

    /// <summary>
    /// <c>SQLSRC226</c> at <c>describe parameters</c>: no use of an undeclared parameter votes for a type, or one
    /// that votes has a definition the describer does not read, as MariaDB's <c>NULL</c>.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="written">The parameter as the SQL writes it, its prefix included.</param>
    public static DescribeFailure NoParameterType(DescribeRequest query, string written) =>
        new(
            ToolDiagnostics.ParameterTypeNotDetermined,
            new EquatableArray<string>([written, query.Name]),
            DescribeStep.DescribeParameters,
            EquatableArray<string>.Empty,
            DeclareHelp
        );

    /// <summary>
    /// <c>SQLSRC262</c>: two uses of an undeclared parameter that vote give it two types, the first and the first
    /// that differs from it, in order of use.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="written">The parameter as the SQL writes it, its prefix included.</param>
    /// <param name="first">The type of the first use that votes.</param>
    /// <param name="second">The type of the first use that votes otherwise.</param>
    public static DescribeFailure UsesDisagree(
        DescribeRequest query,
        string written,
        MySqlType first,
        MySqlType second
    ) =>
        new(
            ToolDiagnostics.CopiesHaveDifferentTypes,
            new EquatableArray<string>([written, query.Name, first.Name, second.Name]),
            DescribeStep.DescribeParameters,
            EquatableArray<string>.Empty,
            DeclareHelp
        );

    /// <summary>
    /// <c>SQLSRC229</c>: a column's wire type is not one the describer reads.  The server raised nothing, so there is
    /// no server line.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="column">The column and the name of its wire type.</param>
    public static DescribeFailure ColumnType(DescribeRequest query, RefusedColumn column) =>
        new(
            ToolDiagnostics.ColumnTypeNotSupported,
            new EquatableArray<string>([column.Name, query.Name, column.WireType]),
            DescribeStep.DescribeColumns,
            EquatableArray<string>.Empty,
            "cast the column to a type the describer reads"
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
