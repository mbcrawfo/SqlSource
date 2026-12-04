# 0-1a Verify the research: the pins, and what phase 1 rests on - Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Choose the image and driver pins on 2026-12-04, measure on them what phase 1 rests on, and write the findings with their SQL and output.

**Architecture:** A throwaway .NET 10 console program over `MySqlConnector` (not committed) reads its schema from the committed `probes/schema.md`, starts nothing itself, and runs every probe of the spec against six containers started by `docker run`, printing condensed `text` blocks.  The findings document is written from that output.

**Tech Stack:** Docker 29.8.2 on macOS arm64, .NET SDK 10.0.401, `MySqlConnector` 3.0.0, the six pinned images.

**Spec:** `docs/superpowers/specs/2026-12-03-mysql-mariadb-0-1a-verify-describer-findings-design.md`

## Global Constraints

- No code of the product changes; no `.sql` file is added; nothing under `site/`, `examples/` or the readmes; `docs/research/` is not edited.
- The probe program is not committed; its SQL lives in `docs/superpowers/specs/2026-12-03-mysql-mariadb/probes/schema.md` as fenced SQL.
- Pins follow the spec's rules table: newest `mysql:8.4.x` and `mysql:9.7.x` by four-part hotfix tag, newest `mariadb:10.11.x`, `11.4.x`, `11.8.x`, `12.3.x`; `MySqlConnector` newest stable 3.x targeting `net8.0`; `Testcontainers.MySql` and `.MariaDb` newest stable.
- Each finding ends in one line starting **Held**, **Held with a difference** or **Did not hold**, quoting the research's claim in a few words.
- A finding that removes something the outline promises stops the unit and goes to the owner with its evidence; it is not edited away.
- The PR title names neither MySQL nor MariaDB until 1-1a has merged.

## Review Focus

- **A rebuilt image under an unchanged tag.**  Docker Hub rebuilt every tag on 2026-12-02; the digest recorded must be the one pulled and probed, read from `docker image inspect`, not the hub's listing alone.
- **MariaDB 11.4, never run by the research.**  Every item runs on it too; a difference from 10.11 and 11.8 is reported as such.
- **The reflection on a member that moved.**  Each member is read by name and kind (field or property) and its absence is printed, never thrown past.
- **A canary that writes through a path the checker does not watch.**  The state check reads every observable the spec lists before and after each canary, including the sequence and the lock from a second session.
- **Secrets in the driver's log.**  The logging probe searches each message for the password, the SQL text and the bound value, not only for the word "password".

---

### Task 1: The pins

**Files:**
- Create: `docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md` (head and pins table)

- [ ] **Step 1:** Read Docker Hub's tags for each line and pull each pin; record the digest from `docker image inspect --format '{{index .RepoDigests 0}}'` and the platforms from the hub's tag listing (`linux/amd64`, `linux/arm64`).
- [ ] **Step 2:** Read nuget.org's versions of `MySqlConnector`, `Testcontainers.MySql`, `Testcontainers.MariaDb` and their dependency on the `Testcontainers` core; decide whether `Testcontainers.PostgreSql` and `.MsSql` must move (central transitive pinning is on in `Directory.Packages.props`).
- [ ] **Step 3:** Read each line's end of life on the vendor's page and endoflife.date; note any newer LTS line.

### Task 2: The probe schema

**Files:**
- Create: `docs/superpowers/specs/2026-12-03-mysql-mariadb/probes/schema.md`

- [ ] **Step 1:** Write the schema as fenced `sql` blocks under headings: "Both engines" (the 36-column `customers`, `orders` with a `NOT NULL` foreign key, `canary`, `side_log`, `v_customers`, `v_cust_orders`, `v_c`, `v_lj`, `f_side()`, `f_det_side(n INT)` (a `DETERMINISTIC` function that writes `side_log`), `p_side()`, `p_orders(IN cid INT)`, the `AFTER INSERT` trigger, the seed), "MariaDB only" (`seq1`, the `UUID`, `INET4`, `INET6` columns), "MySQL only" (nothing the research needs, said so).  Statements are separated by a line holding only `;;` inside a block so a routine's body may hold `;`.
- [ ] **Step 2:** Load it on all six servers through the probe program; every statement succeeds on each, as root and, for the setup item, as a plain user.

### Task 3: The probe program and the measurements

**Files:**
- Scratch only: `$SCRATCH/probe/` (`Probe.csproj` on `MySqlConnector` 3.0.0, `Program.cs`, one file per item); not committed.

- [ ] **Step 1:** Reflection first (the epic's top risk): enumerate the members the spec names with their kind, type and accessibility; read `ColumnDefinitionPayload`'s fields; measure closing a statement (`Prepared_stmt_count` after prepare, after `ResetConnection`, after dispose, after close).  If a member is gone, find its replacement; if the metadata cannot be reached, stop and ask the owner.
- [ ] **Step 2:** The remaining items of the spec's table, in its order, each printing one condensed block per server: canaries (20), `SchemaOnly`, `IgnorePrepare`, user variables, open, errors, connection string, versioned comments, lexing, driver logging, the describer's own SQL and backslash escapes (with the general log), the alias origin, privileges at prepare, timeouts, server settings, setup.
- [ ] **Step 3:** Also measure what 1-5a asks first and is cheap here: `Prepared_stmt_count` after `ResetConnectionAsync`, one `?` per use with names added under both `AllowUserVariables`, whether `init_connect` runs again after a reset; and what 1-4 asks: the builder's string with `IgnorePrepare` forced, `SocketException` in the chain of a refused port, `AllowPublicKeyRetrieval` need (for 1-3a).

### Task 4: The findings document and the units it changes

**Files:**
- Modify: `docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md` (part 1, "What did not hold")
- Modify: each spec or brief a finding changes; the outline's units table (0-1a `done`)

- [ ] **Step 1:** Write part 1, one section per item: SQL or pointer into `probes/`, condensed output per server in a `text` block, the verdict line.
- [ ] **Step 2:** Write "What did not hold", each entry naming the unit it changes, and edit that unit's spec in the same change.
- [ ] **Step 3:** Set 0-1a's row to `done`; run `./format.sh` and `./pre-commit-validation.sh`; commit.

## Self-review

Every row of the spec's "What is measured" maps to Task 3 Step 2; the pins and their checks to Task 1; `probes/schema.md` to Task 2; the document's three parts and the edits to Task 4.  No task builds product code, so the plan has no unit tests: the evidence is the printed output, quoted in the findings.
