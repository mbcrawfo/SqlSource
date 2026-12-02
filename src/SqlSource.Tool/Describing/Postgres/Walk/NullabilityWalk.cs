using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Postgres.Columns;
using SqlSource.Tool.Describing.Postgres.Statements;
using SqlSource.Tool.Describing.Postgres.Walk.Expressions;

namespace SqlSource.Tool.Describing.Postgres.Walk;

/// <summary>A column after the walk, with what the walk read of it, as the log says it.</summary>
/// <param name="Column">The column as it will be recorded.</param>
/// <param name="Output">The column's entry of the root's <c>Output</c>, or null when there was none to read.</param>
/// <param name="Reference">The entry as a reference, or null for an expression and for a column not looked up.</param>
/// <param name="Mapped">
/// Whether the reference was resolved, to an instance of the plan or through a scan of another plan, as preserved or
/// as null-extended.
/// </param>
/// <param name="NullExtended">Whether a join null-extends that instance.</param>
internal sealed record WalkedColumn(
    SidecarColumn Column,
    string? Output,
    OutputReference? Reference,
    bool Mapped,
    bool NullExtended
);

/// <summary>What a walk gave: the plan's value, each column, and what the log says of how.</summary>
/// <param name="Plan"><c>walked</c>, or <c>unavailable</c> when the walk had no plan it could use.</param>
/// <param name="Reason">
/// Why it is <c>unavailable</c>, one of <see cref="WalkReasons" />, or null; for a plan that was <c>walked</c>,
/// <c>output-differs</c> when its expressions were not read, and <c>grouping-sets</c> when only a whole <c>count</c>
/// or <c>GROUPING(...)</c> was read.
/// </param>
/// <param name="Nodes">The nodes that were visited, none when there was no plan to read.</param>
/// <param name="Columns">Every column of the result, in order.</param>
internal sealed record WalkOutcome(
    string Plan,
    string? Reason,
    IReadOnlyList<VisitedNode> Nodes,
    IReadOnlyList<WalkedColumn> Columns
);

/// <summary>What a walk is asked to answer, beside the plan and the columns.</summary>
/// <param name="Gated">
/// Whether <see cref="OuterJoinGate" /> found a word in the query.  Only then does the plan answer a table's column
/// for its joins: a query without one is planned for its columns of no origin, of a view or written by an
/// <c>INSERT</c>, and no outer join its text writes can have touched the rest.
/// </param>
/// <param name="OldAndNew">
/// The names under which a reference may be PostgreSQL 18's old or new row (<see cref="OldAndNewNames" />): none before
/// 18 or in a statement that names neither row.
/// </param>
/// <param name="CatalogFunctionsFirst">
/// Whether the session finds <c>pg_catalog</c>'s functions first (<see cref="PostgresSearchPath" />), so that a
/// function the plan prints bare is the catalog's.
/// </param>
/// <param name="Tables">
/// The rows of <c>tables</c>, by OID, with those <c>relations</c> answered for the relations the plan scans that
/// <c>tables</c> did not, where the column of a reference inside an expression is looked up.  A relation it does not
/// hold leaves the reference unproved.
/// </param>
/// <param name="ColumnTypes">
/// The type of each column as the row description gives it, by OID, in the order of the columns.  A list of another
/// length, an empty one for a walk that is to answer no column of a set operation from its branches, answers none.
/// </param>
/// <param name="CatalogAlone">
/// The names of <see cref="CatalogOverloads" /> that <c>overloads</c> answered no schema but <c>pg_catalog</c> holds,
/// and <c>pg_catalog</c> holds none of that is not built in, or null for none: a name it was not asked, and every
/// name of a call that failed, is held elsewhere.
/// </param>
/// <param name="DistrustsJoinReduction">
/// Whether no join of the plan is trusted to keep a side that the query's text or a view may null-extend: a query that
/// negates a list, <c>o.id NOT IN @ids</c>.  The list is described as one value, which the planner reads as the strict
/// <c>o.id &lt;&gt; $1</c> and so makes a <c>LEFT JOIN</c> inner, while an empty list, as the query runs, keeps the
/// rows whose <c>o.id</c> is <c>NULL</c>.  Every join but a semi join is then read as extending both of its sides.
/// </param>
/// <param name="NoCastAcrossFamilies">
/// Whether <c>casts</c> answered that <c>pg_cast</c> holds no row for any pair of
/// <see cref="SetOperationTypes.CrossFamilyPairs" />, so that an entry of a scanned plan whose type
/// <see cref="SetOperationTypes.CannotReach" /> the column's is not that column.
/// </param>
/// <param name="ParameterCount">
/// How many parameters the statement has, numbered from 1.  PostgreSQL before 17 prints an <c>InitPlan</c>'s value as
/// <c>$k</c>, numbered from 0, as it prints the statement's parameter <c>$k</c>, so a <c>$k</c> from 1 to this count is
/// never read as an <c>InitPlan</c>'s.
/// </param>
/// <param name="ValuesNeverNull">
/// For a statement that is a <c>VALUES</c> alone, whether every row holds a literal in each column
/// (<see cref="ValuesStatement" />), or null for any other statement.  It answers a column only for a plan
/// that is a <c>Values Scan</c> under nodes that never project.
/// </param>
/// <param name="WrittenValuesStand">
/// Whether a value a root <c>INSERT</c> writes is the value its <c>RETURNING</c> list returns: <c>triggers</c> found no
/// <c>BEFORE</c> row trigger on the target or on a partition of it.
/// </param>
/// <param name="PartitionsKeepWrittenValues">
/// Whether the server refuses a partition a generated column where its partitioned table's column is plain, as 16 and
/// later do.  Before 16 such a partition replaces the value the plan prints, so no value written to a partitioned
/// target is read.
/// </param>
internal sealed record WalkScope(
    bool Gated,
    OldAndNewNames OldAndNew,
    bool CatalogFunctionsFirst,
    IReadOnlyDictionary<long, PostgresTableRow> Tables,
    IReadOnlyList<long> ColumnTypes,
    CatalogNames? CatalogAlone = null,
    bool DistrustsJoinReduction = false,
    bool NoCastAcrossFamilies = false,
    int ParameterCount = 0,
    IReadOnlyList<bool>? ValuesNeverNull = null,
    bool WrittenValuesStand = false,
    bool PartitionsKeepWrittenValues = false
);

/// <summary>
/// The third layer of nullability: a column of a gated query is not nullable when its origin is <c>NOT NULL</c>
/// and the plan proves that no outer join null-extends its relation instance, and a column of no origin is not
/// nullable when its entry of the plan is an expression that can never be <c>NULL</c> (<see cref="PlanExpression" />)
/// computed where no outer join null-extends it, or when the root reaches a set operation whose inputs that it returns
/// rows of each prove it, as <c>NullabilityWalk.SetOperations.cs</c> says.
/// </summary>
/// <remarks>
/// <para>
/// The root's <c>Output</c> is the result's target list in order, and a plain reference in it prints as
/// <c>alias.column</c>, which names the relation instance and so tells the two sides of a self-join apart.  The
/// planner's join strength reduction comes for free: a <c>LEFT JOIN</c> that a <c>WHERE</c> makes inner is an
/// <c>Inner</c> join in the plan.
/// </para>
/// <para>
/// Whatever the walk does not understand keeps the heuristic and is never a wrong <c>false</c>.  An entry that is
/// no plain reference, or that names no instance, degrades its column alone; a plan that cannot be used degrades every
/// column.  A reference through a <c>Subquery Scan</c> or a <c>CTE Scan</c> is resolved in the plan it scans by the
/// column's origin, and never by its place or its name: the scan prints the subquery's columns in the order the query
/// above needs them, and a column renamed to another's name would be read as the other.
/// </para>
/// <para>
/// At a root <c>ModifyTable</c> PostgreSQL 18 prints the old and the new row of a <c>RETURNING</c> list as
/// <c>old.column</c> and <c>new.column</c>, or under the names <c>WITH (OLD AS ..., NEW AS ...)</c> gives them, and
/// a table of an inner scope, the <c>SELECT</c> of an <c>INSERT</c> or a subquery in <c>FROM</c>, can have the same
/// alias in the plan, and so can the target, reached through a view whose query aliases its table so.  Where a
/// reference may be the old or the new row (<see cref="WalkScope.OldAndNew" />), a qualified reference there maps only
/// when it names an alias that neither row may have, the target's included; so does one at the root of a plan a scan
/// scans, a data-modifying CTE's.
/// </para>
/// </remarks>
internal static partial class NullabilityWalk
{
    /// <summary>Walks a plan that was read.</summary>
    /// <param name="cache">The instances of the plan's plans, whose tree is the plan.</param>
    /// <param name="columns">
    /// The columns as they were built: for a gated query with the heuristic's answer, and for one that is not with the
    /// catalog's.
    /// </param>
    /// <param name="origins">Where each column comes from, or null, in the order of the columns.</param>
    /// <param name="scope">What the walk is asked to answer.</param>
    public static WalkOutcome Run(
        PlanInstancesCache cache,
        IReadOnlyList<SidecarColumn> columns,
        IReadOnlyList<ColumnOrigin?> origins,
        WalkScope scope
    )
    {
        var plans = new Plans(cache, scope);
        var root = plans.Tree;
        var instances = plans.InstancesOf(root);

        // A column of no origin of a set operation that the root reaches is answered from the operation's inputs.
        if (SetOperationTypesOf(plans, columns, origins) is { } types)
        {
            return RunSetOperation(plans, columns, origins, types);
        }

        // PostgreSQL prints the target list first and what a sort or a group added after it, so the entry of a
        // column is the one at its ordinal.  A UNION ALL's Append has no Output at all, and a column of one is not
        // walked here.
        if (root.Output is not { } entries || entries.Count < columns.Count)
        {
            return Unusable(WalkReasons.NoOutput, root, instances, columns);
        }

        if (instances.Reason is { } reason)
        {
            return
                instances.OnlyGroupingSetsAgainst
                && !instances.HasSetOperation
                && OutputFits(entries, origins, instances)
                ? RunGroupingSets(plans, root, instances, columns, origins, entries)
                : Unusable(reason, root, instances, columns);
        }

        // A plan whose root's Output does not agree with the row description (OutputFits) is read for no expression.  A
        // gated query's columns with an origin are still walked, since column aliases print a column under another
        // name, and a query that is not gated has nothing else to read.
        var fits = OutputFits(entries, origins, instances);
        if (!fits && !scope.Gated)
        {
            return Unusable(WalkReasons.OutputDiffers, root, instances, columns);
        }

        var rowsMayBeNamed = plans.RowsMayBeNamedAt(root);
        var expressions =
            fits && !instances.HasSetOperation ? new Expressions(plans, root, instances, rowsMayBeNamed) : null;

        var valuesNeverNull = ValuesColumnsOf(root, entries, columns.Count, scope);
        var listsARelation = PostgresTableMatcher.ListsARelation(columns, origins);
        var walked = new List<WalkedColumn>(columns.Count);
        for (var index = 0; index < columns.Count; index++)
        {
            var type = scope.ColumnTypes.Count == columns.Count ? scope.ColumnTypes[index] : TotalFunctions.UnknownType;
            walked.Add(
                origins[index] switch
                {
                    null when valuesNeverNull?[index] == true => Answered(
                        columns[index],
                        false,
                        SidecarValues.NullableSource.Expression,
                        entries[index]
                    ),
                    null => ExpressionOf(columns[index], entries[index], type, expressions),
                    { } origin
                        when !listsARelation
                            && (
                                IsProvedViewColumn(root, origin, entries[index], type, expressions)
                                || WrittenValueProves(plans, root, origin, entries[index], type)
                            ) => Answered(
                        columns[index],
                        false,
                        SidecarValues.NullableSource.Expression,
                        entries[index]
                    ),
                    { } origin when scope.Gated => ColumnOf(
                        columns[index],
                        origin,
                        entries[index],
                        instances,
                        rowsMayBeNamed,
                        plans
                    ),
                    _ => Kept(columns[index], entries[index]),
                }
            );
        }

        return new WalkOutcome(
            SidecarValues.Plan.Walked,
            fits ? null : WalkReasons.OutputDiffers,
            instances.Nodes,
            walked
        );
    }

    // A view records no NOT NULL for its column, so the entry the plan prints for it is read as a value: a column of
    // the tables the view expands to, or an expression.  A statement that writes through a view returns what it wrote,
    // or what an INSTEAD OF trigger or a rule made of it, so only a plan with no ModifyTable at its root is read.
    private static bool IsProvedViewColumn(
        PlanNode root,
        ColumnOrigin origin,
        string entry,
        long type,
        Expressions? expressions
    ) =>
        origin.Table.Relkind == "v"
        && root.NodeType != PlanNodeTypes.ModifyTable
        && expressions?.EntryProves(entry, type) == true;

    /// <summary>
    /// The table a root <c>INSERT</c> writes, or null for any other plan, and for an <c>ON CONFLICT DO UPDATE</c>,
    /// which may return a row it did not write.
    /// </summary>
    public static PostgresRelationName? InsertTargetOf(PlanNode root) =>
        root
            is {
                NodeType: PlanNodeTypes.ModifyTable,
                Operation: PlanOperations.Insert,
                Schema: { } schema,
                RelationName: { } name,
            }
        && root.ConflictResolution != PlanConflicts.Update
            ? new PostgresRelationName(schema, name)
            : null;

    // Whether the column is one of the target of a root INSERT whose value the child proves not NULL.  The child of an
    // INSERT prints one entry for each attribute of the target, a dropped one's as NULL, so the column's number places
    // its value.  A generated column's value is computed after it, and a statement that may name OLD returns NULL for
    // an old row an INSERT has none of.
    private static bool WrittenValueProves(Plans plans, PlanNode root, ColumnOrigin origin, string entry, long type)
    {
        if (
            !plans.Scope.WrittenValuesStand
            || plans.Scope.OldAndNew.MayBeNamed
            || InsertTargetOf(root) is not { } target
            || !string.Equals(origin.Table.Schema, target.Schema, StringComparison.Ordinal)
            || !string.Equals(origin.Table.Name, target.Name, StringComparison.Ordinal)
            || !ColumnNullability.KeepsNotNull(origin.Table)
            || (origin.Table.Relkind == "p" && !plans.Scope.PartitionsKeepWrittenValues)
            || origin.Attribute.Generated.Length > 0
            || ColumnNullability.Of(origin, gated: false).Nullable == false
            || OutputReference.Parse(entry) is not { } reference
            || !string.Equals(reference.Column, origin.Attribute.Name, StringComparison.Ordinal)
            || (reference.Alias is { } alias && !string.Equals(alias, root.Alias, StringComparison.Ordinal))
            || root.JoinChildren.ToArray() is not [{ Output: { } values } child]
            || origin.Attribute.Attnum < 1
            || origin.Attribute.Attnum > values.Count
        )
        {
            return false;
        }

        return plans.InstancesOf(child) is { Reason: null, HasSetOperation: false } instances
            && new Expressions(plans, child, instances, plans.RowsMayBeNamedAt(child), 1).EntryProves(
                values[origin.Attribute.Attnum - 1],
                type
            );
    }

    // A plan with grouping sets answers only a column of no origin that is never NULL in any group.  A column with an
    // origin keeps the heuristic, since a grouping column is NULL on a subtotal row.  The plan counts as walked when it
    // answered one, and the reason stays, as it does for a plan whose expressions were not read.
    private static WalkOutcome RunGroupingSets(
        Plans plans,
        PlanNode root,
        PlanInstances instances,
        IReadOnlyList<SidecarColumn> columns,
        IReadOnlyList<ColumnOrigin?> origins,
        IReadOnlyList<string> entries
    )
    {
        var expressions = new Expressions(plans, root, instances, plans.RowsMayBeNamedAt(root));
        var walked = new List<WalkedColumn>(columns.Count);
        var answered = false;
        for (var index = 0; index < columns.Count; index++)
        {
            if (origins[index] is null && expressions.ProvedInEveryGroup(entries[index]))
            {
                answered = true;
                walked.Add(Answered(columns[index], false, SidecarValues.NullableSource.Expression, entries[index]));
            }
            else
            {
                walked.Add(Kept(columns[index], entries[index]));
            }
        }

        return new WalkOutcome(
            answered ? SidecarValues.Plan.Walked : SidecarValues.Plan.Unavailable,
            WalkReasons.GroupingSets,
            instances.Nodes,
            walked
        );
    }

    // What the statement's VALUES rows say of each column, when the plan is a Values Scan under nodes that never
    // project and the root prints its columns in order: the SQL's rows are then the plan's.  Null otherwise.
    private static IReadOnlyList<bool>? ValuesColumnsOf(
        PlanNode root,
        IReadOnlyList<string> entries,
        int count,
        WalkScope scope
    )
    {
        if (scope.ValuesNeverNull is not { } neverNull || neverNull.Count != count)
        {
            return null;
        }

        var node = root;
        while (NeverProjectedChildOf(node) is { } child)
        {
            node = child;
        }

        if (node.NodeType != PlanNodeTypes.ValuesScan)
        {
            return null;
        }

        for (var index = 0; index < count; index++)
        {
            if (
                OutputReference.Parse(entries[index]) is not { } reference
                || reference.Alias is not (null or "*VALUES*")
                || !string.Equals(
                    reference.Column,
                    "column" + (index + 1).ToString(CultureInfo.InvariantCulture),
                    StringComparison.Ordinal
                )
            )
            {
                return null;
            }
        }

        return neverNull;
    }

    /// <summary>Whether two walks of one plan give every column the same answer.</summary>
    public static bool SameAnswers(WalkOutcome first, WalkOutcome second) =>
        first.Columns.Count == second.Columns.Count
        && first
            .Columns.Zip(second.Columns)
            .All(static pair =>
                pair.First.Column.Nullable == pair.Second.Column.Nullable
                && pair.First.Column.NullableSource == pair.Second.Column.NullableSource
            );

    /// <summary>
    /// The outcome of a walk that had no plan to read: the server gave none, or its text is no plan.  Every column
    /// keeps what it was built with.
    /// </summary>
    /// <param name="reason">One of <see cref="WalkReasons" />.</param>
    /// <param name="columns">The columns as they were built.</param>
    public static WalkOutcome Unavailable(string reason, IReadOnlyList<SidecarColumn> columns) =>
        new(SidecarValues.Plan.Unavailable, reason, [], [.. columns.Select(static column => Kept(column, null))]);

    // A plan that was read and cannot be used: every column keeps what it was built with, and the log is given
    // the nodes and the entries all the same.
    private static WalkOutcome Unusable(
        string reason,
        PlanNode root,
        PlanInstances instances,
        IReadOnlyList<SidecarColumn> columns
    ) =>
        new(
            SidecarValues.Plan.Unavailable,
            reason,
            instances.Nodes,
            [.. columns.Select((column, index) => Kept(column, EntryAt(root, index)))]
        );

    private static WalkedColumn Kept(SidecarColumn column, string? entry) => new(column, entry, null, false, false);

    // A column the walk answered without mapping a reference: an expression's, or a set operation's from its inputs.
    private static WalkedColumn Answered(SidecarColumn column, bool nullable, string source, string? entry) =>
        new(column with { Nullable = nullable, NullableSource = source }, entry, null, false, false);

    // A column of no origin: the answer of its entry as an expression, or what it was built with.
    private static WalkedColumn ExpressionOf(SidecarColumn column, string entry, long type, Expressions? expressions) =>
        expressions?.NullableOf(entry, type) is { } nullable
            ? Answered(column, nullable, SidecarValues.NullableSource.Expression, entry)
            : Kept(column, entry);

    // Whether every reference the walk can map names the column the row description gives as its origin: a guard that
    // the plan and the row description agree, written when a pooler could give the plan of another statement of the
    // same name, which a describe in one transaction no longer meets.  A view's column
    // prints as the column of the table under it, under that column's name, so only a table's origin is compared, and
    // only by name: a partition prints under its own alias and a child under its parent's columns' names.  A scan of
    // another plan prints the subquery's names for its columns, which are no table's.
    private static bool OutputFits(
        IReadOnlyList<string> entries,
        IReadOnlyList<ColumnOrigin?> origins,
        PlanInstances instances
    )
    {
        for (var index = 0; index < origins.Count; index++)
        {
            if (
                origins[index] is { } origin
                && ColumnNullability.IsTable(origin.Table)
                && OutputReference.Parse(entries[index]) is { } reference
                && (
                    reference.Alias is { } alias
                        ? instances.TryFind(alias, out var instance) && instance.Kind != InstanceKind.Plan
                        : instances.BareAlias is not null
                )
                && !string.Equals(reference.Column, origin.Attribute.Name, StringComparison.Ordinal)
            )
            {
                return false;
            }
        }

        return true;
    }

    private static string? EntryAt(PlanNode root, int index) =>
        root.Output is { } output && index < output.Count ? output[index] : null;

    private static WalkedColumn ColumnOf(
        SidecarColumn column,
        ColumnOrigin origin,
        string entry,
        PlanInstances instances,
        bool rowsMayBeNamed,
        Plans plans
    )
    {
        var reference = OutputReference.Parse(entry);
        var instance = reference is null
            ? null
            : plans.InstanceOf(reference, instances, rowsMayBeNamed, BareNames.OfTheOneRelation)?.Instance;

        var resolved = instance switch
        {
            null => Resolution.Unknown,
            { NullExtended: true } => Resolution.Extended,
            { Kind: InstanceKind.Plan, Child: var child } => plans.Resolve(child, origin, 1),
            _ => Resolution.Preserved,
        };

        var (nullable, source) = resolved switch
        {
            Resolution.Extended => (true, SidecarValues.NullableSource.OuterJoin),

            // The catalog's answer, by ColumnNullability's rule for a query that is not gated.
            Resolution.Preserved => ColumnNullability.Of(origin, gated: false),
            Resolution.Unknown or Resolution.NoCandidate => ColumnNullability.Of(origin, gated: true),
            _ => throw UnexpectedEnumValueException.Of(resolved),
        };

        var mapped = resolved is Resolution.Preserved or Resolution.Extended;
        return new WalkedColumn(
            column with
            {
                Nullable = nullable,
                NullableSource = source,
            },
            entry,
            reference,
            mapped,
            resolved == Resolution.Extended
        );
    }

    // What a reference through a scan of another plan resolves to.
    private enum Resolution
    {
        // Nothing can be said: the column keeps the heuristic.
        Unknown,

        // The plan has no entry the column can be.
        NoCandidate,

        // Every entry the column can be is of an instance that no join extends.
        Preserved,

        // Every entry the column can be is of an instance that a join extends.
        Extended,
    }

    // Which instance a bare name of an entry names, by the caller's rule (Plans.InstanceOf).
    private enum BareNames
    {
        // None: a bare name is never resolved.
        Refused,

        // The plan's one relation's (PlanInstances.BareAlias).
        OfTheOneRelation,

        // The plan's one relation's, unless the statement may name OLD or NEW.
        OfTheOneRelationUnlessOldOrNew,
    }

    // The plans of a walk, with what the walk is asked: the root's, and the plan of each scan of another plan, each
    // walked as a plan of its own.
    // A column through a scan is resolved by its origin, as NullabilityWalk's remarks say.  A column with an origin is
    // a plain reference to that column in the subquery, so its entry of the child plan's Output is among the
    // references to a relation instance of the origin's table and column; when every such reference agrees, the
    // column is what they are.
    private sealed class Plans(PlanInstancesCache cache, WalkScope scope)
    {
        /// <summary>
        /// How many plans deep the walk follows a column: a scan of another plan, or a set operation's input.
        /// </summary>
        public const int MaxDepth = 16;

        // What each scanned plan answers, by the plan's root and what is asked of it, so that a chain of scans reads
        // each plan once and not once for every path to it.  An answer cut short by MaxDepth is the unknown one, which
        // keeping can only leave a column as it was built.
        private readonly Dictionary<PlanNode, Dictionary<long, bool>> _scanProofs =
        [
            with(ReferenceEqualityComparer.Instance),
        ];

        private readonly Dictionary<PlanNode, Dictionary<(long Table, string Column), Resolution>> _resolutions =
        [
            with(ReferenceEqualityComparer.Instance),
        ];

        // The root of the whole plan.
        public PlanNode Tree => cache.Tree;

        public WalkScope Scope => scope;

        public PlanInstances InstancesOf(PlanNode root) => cache.Of(root);

        // Whether the root is a ModifyTable that may return the old or the new row, where a qualified reference maps
        // only to an alias that none of the rows' names is.
        public bool RowsMayBeNamedAt(PlanNode root) =>
            scope.OldAndNew.MayBeNamed && root.NodeType == PlanNodeTypes.ModifyTable;

        /// <summary>
        /// The instance an entry's reference names, with the alias that names it: a qualified one's alias, when the
        /// plan's root is no <c>ModifyTable</c> that may return the old or the new row
        /// (<see cref="RowsMayBeNamedAt" />), or the alias is one neither row may have
        /// (<see cref="OldAndNewNames.MayName" />), the target's alias included; and a bare one's by the rule of the
        /// caller.
        /// </summary>
        /// <remarks>
        /// The rules differ by what each caller reads, and each keeps the answers it has always given.  In a scanned
        /// plan a bare name is never resolved (<see cref="BareNames.Refused" />).  A column with an origin maps one to
        /// the plan's one relation, at a root <c>ModifyTable</c> its target, even where the old or the new row may
        /// be named, since PostgreSQL 18 prints them qualified, <c>old.id</c> and <c>new.id</c>, as
        /// <c>DescribeAsync_ReturningOldAndNew_KeepsTheHeuristic</c> of <c>ColumnTests</c> pins.  An expression
        /// refuses a bare name there, a stricter rule kept from before the names were read, which costs an expression
        /// over a single-target <c>UPDATE</c> or <c>DELETE</c> of 18 that names either row its proof.  A bare name of
        /// <see cref="BareNames.OfTheOneRelation" /> is not held to the rows' names, as it never was.  The target's
        /// alias is held to them as any other: an <c>INSERT</c> through a view prints the table under the alias of the
        /// view's query, which may be <c>old</c>, as the old row is.
        /// </remarks>
        public (string Alias, PlanInstance Instance)? InstanceOf(
            OutputReference reference,
            PlanInstances instances,
            bool rowsMayBeNamed,
            BareNames bareNames
        )
        {
            var alias =
                reference.Alias
                ?? bareNames switch
                {
                    BareNames.Refused => null,
                    BareNames.OfTheOneRelation => instances.BareAlias,
                    BareNames.OfTheOneRelationUnlessOldOrNew => scope.OldAndNew.MayBeNamed ? null : instances.BareAlias,
                    _ => throw UnexpectedEnumValueException.Of(bareNames),
                };
            var held = reference.Alias is not null || bareNames != BareNames.OfTheOneRelation;
            return
                alias is not null
                && (!held || !rowsMayBeNamed || !scope.OldAndNew.MayName(alias))
                && instances.TryFind(alias, out var instance)
                ? (alias, instance)
                : null;
        }

        // Whether the scanned plan proves a column of the type, read once for the plan and the type.
        public bool ScanProves(PlanNode child, long columnType, Func<bool> read)
        {
            if (!_scanProofs.TryGetValue(child, out var byType))
            {
                byType = [];
                _scanProofs[child] = byType;
            }

            if (!byType.TryGetValue(columnType, out var proved))
            {
                proved = read();
                byType[columnType] = proved;
            }

            return proved;
        }

        // The column of the origin in the plan of the child, read once for the plan and the column.
        public Resolution Resolve(PlanNode? child, ColumnOrigin origin, int depth)
        {
            if (child is null || depth > MaxDepth)
            {
                return Resolution.Unknown;
            }

            if (!_resolutions.TryGetValue(child, out var byColumn))
            {
                byColumn = [];
                _resolutions[child] = byColumn;
            }

            var column = (origin.Table.Oid, origin.Attribute.Name);
            if (!byColumn.TryGetValue(column, out var resolved))
            {
                resolved = ResolveOnce(child, origin, depth);
                byColumn[column] = resolved;
            }

            return resolved;
        }

        // The column of the origin in the plan of the child, as the entries of its root's Output that it can be say.
        private Resolution ResolveOnce(PlanNode child, ColumnOrigin origin, int depth)
        {
            if (child.Output is not { } entries)
            {
                return Resolution.Unknown;
            }

            var instances = InstancesOf(child);
            if (instances.Reason is not null || instances.HasSetOperation)
            {
                return Resolution.Unknown;
            }

            var rowsMayBeNamed = RowsMayBeNamedAt(child);
            var found = Resolution.NoCandidate;
            foreach (var entry in entries)
            {
                // An expression is never the column, which is a plain reference in the subquery, unless the planner
                // made the reference a parameter or a placeholder, (u.id), a LATERAL reference to the query above for
                // one: an expression that names the column's name, or holds a parameter, says nothing can be said.  So
                // does a bare name, or an alias that is no instance of this plan.
                if (OutputReference.Parse(entry) is not { } reference)
                {
                    if (PlanExpression.MayNameColumn(entry, origin.Attribute.Name))
                    {
                        return Resolution.Unknown;
                    }

                    continue;
                }

                if (InstanceOf(reference, instances, rowsMayBeNamed, BareNames.Refused) is not { } named)
                {
                    return Resolution.Unknown;
                }

                found = Combine(found, Candidate(named.Instance, reference, origin, depth));
                if (found == Resolution.Unknown)
                {
                    return found;
                }
            }

            return found;
        }

        private static Resolution Combine(Resolution found, Resolution next) =>
            (found, next) switch
            {
                (Resolution.NoCandidate, _) => next,
                (_, Resolution.NoCandidate) => found,
                _ when found == next => found,
                _ => Resolution.Unknown,
            };

        // What one reference of the child's Output says of the column.  A scan of a plan inside is resolved in turn,
        // for every one of its references, since which of its columns this one is cannot be told either.
        private Resolution Candidate(PlanInstance instance, OutputReference reference, ColumnOrigin origin, int depth)
        {
            var named = instance.Kind switch
            {
                InstanceKind.Relation => string.Equals(instance.Schema, origin.Table.Schema, StringComparison.Ordinal)
                    && string.Equals(instance.Relation, origin.Table.Name, StringComparison.Ordinal),
                InstanceKind.Partitioned => instance.Parents.Contains(origin.Table.Oid),
                InstanceKind.Plan => true,
                _ => throw UnexpectedEnumValueException.Of(instance.Kind),
            };
            if (
                !named
                || (
                    instance.Kind != InstanceKind.Plan
                    && !string.Equals(reference.Column, origin.Attribute.Name, StringComparison.Ordinal)
                )
            )
            {
                return Resolution.NoCandidate;
            }

            var resolved =
                instance.Kind == InstanceKind.Plan ? Resolve(instance.Child, origin, depth + 1) : Resolution.Preserved;
            return resolved == Resolution.Preserved && instance.NullExtended ? Resolution.Extended : resolved;
        }
    }
}
