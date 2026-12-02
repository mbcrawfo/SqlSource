# TD-0133 - The SQL Server column event leaves out two members of its row

## Problem

The maintainability review of 2026-12-02 found that [`SqlServerEvents.ColumnRowOf`](../../src/SqlSource.Tool/Describing/SqlServer/SqlServerEvents.cs) logs a `SqlServerColumnRow` only up to `persistedNotNull`.  It leaves out `ComputedDefinition` and `IsSparseColumnSet` ([`SqlServerCalls.cs`](../../src/SqlSource.Tool/Describing/SqlServer/SqlServerCalls.cs)), the two members added to the record last, in commits `ce0abb99` and `4738ce65`.  So the `mssql.columns`, `mssql.operands`, `mssql.origins` and `mssql.table` events of a run's log and of a bug-report bundle do not hold the computed column's definition, which `ComputedProofs` proves over, or whether a row is a sparse column set, which decides an `inserted` proof.  The test helper [`tests/SqlSource.Tool.Tests/SqlServerEventCases.cs`](../../tests/SqlSource.Tool.Tests/SqlServerEventCases.cs) has the same omission, so no test sees it.

## Why it exists

Each member was added to the record for a proof, and the event was not updated with it.  The review records the gap rather than changing what the log holds.

## Impact

Low.  A log or a bundle of a query whose answer turns on a computed column or a sparse column set does not show the input that decided it, so diagnosing such a report needs the database again.  The tool never reads these events back.

## Proposed fix

Add `new("computedDefinition", row.ComputedDefinition)` and `new("isSparseColumnSet", LogValue.Of(row.IsSparseColumnSet))` to `ColumnRowOf` and to `SqlServerEventCases`.  A definition is catalog SQL, so check `RunLogRedactionTests` for it.  Then say again in `ColumnRowOf`'s remarks and in [the events of the SQL Server describer](../architecture/sqlserver-describer.md) that a row is a map of every member of its record.

## Trigger

A report whose log lacks one of the two members, or the next member added to `SqlServerColumnRow`.
