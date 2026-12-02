# TD-0138 - The allocation tests compare against SQL the generator no longer sends

## Problem

The maintainability review of 2026-12-02 found that 8 of the 10 hand-written SQL constants of `tests/DatabaseTests/QueryMethodAllocation` differ from the text the generated method sends.  [`QueryMethodAllocation/AGENTS.md`](../../tests/DatabaseTests/QueryMethodAllocation/AGENTS.md) says each generated method is measured against a hand-written one "that makes the same calls".  Commit `afb1f27f` (#371) formatted the linked query files with sqlfluff, and the constants kept the old text.  Before it every constant equalled its query.  The generator keeps each line's indentation, joins lines with `\n` and drops blank and marker lines ([`SqlTextBuilder`](../../src/SqlSource/Parsing/SqlTextBuilder.cs)).

| Constant | Query | What differs |
|----|----|----|
| `Postgres/AllocationTests.cs:75` `GetAccountNameSql` | `Postgres/EndToEnd/Queries/Accounts.sql:64-68` | `SELECT id, name` against a column on each line, 52 against 60 characters |
| `Postgres/AllocationTests.cs:77` `StreamAccountsSql` | `Postgres/EndToEnd/Queries/Streaming.sql:8-12` | one line against five, 42 against 50 |
| `Postgres/AllocationTests.cs:81-83` `ListClosedBeforeSql` | `Accounts.sql:115-121` | the select list, 110 against 122 |
| `Postgres/AllocationTests.cs:122` `NumbersSql` | `Postgres/EndToEnd/Queries/RowBuffers.sql:11-12` | a space against a line break before `ORDER BY`, same length |
| `SqlServer/AllocationTests.cs:52-53` `SearchAccountsSql` | `SqlServer/EndToEnd/Queries/Shapes.sql:16-21` | the select list, 87 against 95 |
| `SqlServer/AllocationTests.cs:91` `StreamAccountsSql` | `SqlServer/EndToEnd/Queries/Streaming.sql:8-12` | the select list, 46 against 54 |
| `SqlServer/AllocationTests.cs:101-103` `GetNodaValuesSql` | `SqlServer/EndToEnd/NodaTime/Queries/NodaTime.sql:23-32` | seven columns on one line against one each, 146 against 174 |
| `SqlServer/AllocationTests.cs:106-110` `NumbersSql` | `SqlServer/EndToEnd/Queries/RowBuffers.sql:13-24` | `AS d (v))` against `AS d(v))` |

The constants paths are under `tests/DatabaseTests/QueryMethodAllocation/` and the queries under `tests/DatabaseTests/`.  `ListAccountsSql` and `InsertNodaValuesSql` are equal.  Nothing ties a constant to its query, so the next `./format.sh sql` can break them again unseen.

## Why it exists

A constant is a copy of its query, and no test compares them.  The project runs only in the nightly allocation jobs, so a check there would not fail the pull request that reformats a query.

## Impact

Medium.  On PostgreSQL, Npgsql rewrites the parameters of an unprepared command on each call, so the generated side of `GetAccountName*`, `StreamAccounts` and `ListClosedBefore*` sends 8 to 12 characters more, which comes out of the 64-byte margin of each call and can hide an allocation the generator adds.  On SQL Server the effect is likely nil, but the four comments of `SqlServer/AllocationTests.cs` that say "as the generated method sends it" are false.

## Proposed fix

Copy the kept text into the eight constants.  Add a check, in a project that CI runs, that each constant equals the kept text of its named query in the linked file.  Add the rule to `QueryMethodAllocation/AGENTS.md`.

## Trigger

The next run of the allocation jobs that is read for a regression, or the next format of the linked query files.
