# TD-0133 SQL Server column event members Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The SQL Server describer's events write a column row with every member of `SqlServerColumnRow`, `computedDefinition` and `isSparseColumnSet` included, and TD-0133 is resolved.

**Architecture:** `SqlServerEvents.ColumnRowOf` maps a `SqlServerColumnRow` to a `LogValue` map; it gains the two last members, named as the capture names them.  The test helper `SqlServerEventCases.ColumnRowMap` mirrors it, one test pins the names and values by a literal map, and `RunLogRedactionTests` checks that a definition, which is catalog SQL, is redacted.

**Tech Stack:** C#, xUnit, Shouldly.

**Spec:** `docs/tech-debt/TD-0133-sql-server-column-event-leaves-out-two-members.md`

## Global Constraints

- Member names are the capture's: `computedDefinition` and `isSparseColumnSet` (as in `tests/SqlSource.Tool.Tests/Fixtures/Describers/mssql/*/capture.json`).
- The two members come last, after `persistedNotNull`, in the record's order.  A member is added and never renamed.
- Resolving the item follows `docs/tech-debt/AGENTS.md`: delete the item file, remove its row from `docs/tech-debt/README.md`, remove every `TD-0133` reference.  It has no `site/` limit.

## Review Focus

- A row whose two members are null (a capture recorded before them): the map holds both names with null values, never leaves them out.  Covered by `ColumnRowMap(Rowstat)` in the existing literal test, whose `Rowstat` has both null.
- A definition holding the connection's value: written as `***`.  Task 1's redaction check.
- A member written under the other's name, or swapped values: the literal test gives each a distinct non-null value.

---

### Task 1: Log both members, pin them, check redaction, and resolve TD-0133

**Files:**
- Modify: `src/SqlSource.Tool/Describing/SqlServer/SqlServerEvents.cs` (`ColumnRowOf`, and the class remarks)
- Modify: `tests/SqlSource.Tool.Tests/SqlServerEventCases.cs` (`ColumnRowMap`)
- Modify: `tests/SqlSource.Tool.Tests/Describing/SqlServer/SqlServerEventsColumnTests.cs` (`Columns_RowsOfTheServer_WritesTheSqlTheDeclarationsAndEveryMemberOfEachRow`)
- Modify: `tests/SqlSource.Tool.Tests/Logging/RunLogRedactionTests.cs` (`ColumnRowOf`, `ShouldHaveTheMarkInEachRowString`)
- Modify: `docs/architecture/sqlserver-describer.md` (the paragraph after the table of events)
- Delete: `docs/tech-debt/TD-0133-sql-server-column-event-leaves-out-two-members.md`; remove its row from `docs/tech-debt/README.md`

- [ ] **Step 1: Write the failing tests**

In `Columns_RowsOfTheServer_WritesTheSqlTheDeclarationsAndEveryMemberOfEachRow`, describe a computed column instead of `IdColumn`: `IdColumn with { Name = "length", IsNullable = true, IsIdentityColumn = false, IsComputedColumn = true, SourceColumn = "length", ComputedDefinition = "(len([name]))", IsSparseColumnSet = false }`, with the request's SQL selecting `length`, and the literal map changed to match and ending with `new("computedDefinition", "(len([name]))"), new("isSparseColumnSet", false)`.  Add the two members to `ColumnRowMap`.

In `RunLogRedactionTests.ColumnRowOf`, pass `false, value, true` after `SourceType` (persisted not null, the definition, a sparse column set), and add `"computedDefinition"` to the names of `ShouldHaveTheMarkInEachRowString`.

- [ ] **Step 2: Run them to see them fail**

Run: `zsh -l -c 'dotnet test tests/SqlSource.Tool.Tests --filter "FullyQualifiedName~SqlServerEvents|FullyQualifiedName~RunLogRedactionTests"'`
Expected: the literal test and the columns, operands, origins and table redaction tests fail on the missing members.

- [ ] **Step 3: Add `new("computedDefinition", row.ComputedDefinition)` and `new("isSparseColumnSet", LogValue.Of(row.IsSparseColumnSet))` to `ColumnRowOf`, after `persistedNotNull`**

- [ ] **Step 4: Run the tests to see them pass**

Same command; expected: PASS.

- [ ] **Step 5: Docs and the item**

`SqlServerEvents`' remarks: "A row is a map of the members of its record, named as the capture names them." with the TD-0133 exception removed.  `docs/architecture/sqlserver-describer.md`: "A row is a map of every member of its record, `sourceType`, `persistedNotNull`, `computedDefinition` and `isSparseColumnSet` included, an error row …".  Delete the item file and its row; `grep -r "TD-0133" .` finds nothing outside git history.

- [ ] **Step 6: Format, validate, commit**

Run `./format.sh`, then `./pre-commit-validation.sh`; commit.
