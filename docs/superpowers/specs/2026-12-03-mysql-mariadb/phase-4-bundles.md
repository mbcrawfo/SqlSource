# Phase 4 - bundles and renaming

Part of the [MySQL and MariaDB epic](../2026-12-03-mysql-mariadb-epic-design.md).  Read the outline first, and `docs/architecture/bundles.md`, whose section "The engine's contract" fixes the shape of `IEngineRenaming`.  Ids such as T4 are rows of the [audit](audit.md).

A bundle is a describe run's capture with every name of the user's replaced, which a user sends with a bug report and a developer replays.  This phase gives the family its renaming, so that a MySQL or MariaDB bundle leaks no name and replays to the same answer.

## 4-1 The neutral renamer stops knowing two engines' lexical rules

**Goal.**  Every lexical rule of the renamer that is PostgreSQL's or T-SQL's is asked of `IEngineRenaming`, and the two existing engines' bundles do not change.

**Closes.**  T4.

- Read `SqlRenamer`, `TokenCheck` and `TokenCheck.Sql` for rules that are an engine's: the one-letter literal prefixes, `?column?`, `@@` copied as it stands, the leading `@` or `#` stripped from a name, digit separators.  The family will also bring: an unquoted name that starts with a digit (`2fa_codes`), which `NumberAt` refuses whole today; `"..."` being a literal or a name by the file's dialect option; and an alias written as a string literal.  Each becomes a member of `IEngineRenaming` (or of a rules object it gives), implemented for PostgreSQL and SQL Server with today's behaviour.
- If `IEngineRenaming` changes shape, `docs/architecture/bundles.md` changes with it in this pull request.
- No MySQL code is written here.  The pull request lists, from the research and the lexer's `CreateMySqlFamily` rules, the forms the family will need (`_utf8mb4'...'` introducers, `@user_var` under a `-- variable:` marker, `@@session.x`, `:=`, backtick names, `#` comments), so that 4-2 has the list.

**Done when.**  Every bundle fixture and renaming test of the two engines passes unchanged; a unit test per moved rule shows each engine's answer.

**Needs.**  0-4a.  It does not need phases 1 to 3 and may run beside them.

## 4-2 The family's renaming

**Goal.**  `sqlsource diagnose` writes a bundle for a MySQL or MariaDB describe, and `replay` reads it.

- One `MySqlFamilyRenaming` with a flavour parameter; `EngineRenamings.For` gives an instance per engine, since `BundleRenamer` wants the capture's engine equal to the renaming's dialect.
- The field rules for every call record of phase 2: which fields hold a user's name (tables, columns, aliases, databases, view definitions, `COLUMN_TYPE`'s `ENUM` and `SET` labels, error messages), which hold engine words, and which are copied.  A view's definition is SQL and is renamed as SQL.
- `Register`, `RenameOwn`, `WordsOf`, `Derive` and `DeriveEntry` as the contract asks; the lexical members of 4-1 for the family.
- `BundleDescribers`' arm: the family has no `explain-settings.txt`.
- A bundle's `query.sql` carries the dialect's options (0-4a).
- The vocabulary this sub-phase needs to pass its tests may be a small hand list; 4-3 replaces it.

- `src/SqlSource.Tool/Bundles/Renaming/MySql/` needs its `tools/test-scopes.txt` line.  It needs no block of its own in `.claude/skills/reviewing-test-quality/scopes.txt`: the scope `mutate Bundles/Renaming/**/*.cs` already takes an engine's renaming folder, and a second block would fail `SkillDataTests`.
- **What a capture of the family holds that the first list missed**, each measured by the second review of 2026-12-04 on real server text:
  - MySQL's `CHECK_CLAUSE` and `GENERATION_EXPRESSION` write a literal as `_utf8mb4\'x\'`, which does not lex as SQL; MariaDB's are plain SQL that holds the user's literals.  2-2 reads `CHECK_CONSTRAINTS` for MariaDB's JSON, so the clause is in a capture.
  - Error 1064's excerpt is cut at 80 characters, in the middle of an identifier or a literal.  A message is renamed as SQL Server's messages are, not lexed as SQL.
  - `COLUMN_TYPE` doubles a backslash inside an `ENUM` or `SET` label.
  - A view's definition keeps the database's name as a qualifier, and may hold hex literals (`0x61636d65`), which `SqlRenamer` refuses today.
  - The describing account's name and the client's host, in a privilege error.

**Done when.**  Unit tests rename each call record's fields; a bundle of each engine in `tests/SqlSource.Tool.Tests/Fixtures/Bundles/` replays to its entry; `docs/architecture/bundles.md` names the family where it names the others.

**Needs.**  4-1, and 2-6, 2-7, 2-8, which add the last call records.  A later sub-phase of phase 2 that adds a call adds its field rules in its own pull request.

## 4-3 The vocabularies, leak checks and database tests

**Goal.**  Each engine's vocabulary of words that are not a user's is generated from the server and checked on floor and default, and a bundle of a realistic schema leaks nothing.

- **Two vocabularies.**  Each is made from `information_schema.KEYWORDS` on its engine's floor and default images, and on MariaDB also `information_schema.SQL_FUNCTIONS`; on MySQL the function names come from where the findings say they can be read.  The builder chooses the form the others use that fits (an embedded text file written by an explicit test, as PostgreSQL's, is the default).
- `Renaming/VocabularyTests.cs` in each database project checks the vocabulary against the floor and the default server, as the other engines' do, and root `AGENTS.md` rule 5's line on "the renaming's vocabulary" gains the two engines in the place 0-7a gave the lists.
- `MySqlBundleLeaks` in `tests/SqlSource.Tool.Testing/`, one for the family, and `Renaming/` tests in each database project that describe the end-to-end `app` schema, write a bundle and search it for every name of the schema, and for the describing account's name and the client's host, which a privilege error's message carries.
- **The realistic corpus is renamed later.**  The other engines have `Renaming/RealisticRenamingTests.cs`, which renames every realistic case.  The family's corpora arrive in 5-7 and 5-8, so 5-7b and 5-8b add that test, and need this unit.
- TD-0034, the holes in redaction, gains what the family adds.

**Done when.**  The vocabulary tests pass on floor and default of both engines; the leak tests find no name; the nightly in-between MariaDB images run the vocabulary check.

**Needs.**  4-2.
