# 0-1b Verify the research: what generated code rests on - Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Measure on the pinned images every behaviour of `MySqlConnector` that phase 3's generated code builds on, propose the generator's lowest `MySqlConnector`, and write it all as part 3 of the findings.

**Architecture:** A throwaway .NET console program, outside the repository, compiled once per driver version from one shared source tree, runs each measurement against four containers (both engines' floor and default images; MariaDB's two nightly images only for a row whose answer differs between 10.11 and 12.3).  Each task measures one group of the spec's rows, keeps the raw output in the scratch folder and drafts its sections of part 3; the last task assembles them, writes the conclusions and edits the documents the findings change.

**Tech Stack:** .NET SDK 10.0.401 building `net8.0` (runtime 8.0.16), `MySqlConnector` 2.4.0 / 2.5.0 / 3.0.0 (2.2.7 and 2.3.0 for one check), NetTopologySuite, Docker.

**Spec:** [`docs/superpowers/specs/2026-12-03-mysql-mariadb-0-1b-verify-generator-findings-design.md`](../specs/2026-12-03-mysql-mariadb-0-1b-verify-generator-findings-design.md)

## Global Constraints

- No product code, test, golden file, fixture or sidecar changes.  The probe program is not committed; statements worth keeping go into `probes/schema.md`.
- Images, exactly: `mysql:8.4.13.1` (My8.4), `mysql:9.7.4.1` (My9.7), `mariadb:10.11.20` (Ma10.11), `mariadb:11.4.14` (Ma11.4), `mariadb:11.8.10` (Ma11.8), `mariadb:12.3.4` (Ma12.3).
- The schema is `probes/schema.md`, loaded as root into database `spike`, blocks in page order, by the engine scoping of its `##` headings.
- Parameters are made by `CreateParameter()` on a command or a batch command, `ParameterName` and `Value` set and nothing else unless the row says to set `MySqlDbType`; never `new MySqlParameter`.
- Generated code runs unprepared; measure unprepared and note where prepared differs.
- Record raw output, condensed per server and driver, never a summary alone.
- Findings form (0-1a's): a `###` section per row of the spec's table, the SQL or code run, a `text` block of condensed output, then a line starting **Held**, **Held with a difference**, **Did not hold** or **New**.
- The floor is *proposed*; the owner accepts it before 3-5.  Nothing waits on that here.
- A finding that overturns an outline call goes to the owner (through the manager) with the alternatives; this unit picks no new default.
- 0-1c writes part 2 of the same file beside this unit: write only part 3 and the "What changes" items it adds.

## Review Focus

- **A batch item that reads as "worked" because the probe never looked.**  Each batch row prints every item's `RecordsAffected`, the exception's fields and the rows after, never only "threw".
- **Prepared state leaking between probes.**  A text prepared on a session changes how later unprepared commands of it run (0-1a); every probe that is not about that uses a fresh connection with `Pooling=false` and unique text.
- **A driver difference masked by running one driver.**  Every read and binding row runs on 2.5.0 and 3.0.0 and the draft says where they differ, or "same on both".
- **Server state left by a probe** (global `time_zone`, isolation, `max_allowed_packet`, `sql_mode`).  A probe that sets a global puts it back in `finally`.
- **MariaDB's in-between images skipped where they matter.**  A row whose answer differs between Ma10.11 and Ma12.3 runs on Ma11.4 and Ma11.8 too.

---

### Task 1: The harness and the floor's API facts

**Files (scratch, not committed):** `$S/probe/src/{Program,Servers,Schema,Out}.cs`, `$S/probe/drivers/<version>/Probe.csproj`, `$S/probe/run.sh`, `$S/probe/out/`, `$S/probe/drafts/`, where `$S` is the session's scratchpad.

**Interfaces:**
- Produces: `run.sh <driver-version> <section> [server labels...]`, which builds `drivers/<version>` and runs `Sections.<section>` once per server, writing `out/<section>-<version>.txt`; `Servers.All` (label, engine, connection string); `Schema.Load(MySqlConnection, Engine)`; `Out.Line(string)`; a compile constant `DRIVER_GE_2_5` for code that names APIs absent earlier.

- [ ] Start the four containers (`--name p01b-<label>`, ports 33084, 33097, 33111, 33123; 33114 and 33118 for the nightly pair when needed), root password and database `spike`, and load the schema on each.
- [ ] Build on 2.2.7, 2.3.0, 2.4.0, 2.5.0 and 3.0.0; section `Floor` prints `DbBatchCommand.CreateParameter()` (on a batch command, run), whether `MySqlDbType.Vector` and `MySqlDecimal` exist, and `GetFieldValue<ReadOnlyMemory<float>>` / `GetFieldType` of a MySQL 9.7 `VECTOR` column.
- [ ] Draft "The floor" from nuget.org's list of 2.x and 3.x releases with their target frameworks, the version history, and the `Floor` output.

### Task 2: Reads

Rows: Reads; Booleans and GUIDs; what the review already measured about these reads; Wide decimals; Zero dates; `TIME` beyond a day; Reading a C# enum; JSON (reads and `GetFieldType`); `VECTOR`.

- [ ] Section `Reads`: for each `customers` column, `GetFieldType` and `GetFieldValue<T>` for the map's type and each alternative the spec names, with a value and with `NULL` (seed a row with every column set, and one with every nullable column `NULL`); `YEAR` on MariaDB from the table column.
- [ ] Sections `Guids`, `WideDecimal`, `ZeroDates`, `TimeRange`, `Enums`, `Json`, `Vector` for the remaining rows, each under the connection-string settings the spec lists; `VECTOR` tables under a heading that names the versions.
- [ ] Run on 2.5.0 and 3.0.0 on the four servers; `Vector` also on 2.4.0.  Diff the two drivers' outputs.
- [ ] Draft the sections.

### Task 3: Binding, literals and the emitted text

Rows: Binding; The literal the driver writes; Neutral emitted text (G18); Names; A column with no alias; User variables at run time.

- [ ] Section `Binding`: each C# type of the map bound by value alone into an `INSERT` of a matching column then read back, on a command and on a batch command; then with `MySqlDbType` set for the types the spec lists.
- [ ] Section `Literals`: the text the driver sends for each type, read from `mysql.general_log` (or `performance_schema`), unprepared.
- [ ] Section `EmittedText`: the empty-list form, the null test `@ids IS NULL` with its `bool` parameter (true and `NULL`), the empty list inside a `GROUP BY` expression, and statements of 2, 1,000, 65,535, 65,536 and 300,000 parameters; with and without `FROM DUAL`.
- [ ] Sections `Names`, `NoAlias`, `UserVariables`; run, diff, draft.

### Task 4: A column computed from a parameter

- [ ] Section `Computed`: the eight expressions of the spec; per expression the prepare's column type with `?`; unprepared with the driver's literal for `int`, `long`, `decimal` with and without a fraction, `double`, `string`, `bool`, `DateTime` and null; prepared with each; and `GetFieldValue<T>` of the type the prepare's answer gives.  Run, draft the table and which ways of describing such a column it leaves open (recommend none).

### Task 5: Execution

Rows: Rows affected; Cancellation and timeouts; Isolation; The session after a transaction; After an error; `TIMESTAMP` and time zones.

- [ ] One section per row; isolation on a server whose global default is set to `READ COMMITTED` for the probe and put back.  Run, draft.

### Task 6: Batches

Rows: `DbBatch`; A batch that runs prepared unasked; Batch size.

- [ ] Section `Batch`: every combination the spec lists, printing `CanCreateBatch`, exception type, number, `BatchCommand`, each item's `RecordsAffected`, the rows after, and through `ExecuteReader` each result's `FieldCount`, `RecordsAffected` and the `NextResult` calls.
- [ ] Sections `BatchPrepared`, `BatchSize` (a batch and a single long-list command past `max_allowed_packet`; the connection's `State` after and a next command on it).  Run, draft.

### Task 7: Spatial

Rows: Spatial; Spatial axis order and edge cases.

- [ ] Add the spatial columns with SRID to `probes/schema.md` if the probes need them; section `Spatial` per the spec's two rows, with NetTopologySuite's `WKBReader` and `WKBWriter`.  Run, draft.

### Task 8: Assemble and change the documents

- [ ] Part 3 of `verified-findings.md`, "Generated code": the head of the measurement, the drafted sections in the spec's row order, then "The floor" (proposed, and a line for the owner's acceptance), "A column computed from a parameter", "Decisions the findings confirm or overturn", "What changes".
- [ ] Edit the briefs of `phase-3-generator.md` that a finding changes, the outline (units row 0-1b `done`; "Limits the manual states" and "My calls" only where the owner has ruled), and `probes/schema.md`.
- [ ] Send any finding that overturns an outline call to the manager as an owner question.
- [ ] `0-1b-notes.md` in the shared notes folder; `./format.sh`, `./pre-commit-validation.sh`, commit.
