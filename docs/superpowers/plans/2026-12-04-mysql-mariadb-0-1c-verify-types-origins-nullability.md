# 0-1c Verify the research: types, origins and nullability - Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Write the research's two nullability probe sets again and keep them, measure on the six pinned images every finding phase 2 rests on, and write them as part 2 of the findings, with the briefs of phase 2 that cite a count or a claim edited to match.

**Architecture:** 0-1a's throwaway .NET 10 console program over `MySqlConnector` 3.0.0, copied and extended in the scratchpad, not committed.  It loads `probes/schema.md`, reads the two new probe files, prepares each statement and reads its definitions by 0-1a's reflection, runs it to look for a `NULL`, compares with the hand-written truth, and prints condensed `text` blocks.  The findings are written from that output.  Executed natively in this session: every task feeds one program and one document, so a subagent per task would rebuild the same context each time.

**Tech Stack:** Docker on macOS arm64, .NET SDK 10, `MySqlConnector` 3.0.0, the six pinned images (`mysql:8.4.13.1`, `mysql:9.7.4.1`, `mariadb:10.11.20`, `11.4.14`, `11.8.10`, `12.3.4`), started by `docker run` with the root password and the database `spike` only.

**Spec:** `docs/superpowers/specs/2026-12-03-mysql-mariadb-0-1c-verify-types-origins-nullability-design.md`

## Global Constraints

- No code of the product changes; no `.sql` file is added; nothing under `site/`, `examples/` or the readmes; `docs/research/` is not edited.
- The probe program is not committed.  Its SQL lives in `probes/schema.md`, `probes/nullability-1.md` and `probes/nullability-2.md`, as fenced `sql` blocks.
- Part 2 of `verified-findings.md` only; 0-1b writes part 3 beside this unit, and a sync keeps both.
- Each section: the SQL or a pointer into `probes/`, condensed output per server in a `text` block, and a line starting **Held**, **Held with a difference**, **Did not hold** or **New**.
- A count that differs from the research's is not a finding that did not hold; a class of column answered differently is.
- A finding that removes something the outline promises goes to the owner through the manager with its evidence.
- The PR carries the label `unreleased-engines` (1-1a has merged).

## Layout of the probe files (left to the plan)

- `##` headings scope blocks as in `schema.md`: "Both engines", "MariaDB only", "MySQL only".
- `###` names a probe; its fenced `sql` block is one statement.
- The block's first line is the truth, a comment: `-- truth: id NN, email N` (one entry per result column, in order; `NN` never `NULL`, `N` can be).  Set 2 adds `-- nullable: v` naming the aliases on the nullable side of the outer query's own joins, for the alias rule.
- The truth of set 1 is written from the schema and the statement before anything runs.  A function's truth is the attempt's (item "Functions thought never null"), not the reasoning's: where they differ, the file is corrected and the findings say so.

**Checking the truth (left to the plan):** by the program.  It runs every statement and prints, per column, the truth, the flag at prepare and whether a `NULL` was seen.  A `NULL` seen in a column whose truth is `NN` stops the count until the truth is fixed; a column of set 2's nullable side that never held a `NULL` is printed as unproven.

## Review Focus

- **A truth that only the seed makes true.**  Truth is about any data the schema admits, not the three seed rows: a `NOT NULL` join through the foreign key, a divisor that is never zero in the seed, a zero date that strict mode keeps out of the seed but not out of the table.
- **A set-2 column that never held a `NULL`.**  Each statement's join condition must never match; the program prints every nullable-side column without a seen `NULL`.
- **The gate evaluated with the wrong notion of "base origin".**  `org_table` is looked up in `information_schema.TABLES` for its type, an empty wire `schema` has no origin, and on MariaDB an alias or CTE named like a table must not pass as the table.
- **An image that differs from its line.**  Ma11.4 and Ma11.8 were not all run by the review; every item runs on all six, and a difference between versions of one engine is reported.
- **The driver's cache.**  Each probe prepares on a fresh connection or a text not prepared before, so the definitions are the server's (0-1a, Reflection).

---

### Task 1: The probe files

**Files:**
- Create: `docs/superpowers/specs/2026-12-03-mysql-mariadb/probes/nullability-1.md`
- Create: `docs/superpowers/specs/2026-12-03-mysql-mariadb/probes/nullability-2.md`
- Modify: `docs/superpowers/specs/2026-12-03-mysql-mariadb/probes/schema.md` (a table of generated columns, a second database, an `ALGORITHM=TEMPTABLE` view, a view of a view, and the `VECTOR` table under a heading that names the versions)

- [ ] **Step 1:** Set 1: one probe per row of the research's "Probe by probe" table, and each row of its list of differing rows, with the truth written first.
- [ ] **Step 2:** Set 2: the eight columns of `v_c` on the nullable side of a `LEFT` and a `RIGHT JOIN` to the view, a derived table, a CTE, two nested derived tables, a derived table over the view and the parenthesised group; then the "More cases" rows and the controls; then the cases the review added (a view of `v_lj` read inside a derived table and a CTE, a view of a view, a CTE named like a table).
- [ ] **Step 3:** Load the schema on the six servers; every block succeeds.

### Task 2: The probe program

**Files:** scratch only (`$SCRATCH/probe/`).

- [ ] **Step 1:** Point the program at this worktree's `probes/`, at ports 33811-33816, and teach the loader the versioned heading.
- [ ] **Step 2:** Add `nullability` (both sets: prepare, read flags, run, look for `NULL`, compare with truth, count per server, list differing rows) and `gate` (the three forms on set 2, plus 2-1's origin rule).
- [ ] **Step 3:** Add one command per remaining row of the spec's table: `wire`, `mariajson`, `catalog`, `params`, `origins`, `rollup`, `spellings`, `totalfns`, `rejecting`, `norows`, `viewdefs`, `casts`.

### Task 3: Measure

- [ ] **Step 1:** Run every command on all six; fix a truth only where a `NULL` was seen against `NN` or the attempt says so, and record each fix.
- [ ] **Step 2:** Keep each command's output in the scratchpad for the findings.

### Task 4: The findings and the briefs

**Files:**
- Modify: `docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md` (part 2; its own "What did not hold" list for part 2)
- Modify: `docs/superpowers/specs/2026-12-03-mysql-mariadb/phase-2-describer.md` (each brief whose count or claim a finding changes)
- Modify: `docs/superpowers/specs/2026-12-03-mysql-mariadb-epic-design.md` (0-1c `done`; any limit the findings add)

- [ ] **Step 1:** Part 2, one section per row of the spec's table, then "The counts", "The gate", "What changes".
- [ ] **Step 2:** Edit the briefs: every count of the research a brief cites is replaced by the findings'; every claim that did not hold is changed.
- [ ] **Step 3:** Escalate any finding that removes something the outline promises.
- [ ] **Step 4:** `./format.sh`, `./pre-commit-validation.sh`, commit; `/branch-review:review` to convergence.

## Self-review

Every row of the spec's "What is measured" has a command in Task 2 Step 3 or Step 2; the two sets and the schema additions are Task 1; part 2, the counts, the gate and the edits are Task 4.  No task builds product code, so the plan has no unit tests: the evidence is the printed output quoted in the findings, and the truth check is the program's.
