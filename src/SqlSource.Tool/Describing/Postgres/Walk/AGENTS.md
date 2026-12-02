# AGENTS.md - src/SqlSource.Tool/Describing/Postgres/Walk

How the walk reads a plan is [the plan walk](../../../../../docs/architecture/postgres-nullability.md#the-plan-walk).  Every rule here guards against a wrong `false`.

## The plan

- **The walk answers `false` for a column with an origin on its own only for a view's column and a value an `INSERT` writes, each proved from its entry**: when in doubt it is the heuristic ([how the walk degrades](../../../../../docs/architecture/postgres-nullability.md#how-the-walk-degrades)).  It degrades a column alone, and the plan whole.  A column without an origin is never mapped.
- **A query that is not gated is planned for the columns the plan may answer**: of no origin, of a view, or written by an `INSERT`.  Its other columns keep the catalog's answer whatever the plan says (`WalkScope.Gated`).
- **A relation's whole column list proves no view's column and no written value** (`PostgresTableMatcher.ListsARelation`), so that it keeps [the model named after the relation](../../../../../docs/architecture/postgres-nullability.md#a-whole-column-list).
- **A written value counts only after `triggers` finds no `BEFORE INSERT` row trigger**, enabled or disabled, on the target or any partition, and on a partitioned target only from PostgreSQL 16 ([why](../../../../../docs/architecture/postgres-nullability.md#a-value-an-insert-writes)).
- **A query that negates a list trusts no join reduction** (`WalkScope.DistrustsJoinReduction`, [why](../../../../../docs/architecture/postgres-nullability.md#the-plan-walk)): `PlanInstances` reads every join but a semi join as extending both sides, so whether a join null-extends is asked of `PlanInstances` (`IsExtended`, `ExtendsUnder`), never read from its join type.
- **Every node type, relationship, join type and set-operation command the walk compares is a constant of `PlanVocabulary.cs`**, and the sets of node types named for their purposes are built from them.  They differ on purpose, `PlanInstances`' set operations holding `Recursive Union` and `NullabilityWalk.ReachesSetOperation` not, so never merge them.
- **A key the walk reads of a plan is a constant of `PlanKeys.cs`**, and gets its kind in `Bundles/Renaming/Postgres/PostgresPlanRenamer.cs`, or a bundle drops it.
- **The walk follows a join's sides and nothing else** (`PlanInstances`, [relation instances](../../../../../docs/architecture/postgres-nullability.md#relation-instances)).  Only scans reached through `Outer` or `Inner` children are instances of the plan's joins; an `InitPlan`, `SubPlan`, `Member` or `Subquery` child is another plan.
- **A plan with a reason of the page's table is unusable**, and leaves every column to the heuristic, but for a whole `count` or `GROUPING(...)` of a plan whose one reason is `grouping-sets`.  A gated query's plan that fails `output-differs` is read for no expression.
- **`PostgresSession.WalkAsync` builds one `PlanInstancesCache` a walk**, after `partitions`, for `NullabilityWalk.Run` to find the instances of each plan once.
- **A `ModifyTable` at the root is its target, and the scan of the target under it is that same instance**, which is never null-extended ([a root `ModifyTable`](../../../../../docs/architecture/postgres-nullability.md#a-root-modifytable)).  Where `WalkScope.OldAndNew` may name the old or the new row, a qualified reference at a root `ModifyTable` maps only to an alias none of its names is, the target's included, since a view's query can give the target the old row's name, and to none when they are unknown.
- **An entry of `Output` is a reference or it is nothing** (`OutputReference`, [output entries](../../../../../docs/architecture/postgres-nullability.md#output-entries)).  A reference to a `Subquery Scan` or a `CTE Scan` is resolved in the scanned plan by the column's origin, and never by its place or its name.  A bare name is only ever the plan's one relation's (`PlanInstances.BareAlias`).
- **A column of no origin through a scan is proved only by every entry it can be** (`Expressions.ProvedThroughScan`, [output entries](../../../../../docs/architecture/postgres-nullability.md#output-entries)).  An entry is ruled out by its type only through `SetOperationTypes.CannotReach` and a `casts` that found no row, and never for a column of a text type, which an inlined SQL function's unprinted cast can make of any type.

## Expressions

- **A column of no origin is answered from its entry of the root's `Output` as an expression, or not at all** ([expressions](../../../../../docs/architecture/postgres-nullability.md#expressions)).  An entry is read as a whole, never as a prefix, and only in a plan with no set operation.
- **A form is pinned in `tests/DatabaseTests/Postgres/Describer/Walk/PlanOutputTests.cs`, as 14 and 18 print it, before it is read.**
- **Where a join null-extends, an entry is read only at the node that computes it and only when that node is preserved.**  An aggregate is read only at the grouped `Aggregate` that computes it, never inside a value a child printed.
- **Before 17 a `$k` from 1 to `WalkScope.ParameterCount` is the statement's parameter and never an `InitPlan`'s value**, which prints the same ([expressions](../../../../../docs/architecture/postgres-nullability.md#expressions)).
- **An `Aggregate` or a `WindowAgg` computes its own value, though a child prints the same text** (`PlanExpression.IsOwnValue`).
- **A window aggregate is read only by a frame `PlanWindows` proves holds the current row**, and a `VALUES` column only for a plan that is a `Values Scan` under nodes that never project.
- **An operator, a function or an aggregate other than `count(*)` and the rankings is read only by an exact signature of `TotalFunctions` or by a name of `CatalogOverloads`**, a cast only within a family of `SetOperationTypes`.  Any of them, a ranking and a literal's type name are read only when the session finds `pg_catalog` first (`PostgresSearchPath`).  What a row of either table needs is in the table's remarks.

## Set operations

- **A set operation's column of no origin is answered from its inputs** (`NullabilityWalk.SetOperations.cs`, [set operations](../../../../../docs/architecture/postgres-nullability.md#set-operations)).  A `*SELECT* <k>` alias alone proves no position.  A branch's value counts only when its type carries to the column's (`SetOperationTypes.Carries`).

## Fixtures

- **Every fixture case gives one answer on every supported major, 14 to 18** ([the walk in the fixtures](../../../../../docs/architecture/postgres-nullability.md#the-walk-in-the-fixtures)).  A shape that two majors plan differently is a test of `tests/DatabaseTests/Postgres/Describer/Walk/WalkTests.cs` with each version's answer, and not a fixture.
- **`tests/SqlSource.Tool.Tests/Fixtures/WalkMatrixTests.cs` holds what each `walk-*` case must give, by hand**: a recording that disagrees with it is a bug to find, and the table is not changed to fit one.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
