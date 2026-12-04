# 0-4b - Tool: shared code stops naming two describers

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** 0-4a.  **Closes:** T5, T6, T10, T14, and the binary `ConstantOf` of `DescriberRevisionGuardTests`.

## Goal

The shared tool code and its tests hold no list of the two describers and no rule that is one engine's by accident.  The describers are registered in one place.  A describer added later is held to the capture rules, has its decisions printed by `replay`, can state a floor with a minor, and gets no PostgreSQL reading of its sample SQL, with no list to edit.  `docs/architecture/tool.md` says how a describer is added.

Nothing a user sees changes, and no recorded file changes by a byte.  1-4 builds on this.

## Today

- **`SampleSql.Build`** switches on the engine for the stand-in of a list's null test, `(SELECT NULL)` or `NULL`.  For any engine whose stand-in is not `NULL` it calls `WithStandIns`, which calls `IndexPredicates`, a reader of `ON CONFLICT (...) WHERE` that lexes with `SqlDialectRules.PostgreSql`.
- **The floor.**  `DescriberSession.IsBelow(string version, int minimum)` compares `Versions.LeadingMajor`, so a floor is a major.  `PostgresSession` and `SqlServerSession` each hold `MinimumMajorVersion = 14`, which their errors print, and give `SessionOpening.IsBelowTheFloor` a function that calls `IsBelow`; SQL Server's exempts the Azure editions first.
- **Registration.**  `ToolHost.Create` makes `new DescriberRegistry([new PostgresDescriber(), new SqlServerDescriber()])` inline.  `DescriberRegistry` can only `Find(SqlDialect)`.  The tests' `CliRun.ReleasedDescribers` reaches the list through `ToolHost.Create().Describers`.
- **`CallRecordTests.Under`** is two namespaces, `SqlSource.Tool.Describing.Postgres` and `SqlSource.Tool.Describing.SqlServer`; `src/SqlSource.Tool/Describing/AGENTS.md` tells a new describer to add its own.
- **`ReplayLines`** prints an event without `--verbose` when its name, after the canonical name of any describable dialect and a dot, is one of its own `Decisions`: `walk.node`, `walk.column` and `table-match`.  PostgreSQL writes all three (`PostgresEvents`); SQL Server writes `table-match` (`SqlServerEvents`).  `ReplayCommand` makes it with the log, the output and `verbose`.
- **`DescriberRevisionGuardTests.ConstantOf`** is `engine == SidecarValues.Engine.SqlServer ? "SqlServer" : "Postgres"`, for the message that names the constant of `DescriberRevisions` to raise.
- **`IQueryDescriber`** has `Dialect`, `SecretsOf`, `RewriteOf` and `OpenAsync`.  The tests implement it in `FakeDescriber`, `ThrowingDescriber` and the `Probe` of `FixtureReplayTests`.

## Design

### `SampleSql` (T5)

`IndexPredicates` becomes `PostgresIndexPredicates`, and `WithStandIns` becomes `WithPostgresStandIns(text, nullTests)`, which owns `SubqueryOfNull`.  `Build`'s switch on the engine moves to its end and gives the finished text: PostgreSQL's arm calls `WithPostgresStandIns` when there is a null test, SQL Server's returns the text, and the default throws as today.  So an engine added to the switch chooses its own text and cannot reach PostgreSQL's reader.  Rejected: a stand-in per engine with a shared `WithStandIns`, which is today's shape and the cause of T5.

### The floor (T6)

A new type in `Describing/Describers/`:

```csharp
internal sealed class ServerFloor
{
    public ServerFloor(params int[] parts);   // one or more, none negative
    public bool Excludes(string version);     // the server is below the floor
    public override string ToString();        // "14", "8.4"
}
```

- `Excludes` reads `version` from its start as ASCII digits separated by single dots and compares number by number with the parts; the first that differs decides.  It is false when every part is equal, and when the version gives no number where the floor has a part (no digit, no dot, or more digits than an `int` holds): the tool cannot tell, as `IsBelow` says today.
- `DescriberSession.IsBelow` is deleted.  `PostgresSession` and `SqlServerSession` keep `MinimumMajorVersion`, add `static readonly ServerFloor Floor = new(MinimumMajorVersion)` and call `Floor.Excludes(server.Version)` where they called `IsBelow`.  SQL Server's Azure exemption and `SessionOpening` do not change.
- **`ServerFloor` is the type a later describer holds for its floor.**  The flavour of 1-4 holds a `ServerFloor` for each engine, `new(8, 4)` and `new(10, 11)`, and not an array of its own, and its error prints `ToString()`.
- Rejected: `System.Version`, which needs two parts, so `14` could not be a floor and `18beta1` could not be read.

### One registration (T10)

- **`ToolHost.CreateDescribers()`** returns the released tool's `DescriberRegistry` and is the one place in the tool that names the describers.  `ToolHost.Create` calls it, and so does the tests' `CliRun.ReleasedDescribers`.  **It is where 1-4 registers its describer**, once per dialect.  It takes no argument in this unit.
- **`DescriberRegistry.All`**, an `IReadOnlyList<IQueryDescriber>`, gives the describers in the order given.
- **`CallRecordTests.Under`** is the distinct `GetType().Namespace` of `ToolHost.CreateDescribers().All`.  `Exactly`, the tests' own namespace, stays.

### `ConstantOf`

`DescriberRevisionGuardTests.ConstantOf(engine)` is the name of the constant of `SidecarValues.Engine` whose value is `engine`, found by reflection.  A new theory over the engines holds that `DescriberRevisions` has an `int` constant of that name, equal to `DescriberRevisions.Of(engine)`.  So a later engine's constant of `DescriberRevisions` is named as its constant of `SidecarValues.Engine` is, or the theory fails.

### Decision events (T14)

- `IQueryDescriber` gains `IReadOnlyList<string> DecisionEvents { get; }`: the names of its events, without the engine, that `replay` prints without `--verbose`.  It has no default, so a new describer must decide.
- `PostgresDescriber` gives `walk.node`, `walk.column` and `table-match`; `SqlServerDescriber` gives `table-match`.  Each list is built from constants that the engine's `*Events` writers also use, so a name cannot drift from its event.  The tests' `FakeDescriber` and `ThrowingDescriber` give an empty list, and `Probe` its inner describer's.
- `ReplayLines` takes `string engine, IReadOnlyList<string> decisions` after `verbose`, and an event is a decision when its name is the engine, a dot and one of them.  `ReplayCommand` passes the canonical name of the prepared replay's dialect, `prepared.DialectChoice.Dialect`, which 0-4a gave it, and `prepared.Describer.DecisionEvents`.  What `replay` prints for the two engines is unchanged.

## Tests

- **`SampleSqlTests`** pass unchanged: the same text for both engines.
- **`ServerFloorTests`** take the rows of `DescriberSessionTests.IsBelow_Version_ComparesItsLeadingMajor`, which goes, and add floor `8.4` against `8.0.36`, `8.4.0`, `8` and `9.0`, and `10.11` against `10.6.18-MariaDB` and `11.4.2`; `ToString`; and a constructor that refuses no part and a negative one.  The rest of `DescriberSessionTests` uses a `ServerFloor` in its test session.
- **`DescriberTests`**: `All` is the describers in the order given.  A test holds that `ToolHost.Create().Describers` has a describer for each dialect of `SqlDescribableDialects.All`, if none does already.
- **`CallRecordTests`**: a theory over the registered describers holds that records are found under each one's namespace.  `Records_OfSqlServer_AreFound` is not edited.
- **`DescriberRevisionGuardTests`**: the new theory above.
- **`ReplayLinesTests`** construct with an engine and a list: a listed name of that engine prints, the same name of another engine does not, and `--verbose` prints all.  One test per describer holds its `DecisionEvents`.  `ReplayTests` pass unchanged.
- **Byte-identical**: everything under `tests/SqlSource.Tool.Tests/Fixtures/`, every `*.sqlsource.json` of `tests/DatabaseTests/` and `examples/`.

## Documents

- **`docs/architecture/tool.md`**: "The host" (`CreateDescribers`), "Describing" (PostgreSQL's reader by name), and the new section below.
- **`docs/architecture/bundles.md`**, "What it prints": the describer names its decisions.  **`postgres-describer.md`**, "The describer contract": `DecisionEvents`, `ServerFloor`, and `DescriberSession` without `IsBelow`.
- **`src/SqlSource.Tool/Describing/AGENTS.md`** drops "adds it to `Under`" and names `ToolHost.CreateDescribers` as the registration.
- The unit's row of the units table in the epic outline.
- Nothing under `site/`; no tech-debt or deferred entry.

**"Adding a describer"** is an `##` section of `tool.md` before "Bug-report bundles", the tool's half of the generator's "Adding a database engine", numbered as that recipe is, each step with what fails when it is skipped:

1. The generator's half, by link; the driver's `PackageReference`, the `InternalsVisibleTo` of its database-test project, and `tools/check-package.sh`.
2. The describer: its folder and namespace under `Describing/`, `IQueryDescriber`'s members, one instance per dialect in `ToolHost.CreateDescribers`.
3. The session: `DescriberSession`, `SessionOpening`, `ServerFloor`, the request's `DialectChoice` for a describer that lexes, failures and never a throw.
4. Call records: the exchange, the record rules, `CallRecordTests`, method names that never change.
5. Events: the engine's prefix, `DescriberEvents`, `DecisionEvents`.
6. `SampleSql.Build`'s arm; `SecretsOf`, `RewriteOf` and `ConnectionTexts`.
7. Fixtures: `tests/SqlSource.Tool.Tests/Fixtures/Describers/<engine>/`, its `revision.json`, the constant of `DescriberRevisions`, `DescriberRevisionGuardTests`.
8. Bundles: `EngineRenamings.For`, `BundleDescribers.For`, the vocabulary, a bundle fixture, the leak check.
9. Scripts and tests: `tools/record-fixtures.sh`, `tools/describe-end-to-end.sh`, `tools/pull-test-images.sh`, `tools/test-scopes.txt`, the database-test project, the pinned images, the engine's page of `docs/architecture/` and its `AGENTS.md`.
10. The test review's lists, in `.claude/skills/reviewing-test-quality/`: each new project under `tests/` in `projects.txt` or `excluded.txt`, and a scope in `scopes.txt` for `Describing/<Engine>/`, as `Describing/Postgres` and `Describing/SqlServer` have, since every source file of the tool must be in exactly one scope; the scope of `Bundles/Renaming/**` already takes an engine's renaming folder.  `SkillDataTests` in `tests/SqlSource.Repository.Tests/TestReview/` fails until they are.

## Out of scope

- The dialect's options in the plan, the request, the hash and a bundle: 0-4a.
- `DescriberRevisions.Of` and `SqlDescribableDialects`: 0-2.  The constants of the two new engines: 1-1b.  What `DescriberRevisionGuardTests` asks of an engine while it is dark: 1-1c.
- The dark switch, and whether a registration depends on it: 1-1a and 1-4.
- `tools/check-package.sh`'s list of required files: 1-4.
- The renamer's lexical rules: 4-1.
- `DescribeStep`'s PostgreSQL names, which the audit lists as build-flagged and no brief of phase 0 takes.

## Left to the plan

- The order of the commits.
- The names of the constants behind each `DecisionEvents`.
- The wording of comments that say "both describers" in the files this unit edits.

## Risks and checks first

- **`ServerFloor` against real versions.**  Check `Excludes` with the `serverVersion` of both engines' recorded fixtures (`18.6`, `17.0.5015.4`) before `IsBelow` goes.
- **`AGENTS.md` room.**  `src/SqlSource.Tool/Describing/AGENTS.md` has 864 bytes left; the edit must not grow it.
- **What this unit takes from 0-4a.**  It starts from 0-4a's code: `PreparedReplay` holds `DialectChoice` and no `Dialect`, which `ReplayCommand` reads, and step 3 of the recipe names `DescribeRequest.DialectChoice`.  0-4a also changed `SampleSql.RequestOf` and `tool.md`, which this unit edits further.
- **The test review's scopes.**  New files of this unit, such as `ServerFloor.cs`, fall in the existing `Describing/Describers` scope of `scopes.txt`; check that `SkillDataTests` passes.
- **Merges.**  0-2 edits the files beside `DescriberRevisionGuardTests`; whichever merges second keeps both.
