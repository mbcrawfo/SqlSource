using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.Postgres.Columns;
using SqlSource.Tool.Describing.Postgres.Statements;
using SqlSource.Tool.Describing.Postgres.Types;
using SqlSource.Tool.Describing.Postgres.Walk;
using SqlSource.Tool.Describing.Postgres.Walk.Expressions;
using SqlSource.Tool.Logging;

namespace SqlSource.Tool.Describing.Postgres;

/// <summary>
/// A session with one PostgreSQL database.  Every call it makes to the server goes through the exchange, and the
/// connection is made inside a <c>live</c> function and nowhere else.
/// </summary>
/// <remarks>
/// A query is described through one prepared statement: <c>PREPARE</c> takes a declared type as written, resolves
/// it, checks it against every use of its parameter, and infers the rest.  The statement is then described through
/// an <c>EXECUTE</c> that is never run, which gives its columns.  For a query that the outer-join gate lets in, or
/// one with a column the plan may answer, of no origin, of a view or written by an <c>INSERT</c>, an <c>EXPLAIN</c> of
/// that <c>EXECUTE</c> under <c>force_generic_plan</c> gives the plan that <see cref="NullabilityWalk" /> walks.
/// Every call from <c>prepare</c> to <c>deallocate</c> runs in one transaction that <c>prepare</c> begins and
/// <c>deallocate</c> rolls back, so that a pooler in transaction mode keeps the describe on one backend
/// (<see cref="PostgresConnection.BeginDescribeAsync" />).  A prepared
/// statement is session state and survives a rollback, so it is freed in a <c>finally</c>, inside the transaction;
/// one left behind would be a leak until the session ends.  Its name is a counter, since the name is part of a
/// request and a capture must be the same each time it is recorded.
/// </remarks>
internal sealed partial class PostgresSession : DescriberSession
{
    public const string DriverName = "Npgsql";

    /// <summary>The oldest major version of PostgreSQL the describer supports.</summary>
    public const int MinimumMajorVersion = 14;

    // The floor a server is compared with: MinimumMajorVersion.
    private static readonly ServerFloor Floor = new(MinimumMajorVersion);

    // The first major that refuses a partition a generated column over its parent's plain one.
    private const int MajorOfPartitionsThatKeepWrittenValues = 16;

    private readonly string _database;
    private readonly IRunLog _log;
    private readonly PostgresLive _live;
    private readonly IReadOnlyList<string> _explainSettings;
    private int _statements;

    private PostgresSession(
        OpenRequest request,
        IRunLog log,
        PostgresConnection connection,
        PostgresLive live,
        ServerInfo server,
        IReadOnlyList<string> explainSettings
    )
        : base(request.Exchange, request.Time, server)
    {
        _database = request.Database;
        _log = log;
        _live = live;
        Connection = connection;
        _explainSettings = explainSettings;
    }

    /// <summary>
    /// The session's connection.  The container tests ask on it what a describe left behind:
    /// <c>pg_prepared_statements</c> shows the statements of its own session alone.
    /// </summary>
    internal PostgresConnection Connection { get; }

    /// <summary>Asks <c>open</c>, and gives the session of the server that answered.</summary>
    /// <param name="request">The database, its connection, the exchange and the clock.</param>
    /// <param name="log">Where the session's events go.</param>
    /// <param name="explainSettings">
    /// The settings of the planner that every <c>explain</c> carries: none, but in a test and under <c>replay</c>.
    /// </param>
    /// <param name="cancellationToken">Ends the call.</param>
    public static Task<Outcome<IDescribeSession, DescribeFailure>> OpenAsync(
        OpenRequest request,
        IRunLog log,
        IReadOnlyList<string> explainSettings,
        CancellationToken cancellationToken
    )
    {
        var connection = new PostgresConnection(request.Connection, log);
        var live = new PostgresLive(connection);
        return OpenAsync(
            request,
            connection,
            new SessionOpening<PostgresOpenRequest, PostgresOpenAnswer>(
                PostgresCallNames.Open,
                PostgresOpenRequest.Instance,
                (_, token) => live.OpenAsync(token),
                answer => answer.Error is { } error ? PostgresErrors.Open(error, request.Database) : null,
                ServerOf,
                static (_, server) => Floor.Excludes(server.Version),
                server => PostgresErrors.VersionNotSupported(request.Database, server.Version),
                (_, server) => new PostgresSession(request, log, connection, live, server, explainSettings)
            ),
            cancellationToken
        );
    }

    public override async Task<Outcome<QueryDescription, DescribeFailure>> DescribeAsync(
        DescribeRequest request,
        CancellationToken cancellationToken
    )
    {
        // Before anything is sent: one statement, of a kind PREPARE takes, with no "$n" of its own, and every declared
        // type written as a type name.
        if (ParameterPlaceholders.Rewrite(request.Sql, request.Parameters) is not { } sql)
        {
            return Failed(PostgresErrors.SeveralStatements(request));
        }

        if (StatementShape.RefusedKind(request.Sql) is { } kind)
        {
            return Failed(PostgresErrors.NotDescribable(request, kind));
        }

        if (StatementShape.PositionalParameter(request.Sql) is { } written)
        {
            return Failed(PostgresErrors.PositionalParameter(request, written));
        }

        var types = ParameterPlaceholders.TypeList(request.Parameters);
        if (!types.Succeeded)
        {
            return Failed(PostgresErrors.TypeRefused(request, types.Failure.Parameter, types.Failure.Reason));
        }

        // The counter advances for a prepare that fails too: a name is used once.
        _statements++;
        var prepare = new PostgresPrepareRequest(
            string.Create(CultureInfo.InvariantCulture, $"sqlsource_{_statements}"),
            sql,
            types.Value
        );
        var prepared = await PrepareAsync(request.Name, prepare, cancellationToken);
        if (prepared.Error is { } error)
        {
            // There is no statement to free.
            return Failed(PostgresErrors.Prepare(error, request, prepare, _database));
        }

        try
        {
            return await DescribePreparedAsync(request, prepare.Statement, prepared, cancellationToken);
        }
        finally
        {
            // With the describe's own token: a cancelled describe leaves the statement and the transaction to die
            // with its session, because a cancelled run must not wait on a server, and the run closes the session
            // next.  The error of the call is never reported.
            _ = await DeallocateAsync(
                request.Name,
                new PostgresDeallocateRequest(prepare.Statement),
                cancellationToken
            );
        }
    }

    // What is asked of a statement that was prepared, in this order: its columns, the tables they name, and every
    // type that the parameters, the columns and their origins have, once; the server's spelling of each type with
    // each modifier the built types need, once; Npgsql's own reading of the SQL; and, for a query with rows that is
    // gated or has a column the plan may answer, of no origin, of a view or written by an INSERT, its generic plan,
    // then the ancestors of the relations an Append of the plan may scan as partitions, and, for such a column, the
    // relations the plan scans that "tables" did not answer and which of the names of CatalogOverloads the plan prints
    // another schema holds, or pg_catalog holds as an object that is not built in, and, when it changes an answer,
    // whether any cast joins two families of SetOperationTypes and whether a BEFORE row trigger can change a value an
    // INSERT writes.
    // The table match is made last and asks nothing: it reads the nullability the walk set.
    private async Task<Outcome<QueryDescription, DescribeFailure>> DescribePreparedAsync(
        DescribeRequest request,
        string statement,
        PostgresPrepareAnswer prepared,
        CancellationToken cancellationToken
    )
    {
        var (parameterOids, arguments) = ParameterOids(request, prepared);

        var answer = await ColumnsAsync(
            request.Name,
            new PostgresColumnsRequest(statement, request.Parameters.Count),
            cancellationToken
        );
        if (answer.Error is { } refused)
        {
            return Failed(PostgresErrors.Columns(refused, request, _database));
        }

        var columns =
            answer.Columns
            ?? throw new InvalidOperationException("The answer to 'columns' holds no columns and no error.");

        var tables = await TablesOfAsync(request.Name, columns, cancellationToken);
        if (!tables.Succeeded)
        {
            return Failed(PostgresErrors.Tables(tables.Failure, request));
        }

        // Another session may have dropped a table or a column since "columns": that is the server's change and not
        // a bug.
        var found = ColumnOrigin.FindAll(columns, tables.Value);
        if (!found.Succeeded)
        {
            return Failed(PostgresErrors.SchemaChanged(request, DescribeStep.Catalog, found.Failure));
        }

        var origins = found.Value;

        // After "tables": the type of an origin attribute is where a domain is found, so the one request of "types"
        // needs the catalog's answer.
        var rows = await RowsOfAsync(
            request.Name,
            [
                .. parameterOids,
                .. columns.Select(static column => column.TypeOid),
                .. origins.OfType<ColumnOrigin>().Select(static origin => origin.Attribute.TypeOid),
            ],
            cancellationToken
        );
        if (!rows.Succeeded)
        {
            return Failed(PostgresErrors.Types(rows.Failure, request));
        }

        var types = CheckTypes(request, parameterOids, columns, origins, rows.Value);
        if (!types.Succeeded)
        {
            return Failed(PostgresErrors.SchemaChanged(request, DescribeStep.ResolveType, types.Failure));
        }

        var spellings = await SpellingsOfAsync(
            request.Name,
            parameterOids,
            columns,
            origins,
            types.Value,
            cancellationToken
        );
        if (!spellings.Succeeded)
        {
            return Failed(PostgresErrors.Types(spellings.Failure, request));
        }

        var parameters = TypeParameters(request, parameterOids, types.Value, spellings.Value);
        if (!parameters.Succeeded)
        {
            return Failed(parameters.Failure);
        }

        // A statement without rows has nothing a join could null-extend.
        var gated = columns.Count > 0 && OuterJoinGate.IsGated(request.Sql);
        var built = BuildColumns(request, columns, origins, types.Value, spellings.Value, gated);
        if (!built.Succeeded)
        {
            return Failed(built.Failure);
        }

        if (await CheckAsync(request, parameters.Value, columns, types.Value, cancellationToken) is { } differs)
        {
            return Failed(differs);
        }

        // After the check, for a gated query and for one with a column the plan may answer (NeedsThePlan): any other
        // query, a relation's whole column list among them, pays nothing.
        WalkOutcome? walked = null;
        if (gated || NeedsThePlan(request.Sql, built.Value, origins))
        {
            var walk = await WalkAsync(
                request,
                new WalkInput(statement, arguments, built.Value, origins),
                new WalkScope(
                    gated,
                    OldAndNewNames.Of(request.Sql, Versions.LeadingMajor(Server.Version)),
                    PostgresSearchPath.PutsCatalogFirst(SettingOf("search_path")),
                    tables.Value,
                    ColumnTypes: [.. columns.Select(static column => column.TypeOid)],
                    DistrustsJoinReduction: request.Parameters.Any(static parameter => parameter.HasNegatedUse),
                    ParameterCount: parameterOids.Count,
                    ValuesNeverNull: SettingOf("standard_conforming_strings") == "on"
                        ? ValuesStatement.NeverNullColumns(request.Sql)
                        : null,
                    PartitionsKeepWrittenValues: Versions.LeadingMajor(Server.Version)
                        >= MajorOfPartitionsThatKeepWrittenValues
                ),
                cancellationToken
            );
            if (!walk.Succeeded)
            {
                return Failed(walk.Failure);
            }

            walked = walk.Value;
        }

        var recorded = RecordedColumns(built.Value, walked);

        // After everything that sets a column's nullability: the last check of the match reads it.
        var match = MatchOf(request, recorded, origins);
        return Described(parameters.Value, recorded, walked?.Plan ?? SidecarValues.Plan.NotNeeded, match);
    }

    // Whether a query that is not gated has a column the plan may answer: one of no origin, one of a view, or a
    // nullable column of a table that an INSERT may have written a value into.  A relation's whole column list keeps
    // the relation's answers, so that it keeps the model named after the relation.
    private static bool NeedsThePlan(string sql, IReadOnlyList<SidecarColumn> columns, ColumnOrigin?[] origins) =>
        !PostgresTableMatcher.ListsARelation(columns, origins)
        && (
            origins.Any(ReadsAnEntry)
            || (
                OuterJoinGate.NamesInsert(sql)
                && origins.Where((origin, index) => origin is not null && columns[index].Nullable != false).Any()
            )
        );

    // Whether the column is answered from its entry of the plan's root: one of no origin, or of a view.
    private static bool ReadsAnEntry(ColumnOrigin? origin) => origin is null or { Table.Relkind: "v" };

    // A setting as "open" read it, or null.
    private string? SettingOf(string name) =>
        Server.Settings.FirstOrDefault(setting => string.Equals(setting.Name, name, StringComparison.Ordinal))?.Value;

    // Asks for the generic plan of the statement, with a NULL for each of its arguments, and walks it.  A plan the
    // server will not give is no fault of the query: the error is logged and never reported, and the columns keep
    // the heuristic, as they do when the text is no plan.  The one error that is reported is 26000, a statement
    // that is gone although "prepare" made it in the same transaction: the connection does not keep a session, and
    // the describe is no longer of this query.
    private async Task<Outcome<WalkOutcome, DescribeFailure>> WalkAsync(
        DescribeRequest request,
        WalkInput input,
        WalkScope scope,
        CancellationToken cancellationToken
    )
    {
        var (statement, arguments, columns, origins) = input;
        var answer = await ExplainAsync(
            request.Name,
            new PostgresExplainRequest(statement, arguments, _explainSettings),
            cancellationToken
        );

        if (answer.Error is { SqlState: PostgresErrors.InvalidSqlStatementName } gone)
        {
            return Outcome<WalkOutcome, DescribeFailure>.Failed(
                PostgresErrors.SessionNotKept(
                    _database,
                    DescribeStep.Explain,
                    PostgresErrors.ServerLinesWithoutPosition(gone)
                )
            );
        }

        WalkOutcome outcome;
        if (answer.Error is not null)
        {
            outcome = NullabilityWalk.Unavailable(WalkReasons.ExplainFailed, columns);
        }
        else if (answer.Plan is { } text && PlanNode.Read(text) is { } root)
        {
            var partitions = await PartitionsOfAsync(request, root, cancellationToken);
            var cache = new PlanInstancesCache(root, partitions, scope.DistrustsJoinReduction);
            var target = NullabilityWalk.InsertTargetOf(root);
            var readsValues = target is not null || origins.Any(ReadsAnEntry);
            var relations = await RelationsOfAsync(request, root, readsValues, scope.Tables, cancellationToken);
            var alone = await OverloadsOfAsync(request, root, readsValues, scope, cancellationToken);
            var read = scope with { Tables = relations, CatalogAlone = alone };
            outcome = NullabilityWalk.Run(cache, columns, origins, read);
            if (scope.CatalogFunctionsFirst && readsValues)
            {
                var typed = NullabilityWalk.Run(cache, columns, origins, read with { NoCastAcrossFamilies = true });
                if (
                    !NullabilityWalk.SameAnswers(outcome, typed)
                    && await CastsAsync(request.Name, SetOperationTypes.CrossFamilyPairs, cancellationToken)
                        is { Error: null, AnyCast: false }
                )
                {
                    outcome = typed;
                    read = read with { NoCastAcrossFamilies = true };
                }
            }

            // A value the INSERT writes stands only where no BEFORE row trigger can change it, which is asked only
            // when it would change an answer.
            if (target is not null)
            {
                var written = NullabilityWalk.Run(cache, columns, origins, read with { WrittenValuesStand = true });
                if (
                    !NullabilityWalk.SameAnswers(outcome, written)
                    && await TriggersAsync(request.Name, new PostgresTriggersRequest(target), cancellationToken)
                        is { Error: null, AnyBeforeInsert: false }
                )
                {
                    outcome = written;
                }
            }
        }
        else
        {
            outcome = NullabilityWalk.Unavailable(WalkReasons.Unreadable, columns);
        }

        PostgresEvents.Walk(_log, request.Name, outcome);
        return Outcome<WalkOutcome, DescribeFailure>.Of(outcome);
    }

    // The ancestors of each relation the members of the plan's Appends scan, for the walk to tell a partitioned table
    // from a set operation, or null when the plan has no Append of that shape and nothing is asked.  An error is
    // logged and never reported: every Append is then read as a set operation, as when no partition is known.
    private async Task<IReadOnlyDictionary<PostgresRelationName, IReadOnlyList<long>>?> PartitionsOfAsync(
        DescribeRequest request,
        PlanNode root,
        CancellationToken cancellationToken
    )
    {
        var members = PlanPartitions.MembersOf(root);
        if (members.Count == 0)
        {
            return null;
        }

        var answer = await PartitionsAsync(request.Name, new PostgresPartitionsRequest(members), cancellationToken);
        return (answer.Rows ?? []).ToDictionary(
            static row => new PostgresRelationName(row.Schema, row.Name),
            static row => row.Ancestors
        );
    }

    // The tables of "tables" with a row of "relations" for each relation the plan scans that "tables" did not
    // answer, for the walk to prove a reference inside an expression and to read a set operation's branches.  It is
    // asked whenever the walk reads a value, of a column of no origin or a view's or one an INSERT writes, and a
    // relation is left to ask for.  An error is logged and never reported:
    // the walk goes on with the rows of "tables" alone.
    private async Task<IReadOnlyDictionary<long, PostgresTableRow>> RelationsOfAsync(
        DescribeRequest request,
        PlanNode root,
        bool readsValues,
        IReadOnlyDictionary<long, PostgresTableRow> tables,
        CancellationToken cancellationToken
    )
    {
        if (!readsValues)
        {
            return tables;
        }

        var answered = tables.Values.Select(static row => new PostgresRelationName(row.Schema, row.Name)).ToHashSet();
        PostgresRelationName[] missing = [.. PlanRelations.Of(root).Where(relation => !answered.Contains(relation))];
        if (missing.Length == 0)
        {
            return tables;
        }

        var answer = await RelationsAsync(request.Name, new PostgresRelationsRequest(missing), cancellationToken);
        var merged = new Dictionary<long, PostgresTableRow>(tables);
        foreach (var row in answer.Tables ?? [])
        {
            _ = merged.TryAdd(row.Oid, row);
        }

        return merged;
    }

    // The names of CatalogOverloads that the plan prints and that "overloads" answered no schema but pg_catalog holds,
    // and pg_catalog holds only as built-in objects, for the walk to read them by their name.  It is asked only when
    // the walk reads a value, the session finds pg_catalog first, and the plan prints such a name, and nothing is held
    // alone otherwise.  An error is logged and never reported: every name asked is then held elsewhere.
    private async Task<CatalogNames> OverloadsOfAsync(
        DescribeRequest request,
        PlanNode root,
        bool readsValues,
        WalkScope scope,
        CancellationToken cancellationToken
    )
    {
        if (!readsValues || !scope.CatalogFunctionsFirst || CatalogOverloads.RequestOf(root) is not { } asked)
        {
            return CatalogNames.None;
        }

        var answer = await OverloadsAsync(request.Name, asked, cancellationToken);
        if (answer is not { Error: null, Functions: { } functions, Operators: { } operators })
        {
            return CatalogNames.None;
        }

        return new CatalogNames(
            asked.Functions.Except(functions, StringComparer.Ordinal).ToFrozenSet(StringComparer.Ordinal),
            asked.Operators.Except(operators, StringComparer.Ordinal).ToFrozenSet(StringComparer.Ordinal)
        );
    }

    // A statement without rows has no match, and no event of one.
    private (SidecarTable? Table, string Result)? MatchOf(
        DescribeRequest request,
        IReadOnlyList<SidecarColumn> columns,
        ColumnOrigin?[] origins
    )
    {
        if (columns.Count == 0)
        {
            return null;
        }

        var match = PostgresTableMatcher.Match(columns, origins);
        PostgresEvents.TableMatch(_log, request.Name, match.Table, match.Result);
        return match;
    }

    // The rows of every type asked for, by OID.  The request is sorted and holds each OID once, so that it is the
    // same however a query orders what it names.  Nothing is asked when there is no type to ask for.
    private async Task<Outcome<IReadOnlyDictionary<long, PostgresTypeRow>, PostgresServerError>> RowsOfAsync(
        string query,
        IReadOnlyList<long> oids,
        CancellationToken cancellationToken
    )
    {
        if (oids.Count == 0)
        {
            return Outcome<IReadOnlyDictionary<long, PostgresTypeRow>, PostgresServerError>.Of(
                new Dictionary<long, PostgresTypeRow>()
            );
        }

        var answer = await TypesAsync(query, new PostgresTypesRequest([.. oids.Distinct().Order()]), cancellationToken);
        return Answered(
            answer.Error,
            answer.Rows,
            "types",
            "rows",
            static rows => (IReadOnlyDictionary<long, PostgresTypeRow>)rows.ToDictionary(static row => row.Oid)
        );
    }

    // The tables the columns name, by OID.  The request is sorted and holds each table once.  Nothing is asked when
    // no column names a table.
    private async Task<Outcome<IReadOnlyDictionary<long, PostgresTableRow>, PostgresServerError>> TablesOfAsync(
        string query,
        IReadOnlyList<PostgresColumnRow> columns,
        CancellationToken cancellationToken
    )
    {
        long[] oids =
        [
            .. columns.Select(static column => column.TableOid).Where(static oid => oid != 0).Distinct().Order(),
        ];
        if (oids.Length == 0)
        {
            return Outcome<IReadOnlyDictionary<long, PostgresTableRow>, PostgresServerError>.Of(
                new Dictionary<long, PostgresTableRow>()
            );
        }

        var answer = await TablesAsync(query, new PostgresTablesRequest(oids), cancellationToken);
        return Answered(
            answer.Error,
            answer.Tables,
            "tables",
            "tables",
            static tables => (IReadOnlyDictionary<long, PostgresTableRow>)tables.ToDictionary(static table => table.Oid)
        );
    }

    // The server's spelling of every pair of a type and a modifier that the parameters and the columns will be built
    // with: a parameter's domain base, and each column's type with the modifier of the row description.  The request
    // is sorted and holds each pair once.  Nothing is asked when there is no pair, as for a capture recorded before
    // the modifier was read, whose columns hold none.
    private async Task<Outcome<TypeSpellings, PostgresServerError>> SpellingsOfAsync(
        string query,
        IReadOnlyList<long> parameterOids,
        IReadOnlyList<PostgresColumnRow> columns,
        ColumnOrigin?[] origins,
        CheckedTypes types,
        CancellationToken cancellationToken
    )
    {
        var rows = types.Rows;
        PostgresTypmodPair[] pairs =
        [
            .. parameterOids
                .SelectMany(oid => PostgresTypes.PairsOf(oid, rows, TypeModifiers.NoModifier))
                .Concat(
                    columns.SelectMany(
                        (column, index) =>
                            column.TypeModifier is { } modifier
                                ? PostgresTypes.PairsOf(ColumnTypes.OidOf(column, origins[index], rows), rows, modifier)
                                : []
                    )
                )
                .Distinct()
                .OrderBy(static pair => pair.Oid)
                .ThenBy(static pair => pair.Modifier),
        ];
        if (pairs.Length == 0)
        {
            return Outcome<TypeSpellings, PostgresServerError>.Of(TypeSpellings.None);
        }

        var answer = await SpellingsAsync(query, new PostgresSpellingsRequest(pairs), cancellationToken);
        return Answered(answer.Error, answer.Rows, "spellings", "rows", TypeSpellings.From);
    }

    // The outcome of an answer: the server's error when it gave one, otherwise what the answer holds, read.  An
    // answer that holds neither is a fault of the call.
    private static Outcome<TValue, PostgresServerError> Answered<TRow, TValue>(
        PostgresServerError? error,
        IReadOnlyList<TRow>? rows,
        string call,
        string member,
        Func<IReadOnlyList<TRow>, TValue> read
    ) =>
        error is not null
            ? Outcome<TValue, PostgresServerError>.Failed(error)
            : Outcome<TValue, PostgresServerError>.Of(
                read(
                    rows
                        ?? throw new InvalidOperationException(
                            $"The answer to '{call}' holds no {member} and no error."
                        )
                )
            );

    // The columns in order.  The first of a pseudo-type ends the describe: no value has such a type.  A domain is
    // never over one, so the type the protocol reported is the one to ask.
    private Outcome<IReadOnlyList<SidecarColumn>, DescribeFailure> BuildColumns(
        DescribeRequest request,
        IReadOnlyList<PostgresColumnRow> columns,
        ColumnOrigin?[] origins,
        CheckedTypes types,
        TypeSpellings spellings,
        bool gated
    )
    {
        var rows = types.Rows;
        var built = new List<SidecarColumn>(columns.Count);
        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];
            if (PostgresTypes.IsPseudo(column.TypeOid, rows))
            {
                return Outcome<IReadOnlyList<SidecarColumn>, DescribeFailure>.Failed(
                    PostgresErrors.ColumnPseudoType(request, column.Name, rows[column.TypeOid].FormatType)
                );
            }

            var recorded = PostgresColumns.Build(column, origins[index], rows, spellings, gated);
            PostgresEvents.Column(_log, request.Name, recorded, gated);
            built.Add(recorded);
        }

        return Outcome<IReadOnlyList<SidecarColumn>, DescribeFailure>.Of(built);
    }

    // Asks Npgsql to describe the SQL as generated code will send it, and says what it saw otherwise than the
    // prepared statement's columns, or null.  It is asked for a query without parameters too: one Parse, which
    // still proves the two describes saw one query.  A parameter whose type has no name to bind by is refused
    // before anything is asked.
    private async Task<DescribeFailure?> CheckAsync(
        DescribeRequest request,
        IReadOnlyList<DescribedParameter> parameters,
        IReadOnlyList<PostgresColumnRow> columns,
        CheckedTypes types,
        CancellationToken cancellationToken
    )
    {
        for (var index = 0; index < parameters.Count; index++)
        {
            if (parameters[index].Type is { BindName: null } unnamed)
            {
                return PostgresErrors.Unnamed(request, index, unnamed.Name);
            }
        }

        var asked = new PostgresCheckRequest(
            ParameterPlaceholders.AsWritten(request.Sql)
                ?? throw new InvalidOperationException(
                    $"The SQL of '{request.Name}' was prepared and holds more than one statement."
                ),
            [.. parameters.Select(CheckParameterOf)]
        );
        var (answer, durationMs) = await TimedAskAsync(
            PostgresCallNames.Check,
            asked,
            _live.CheckAsync,
            cancellationToken
        );
        var verdict = NpgsqlCheck.Read(answer, columns, types.Rows, request.Sql, request.Parameters);
        PostgresEvents.Check(_log, request.Name, asked, verdict, durationMs);
        return PostgresErrors.Check(request, parameters, asked, answer, verdict);
    }

    public override ValueTask DisposeAsync() => Connection.DisposeAsync();

    // What the walk is given of the statement: its name, how many arguments an EXECUTE of it takes, the columns as
    // they were built and their origins.
    private sealed record WalkInput(
        string Statement,
        int Arguments,
        IReadOnlyList<SidecarColumn> Columns,
        ColumnOrigin?[] Origins
    );
}
