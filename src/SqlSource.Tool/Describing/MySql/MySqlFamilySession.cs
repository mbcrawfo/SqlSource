using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql.Columns;
using SqlSource.Tool.Describing.MySql.Statements;
using SqlSource.Tool.Logging;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// A session with one database of MySQL or MariaDB.  Every call it makes to the server goes through the exchange, and
/// the connection is opened inside a <c>live</c> function and nowhere else.
/// </summary>
/// <remarks>
/// <para>
/// <c>open</c> bounds the session's wait on a metadata lock, then reads the server's version, the session's and the
/// global <c>sql_mode</c>, the session's collation and its database (<see cref="MySqlFamilyLive.OpenAsync" />).
/// What it answers is refused in this order, and a server that passes every check opens.
/// </para>
/// <list type="number">
/// <item>
/// An error is <c>SQLSRC224</c>, with the error's number and the describer's fixed text.
/// </item>
/// <item>
/// A server of the family's other engine, by its version (<see cref="MySqlFlavour.OfServer" />), is
/// <c>SQLSRC300</c>.  It comes before the floor: MariaDB 10.11 is above MySQL's 8.4, so a floor checked first would
/// let a MariaDB server describe a <c>mysql</c> file.
/// </item>
/// <item>
/// A connection string that sets <c>NoBackslashEscapes</c> on a server whose session or global <c>sql_mode</c> lacks
/// <c>NO_BACKSLASH_ESCAPES</c> is <c>SQLSRC301</c>.  MySqlConnector's escaping of an unprepared value is the option's
/// alone, for the connection's whole life: it never follows the session's mode, at open, after <c>SET SESSION</c> or
/// after a reset.  With the option it writes a backslash raw, so on a session without the mode a value ends its own
/// string.  Both modes are read because a connection of generated code can have either: a new one has the session's,
/// which <c>init_connect</c> may have changed, and one a pool hands out again has been reset to the global mode, and
/// does not run <c>init_connect</c> again.  Nothing else of the option or the modes is refused: without the option no
/// value can end its string, whatever the mode, and the option with both modes is consistent.  The describer's own
/// commands do not rest on this, since those that carry a value are prepared; it stops a sidecar being described
/// through a connection string that makes generated code injectable.
/// </item>
/// <item>
/// A server below its engine's floor (<see cref="MySqlFlavour.Floor" />) is <c>SQLSRC235</c>.
/// </item>
/// </list>
/// <para>
/// A describe asks one call, <c>prepare</c>, and its answer is the server's alone: no catalog, no origin and no plan.
/// It goes in this order, and the first failure ends it.
/// </para>
/// <list type="number">
/// <item>
/// Each declared type is read (<see cref="DeclaredType.Read" />) before anything is sent, and the first in the list's
/// order that is not read is <c>SQLSRC228</c>.  A declaration is never sent to the server, so nothing else checks it.
/// </item>
/// <item>
/// <c>prepare</c>, of the text and the names of its parameters.  An error is <c>SQLSRC225</c>.
/// </item>
/// <item>
/// More than one statement is <c>SQLSRC230</c>: the driver split the text and prepared each piece, which ran nothing.
/// </item>
/// <item>
/// The parameter uses the lexer reads (<see cref="ParameterUses.Read" />) are as many as the definitions, or it is
/// <c>SQLSRC231</c>.
/// </item>
/// <item>
/// In a statement with columns, a use in a select list is <c>SQLSRC226</c>: the server types its column from the
/// marker, not from the value sent.  It comes before the types, so that a user is not told to declare a parameter and
/// then refused for its column.
/// </item>
/// <item>
/// Each parameter's type, in the list's order: declared, or the type the definitions at its uses vote for.
/// </item>
/// <item>
/// No column is a statement without rows.  Otherwise the columns (<see cref="MySqlFamilyColumns.Build" />), with the
/// plan <c>skipped</c> and the table match <c>no-origin</c>; a column of a type the describer does not read is
/// <c>SQLSRC229</c>.
/// </item>
/// </list>
/// </remarks>
internal sealed partial class MySqlFamilySession : DescriberSession
{
    public const string DriverName = "MySqlConnector";

    // The mode under which the server reads a backslash in a string as itself, and which NoBackslashEscapes assumes.
    private const string NoBackslashEscapesMode = "NO_BACKSLASH_ESCAPES";

    private readonly IRunLog _log;
    private readonly MySqlFamilyLive _live;
    private readonly MySqlFlavour _flavour;

    private MySqlFamilySession(
        OpenRequest request,
        IRunLog log,
        MySqlFamilyConnection connection,
        MySqlFamilyLive live,
        MySqlFlavour flavour,
        ServerInfo server,
        string? database
    )
        : base(request.Exchange, request.Time, server)
    {
        _log = log;
        _live = live;
        _flavour = flavour;
        Connection = connection;
        Database = database;
    }

    /// <summary>The session's connection, for the container tests to ask on.</summary>
    internal MySqlFamilyConnection Connection { get; }

    /// <summary>
    /// <c>DATABASE()</c>: the session's database, the one whose columns will have an origin, or null when the
    /// connection names none.
    /// </summary>
    internal string? Database { get; }

    /// <summary>Asks <c>open</c>, and gives the session of the server that answered.</summary>
    /// <param name="flavour">The engine of the describer, which the dialect of the database's files chose.</param>
    /// <param name="request">The database, its connection, the exchange and the clock.</param>
    /// <param name="log">Where the session writes the event of each call after <c>open</c>.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    public static Task<Outcome<IDescribeSession, DescribeFailure>> OpenAsync(
        MySqlFlavour flavour,
        OpenRequest request,
        IRunLog log,
        CancellationToken cancellationToken
    )
    {
        // The driver's factory is the run's log, which the run closes, so disposing it does nothing.
#pragma warning disable CA2000
        var connection = new MySqlFamilyConnection(request.Connection, MySqlConnectorRunLogger.For(log));
#pragma warning restore CA2000
        var live = new MySqlFamilyLive(connection, flavour);
        return OpenAsync(
            request,
            connection,
            new SessionOpening<MySqlFamilyOpenRequest, MySqlFamilyOpenAnswer>(
                MySqlFamilyCallNames.Open,
                MySqlFamilyOpenRequest.Instance,
                (_, token) => live.OpenAsync(token),
                answer => RefusalOf(answer, flavour, request.Database),
                ServerOf,
                (_, server) => flavour.Floor.Excludes(server.Version),
                server => MySqlFamilyErrors.VersionNotSupported(request.Database, flavour, server.Version),
                (answer, server) =>
                    new MySqlFamilySession(request, log, connection, live, flavour, server, answer.Database)
            ),
            cancellationToken
        );
    }

    /// <summary>
    /// The description of a query from the server's prepare alone, in the order of the class's remarks: each
    /// parameter's type, and the columns of a statement with rows, or none for a statement without.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The answer to <c>prepare</c> holds no error and lacks a member the describe reads.
    /// </exception>
    public override async Task<Outcome<QueryDescription, DescribeFailure>> DescribeAsync(
        DescribeRequest request,
        CancellationToken cancellationToken
    )
    {
        var rules = SqlDialectRules.For(request.DialectChoice);
        var declaredTypes = new MySqlType?[request.Parameters.Count];
        for (var index = 0; index < request.Parameters.Count; index++)
        {
            var parameter = request.Parameters[index];
            if (parameter.Type is not { } text)
            {
                continue;
            }

            declaredTypes[index] = DeclaredType.Read(text);
            if (declaredTypes[index] is null)
            {
                return Failed(
                    MySqlFamilyErrors.DeclaredTypeRefused(request, parameter, rules.ParameterPrefix + parameter.Name)
                );
            }
        }

        var answer = await PrepareAsync(
            request.Name,
            new MySqlFamilyPrepareRequest(
                request.Sql,
                [.. request.Parameters.Select(static parameter => parameter.Name)]
            ),
            cancellationToken
        );
        if (answer.Error is { } error)
        {
            return Failed(MySqlFamilyErrors.Rejected(request, error, _flavour));
        }

        var statements =
            answer.Statements
            ?? throw new InvalidOperationException("The answer to 'prepare' holds no statements and no error.");
        if (statements > 1)
        {
            return Failed(MySqlFamilyErrors.SeveralStatements(request));
        }

        var definitions = Answered(answer.Parameters, "parameters");
        var columns = Answered(answer.Columns, "columns");
        var uses = ParameterUses.Read(request.Sql, rules);
        if (uses.Count != definitions.Count)
        {
            return Failed(MySqlFamilyErrors.ParametersDiffer(request, uses.Count, definitions.Count));
        }

        if (
            columns.Count > 0
            && uses.Where(static use => use.InSelectList).Select(static use => use.Name).FirstOrDefault() is { } listed
        )
        {
            return Failed(MySqlFamilyErrors.ParameterInSelectList(request, rules.ParameterPrefix + listed));
        }

        var parameters = new List<DescribedParameter>(request.Parameters.Count);
        for (var index = 0; index < request.Parameters.Count; index++)
        {
            var described = DescribedOf(
                request,
                request.Parameters[index],
                declaredTypes[index],
                uses,
                definitions,
                rules.ParameterPrefix
            );
            if (!described.Succeeded)
            {
                return Failed(described.Failure);
            }

            parameters.Add(described.Value);
        }

        var describedParameters = new EquatableArray<DescribedParameter>([.. parameters]);
        if (columns.Count == 0)
        {
            return Outcome<QueryDescription, DescribeFailure>.Of(
                new QueryDescription(SidecarResultKind.None, describedParameters, null, null, null, null)
            );
        }

        var built = MySqlFamilyColumns.Build(columns);
        if (!built.Succeeded)
        {
            return Failed(MySqlFamilyErrors.ColumnType(request, built.Failure));
        }

        return Outcome<QueryDescription, DescribeFailure>.Of(
            new QueryDescription(
                SidecarResultKind.Rows,
                describedParameters,
                built.Value,
                null,
                SidecarValues.Plan.Skipped,
                SidecarValues.TableMatch.NoOrigin
            )
        );
    }

    public override ValueTask DisposeAsync() => Connection.DisposeAsync();

    // The failure of an answer, in the order of the class's remarks but the floor, which DescriberSession checks
    // after: its error, a server of the other engine, then the one unsafe pairing of NoBackslashEscapes; or null.
    private static DescribeFailure? RefusalOf(MySqlFamilyOpenAnswer answer, MySqlFlavour flavour, string database)
    {
        if (answer.Error is { } error)
        {
            return MySqlFamilyErrors.Open(error, database);
        }

        if (answer.Version is { } version && MySqlFlavour.OfServer(version) is var server && server != flavour)
        {
            return MySqlFamilyErrors.WrongServer(database, server, version, flavour);
        }

        if (
            answer.NoBackslashEscapes == true
            && !(
                HasNoBackslashEscapes(answer.Settings, MySqlFamilyLive.SessionMode)
                && HasNoBackslashEscapes(answer.Settings, MySqlFamilyLive.GlobalMode)
            )
        )
        {
            return MySqlFamilyErrors.NoBackslashEscapes(database);
        }

        return null;
    }

    // Whether the setting of that name holds the mode, its names compared whole and exactly; a setting the answer
    // does not hold has no mode.
    private static bool HasNoBackslashEscapes(IReadOnlyList<MySqlFamilySetting>? settings, string name) =>
        settings?.FirstOrDefault(setting => string.Equals(setting.Name, name, StringComparison.Ordinal)) is { } setting
        && setting.Value.Split(',').Contains(NoBackslashEscapesMode, StringComparer.Ordinal);

    private static ServerInfo ServerOf(MySqlFamilyOpenAnswer answer) =>
        ServerOf(
            answer.Version,
            DriverName,
            answer.DriverVersion,
            (answer.Settings ?? []).Select(static setting => new ServerSetting(setting.Name, setting.Value))
        );
}
