# The sidecar format

A [sidecar](README.md#sidecar) is a contract between `sqlsource describe` and the generator, two packages versioned apart, and with every committed `<file>.sql.json`.  Two files hold it:

- [`schemas/sidecar-v1.schema.json`](../../schemas/sidecar-v1.schema.json) holds its shape, and in the `description` of each key what the key's value means.  It is strict: it says what this version of the tool writes, and `SidecarSchemaTests` validates the examples of [`tests/SqlSource.Tests/Snapshot/Examples/`](../../tests/SqlSource.Tests/Snapshot/Examples) against it.
- This page holds the rules that a schema cannot say: the text's layout, what is written when, how a file is read, and which change to the format needs a new `formatVersion`.

How the code reads, writes and compares a sidecar is [snapshot](generator.md#snapshot), and how the generator checks one against its `.sql` file is [sidecars](generator.md#sidecars).

## The text

A sidecar is one JSON object in UTF-8 without a byte order mark, with line feeds, a two-space indent, one key or array element on each line, and a trailing newline.  An empty array or object is `[]` or `{}` on the line of its key.  Its values are objects, arrays, strings, signed 32-bit integers, booleans and `null`.  A string is written with `\"` and `\\`, with `\b`, `\f`, `\n`, `\r` and `\t` for those characters, and with `\u00XX`, its hex digits in upper case, for every other character below U+0020; every other character is written as it is, `/` and characters outside ASCII included.  [`SidecarJsonBuilder`](../../src/SqlSource/Snapshot/SidecarJsonBuilder.cs) writes the layout.

Keys are written in a fixed order and never sorted: the order of the examples, which `SidecarWriterTests` holds [`SidecarWriter`](../../src/SqlSource/Snapshot/SidecarWriter.cs) to, and in which the schema lists each object's properties.  The order lets a reviewer read a diff; no reader depends on it.  The entries of `queries` are in the order of their queries in the `.sql` file.

The tool compares the text it would write with the file on the disk after turning the file's `\r\n` into `\n`, so a checkout that changes line endings does not make it write the file again (`FileOutcomes`).

## What is written

`SidecarWriter` writes a key when the format's condition for it holds, whatever the model holds, and checks nothing:

- A key that every object of its kind has is always written, with `null` when it has no value.
- An entry's `describerRevision` is the revision of its engine's describer that described its query, as [the describer revision](#describer-revision) says, and is always written.  It decides, with `hash` and `database`, whether the entry is current.  It stands between `hash` and `toolVersion`, and `database` follows them: a revision of the describer changes the line of every entry of its engine, and git reports a conflict for changes to adjacent lines, so a merge of that change with a branch that changed a query is a conflict instead of an older describer's entry beside a newer one.
- An entry's `toolVersion` is the version of the tool that described its query, and the file's is the version of the tool that last wrote the file.  A run that keeps an entry leaves it with the version that described it, so a file can hold entries of older versions beside the `toolVersion` of the tool that last wrote it; a git merge can bring in an entry that another version wrote.  The entry's `toolVersion` is informational: it does not decide whether the entry is current.
- `matchesTable`, `plan`, `tableMatch` and `columns` are written exactly when `resultKind` is `rows`, and a parameter's `typeSource` exactly when its `type` is not `null`.
- A PostgreSQL type writes `length`, `precision` and `scale` only when its modifier sets them, and the `element`, `base`, `labels` or `subtype` that its `kind` needs.  A SQL Server type writes its three facets always, and `userType` for an alias or a CLR type.  A MySQL or MariaDB type, one shape for both engines, writes `name`, `dataType` and `unsigned` always, `length` and `precision` and `scale` only when its declaration gives them, `fractionalSeconds` only when above 0, and `labels` for an `enum` or a `set` whose labels the catalog gave, in this order.  `name` is the catalog's `COLUMN_TYPE` in lower case (`int unsigned`, `varchar(100)`) and `dataType` its one word (`int`, `varchar`), which is what identifies the type.
- `bindName` is written on a parameter's own type alone, since the tool sets it nowhere else.  Every PostgreSQL parameter's type has one, by the rules of [type names](postgres-describer.md#type-names).  No SQL Server type has one: the generated code binds a SQL Server parameter by its `SqlDbType` and facets, or a CLR type by its `userType`, as [query methods](generator.md#query-methods) describes, and needs no name to bind by.  A MySQL or MariaDB parameter's type is read with a `bindName` when it has one, and the tool writes none.

Some things are never written.  The SQL text is beside the sidecar, and the hash proves the two agree.  A timestamp would change the file on every run.  The C# types are the generator's to choose, and change without a database.  An entry for a query with tokens says nothing of them beyond what the hash covers, so it is the entry of a plain query.

The tool never writes a sidecar with no entry.  A run over the whole run unit that is not offline and has reported no error deletes the sidecar of a `.sql` file in which no query needs an entry, except one of a newer format or with an entry of a newer tool, which it leaves (`--overwrite-newer` deletes it), and one it cannot open, which it leaves with `SQLSRC218` (`FileOutcomes`).

## Reader rules

[`SidecarReader`](../../src/SqlSource/Snapshot/Reading/SidecarReader.cs) reads by these rules, and so accepts more than the schema: the schema says what this version of the tool writes, and the rules what a reader tolerates.  How it reads is [reading a sidecar](generator.md#reading-a-sidecar).

1. **The grammar is checked first, then `formatVersion` is read**, wherever it stands.  A text that is not one strict JSON object nested at most `SidecarTokenizer.MaxDepth` levels is malformed whatever its version.  A file of another version that passes is read as its version alone, since this reader cannot say whether such a file is well formed; only a second `formatVersion` in it is an error.
2. **An unknown key is skipped with its value**, at every level, inside a type object too.  `bindName` anywhere but on a parameter's own type is an unknown key.  This is what makes adding a key free.
3. **Key order is not significant.**  An entry's `parameters` or `columns` that comes before its `engine` is read once the entry ends.
4. **An absent key reads as `null`**, which means unknown or not applicable, and for most keys a reader never tells an absent key from a `null` one.  Three keys a reader can do without are refused as `null` all the same: `bindName`, which is a string when present, `describerRevision`, which is an integer when present and, when absent, reads as the revision that its own `toolVersion` gives (see [Describer revision](#describer-revision)), and `columns`, which is never `null` whatever the `resultKind`.  The other exceptions are the keys a reader cannot do without, which must be present and not `null`:
   - `formatVersion`, `toolVersion` and `queries` at the top;
   - `hash`, `toolVersion`, `engine`, `resultKind` and `parameters` of an entry, and `columns` when `resultKind` is `rows`;
   - `name`, `ordinal` and `nullable` of a parameter, and `ordinal`, `name`, `type` and `nullable` of a column, of which a parameter's `type` and either `nullable` may be `null`;
   - `name`, `kind`, `schema` and `internalName` of a PostgreSQL type, and the `element`, `base`, `labels` or `subtype` its `kind` needs, `null` counting as absent;
   - `name`, `maxLength`, `precision` and `scale` of a SQL Server type;
   - `name`, `dataType` and `unsigned` of a MySQL or MariaDB type, where the reader reads those engines' types, `null` counting as absent, and `name` of a type of an engine the reader does not know, or of those engines where it does not.

   A `describerRevision` below the schema's minimum of 0 is read as written and is never current, so the tool describes its query again.
5. **A malformed file** is one whose text is not one JSON object nested at most `SidecarTokenizer.MaxDepth` levels, that lacks a key of rule 4, or in which: a key the reader reads has a value of another JSON type, a number that is not a 32-bit integer included; a key the reader reads, or a query's name, is written twice in one object; an `ordinal` is not its element's index; `columns` is present when `resultKind` is `none`; or `resultKind` is neither `rows` nor `none`.  The first such error ends the read, and `SidecarErrorKind` lists them.  The generator reports the file once, `SQLSRC237`, and uses none of its entries; the rest of the project is unaffected.
6. **A value of an open list is kept as written**, for a later step to judge:
   - The types of an entry whose `engine` the reader does not know are each an `OtherEngineType`, with its `name` and, on a parameter's own type, its `bindName`.  The generator reports `SQLSRC242` at each query whose entry it is, since its engine is not the file's dialect.
   - A PostgreSQL `kind` that the reader does not know is kept.  Unless an override or the type map knows the type by its name, `PostgresTypeMap.Map` fails it as `TypeMappingKind.NotWrittenByTheTool`, and the generator reports `SQLSRC246` at the query's name, with the help to describe it again.
   - A `typeSource`, `nullableSource`, `plan` or `tableMatch` that the reader does not know is kept, since the generator never reads them.
7. **Strings are compared ordinally**, a query's name included, except where the generator or the tool matches one with a name a user writes, or with a table of its own, which ignores case:
   - a parameter's `name` against the query's parameter (`QueryTyper`), and `database` against the query's (`DatabaseName.Comparer`), since two names that differ only in case read one connection variable;
   - a column's `name` against a `-- column:` marker (`ModelReader`), its `origin` against the keys of `columnTypes` (`ColumnTypeMap`), and a type's `schema` and `internalName` against the keys of `typeOverrides` (`TypeOverrideMap`), a plain part of a key ignoring case and a part in quotes exactly, as the manual's [type overrides](../../site/reference/type-mapping.md#setting-type-overrides) and [column types](../../site/reference/model-properties.md#setting-column-types) say;
   - a PostgreSQL `internalName` of `pg_catalog` or of an extension the type map knows (`PostgresTypeMap`, `TypeKeyNames`), and a SQL Server type's base name in the type map and the binder's table (`SqlServerTypeMap`, `SqlServerParameterBinder`).
8. **Everything about a query is in its entry**, the version of the tool that described it included; only `formatVersion` and the file's `toolVersion` come from the top.

## Compatibility

`formatVersion` is the contract with every reader of a file.  The test for each change to the format is whether a reader of the previous version, following the reader rules, still gives correct code from the new file, or fails closed on exactly the part it does not know: one diagnostic that names the unknown engine, kind or value, and no code from that query, never wrong code.  If it does, the change keeps `formatVersion`; if not, it raises it.

A change keeps the version when it adds:

- a key anywhere: at the top, on an entry, a parameter, a column, an `origin`, a `matchesTable` or a type object, which an older reader skips;
- an `engine` with its own type shape, whose entries an older generator reports with `SQLSRC242`, as long as every type object has a string `name` and no column's `type` is `null`, which an older reader needs of any engine;
- a PostgreSQL `kind`, with any keys it needs, whose queries an older generator reports with `SQLSRC246`;
- a value of `typeSource`, `nullableSource`, `plan` or `tableMatch`, which no generator reads.

So does moving a key that a reader neither requires nor refuses as `null` between "written when it has a value" and "always written", since a reader reads an absent key as `null`, and spelling the informational `serverVersion` another way.

A change raises the version when it:

- removes, renames or retypes a key, or changes what it means: ordinals counted from one, `maxLength` in characters, a PostgreSQL `name` that drops its qualification, a `nullable` with a fourth state;
- changes the algorithm or the input of `hash`, [`SqlQueryHash`](../../src/SqlSource/Parsing/SqlQueryHash.cs), since an older generator would call every entry stale and a newer one would take a stale file.  Input that only a query with new syntax has, such as the lines of its `-- variable:` names, raises nothing: no other query's hash moves, and an older generator, which reads that query's parameters differently, is right to call its entry stale.  The options and the server's version of a file's dialect, written after its canonical name on the first line, raised nothing for the same reason: only a dialect that takes them has them, and no such dialect could be described before they were part of the hash;
- adds a `resultKind`, which an older reader refuses as malformed;
- adds a key that a reader cannot do without, or requires `columns` when `resultKind` is `none`;
- writes `bindName` or `columns` as `null`, leaves out a parameter's or a column's `nullable`, or gives a new engine a type object without a string `name` or a column a `null` `type`, each of which an older reader refuses as malformed;
- writes a file that is not one strict JSON object nested at most `SidecarTokenizer.MaxDepth` levels, which an older reader reports as malformed instead of as newer;
- makes `queries` anything but an object keyed by the query's name;
- changes an existing engine's type object in any of these ways.

A version is the whole file's: the tool writes only `SidecarFormat.Version`, and writes a file of a lower version again in full.

Until the first stable release, the format changes in place instead, breaking changes included, since no released tool has written a sidecar: `formatVersion` stays 1, `sidecar-v1.schema.json` is edited, and a sidecar that an earlier build wrote is read by these rules as any file is, malformed when it lacks a key a reader cannot do without.  `docs/publishing.md` takes this exception out at the first stable release.

Either kind of change changes the writer, the reader, the schema and the examples in one pull request.  A change that keeps the version edits `sidecar-v1.schema.json` in place, as long as every file an earlier tool wrote stays valid; one that would make such a file invalid, or that raises the version, is a new `-vN` schema with its own `SidecarFormat.SchemaId`, since files already written name the old URL, as `schemas/AGENTS.md` says.

## Versions

What the generator does with a file's versions, in `SidecarFileChecks`:

| The file has | The generator |
|----|----|
| this version's `formatVersion` | reads the file |
| a higher `formatVersion` | reports `SQLSRC238`, to update the package, and uses no entry of the file |
| a lower `formatVersion` | reports `SQLSRC239`, to run `describe`, and uses no entry of the file |
| no `formatVersion`, or one that is not an integer | reports the file malformed, `SQLSRC237` |
| this version's `formatVersion`, and an entry whose `describerRevision` is lower than its engine's, `DescriberRevisions.Of`, which is none for an engine without one | warns `SQLSRC240` once for the file, at the key of the first such entry, and reads the file: the entry was described as an earlier release described, which is not that the file cannot be read; a `toolVersion` that differs, with the current revision, gives no warning |

Reading several versions would be possible later, since the version is read first; nothing promises it.

What the tool does, in `RunDecisions` and `FileOutcomes`:

- An entry is current when its `hash` is the query's, its `database` is the query's ignoring case, and its own `describerRevision` is the one its engine's describer has now, `DescriberRevisions.Of` (`SidecarEntry.IsCurrentFor`); neither `toolVersion` counts.  `describe` describes every query that has no current entry, so a describer that was revised describes the queries of its engine again on the first run; `--check` describes every query.
- A file is written when every query in it that needs an entry was described in this run or has a current entry, and is otherwise left as it was, so a run never leaves an entry of an older revision beside a new one.  A file in which no entry was described, and that holds an entry for each query that needs one and for no other, is not written, so an update of the tool alone changes no sidecar.  A git merge can, and the entry keeps its version: `describe` describes its query again, and the build warns of it until then.  What a merge can still hide is an entry described again with its `hash` and `database` unchanged, which only `describe --force` does, after a schema change: the manual's [sidecars in git](../../site/reference/sidecars.md#sidecars-in-git) has the reader run `describe --force` after merging one.
- A file of a higher `formatVersion`, or one with an entry whose `describerRevision` is higher than its engine's, is a newer tool's: a run that writes reports `SQLSRC221` and leaves it as it is, and fails the selected queries of its file.  With `--overwrite-newer` the run describes again each entry of the file that is not current for this tool, a newer tool's among them, keeps the current ones, or every query of a file of a newer format, and writes the file in this tool's format, with revisions of this tool's.

## Describer revision

`describerRevision` versions what a describer writes, one integer for each engine, in [`DescriberRevisions`](../../src/SqlSource/Snapshot/DescriberRevisions.cs), each starting at 1.  An entry is current only when its revision is that of its engine now, so raising a revision makes the next `describe` describe every query of the engine again, and an entry without the key, which an earlier tool wrote, reads as the revision of its `toolVersion`: 1 when its `major.minor.patch` prefix, before any `-` or `+`, is [`DescriberRevisions.FirstRevisedRelease`](../../src/SqlSource/Snapshot/DescriberRevisions.cs) (0.2.1, the describer that revision 1 is) or later, compared part by part as numbers, and 0 when it is earlier or no such version.  Revision 0 is never current, so an entry that 0.2.0 or 0.1.0 wrote, whose describer differs, warns `SQLSRC240` and is described again; an entry with the key keeps the value as written, whatever its `toolVersion`.  The engines are numbered apart: raising one leaves the entries of the other current.

- **Raise it** when the describer starts to write something different for a query that did not change: a change to a key that `SidecarComparer.FindDifference` compares, or the generator starting to read a key it ignored before, so that an entry written without it is no longer enough.
- **Do not raise it** for a change to an informational key (`serverVersion`, provenance, `identity`, `computed`), to the generator, to the docs or to anything else the generator reads the same way from an old entry.  An old entry stays correct, and describing every query again costs every user a database run.

A revision is asked for a file: `DescriberRevisions.Of` takes the entry's engine and whether the `.sql` file the sidecar belongs to is of an engine that the switch of the unreleased engines holds, past its gate, which only a file of MySQL or MariaDB with the switch on is.  An entry named as such an engine has its revision only for a file of an engine the switch holds, either of the two, since the answer is a yes or no and `Snapshot/` names no engine of `Settings/`: a `mariadb` entry in a `mysql` file's sidecar is asked its revision, as the entry of another engine it is refused all the same.  For a file of any other engine, and for every file with the switch off, it is an engine without a revision, as it was before the engines existed, so an entry a person wrote by hand in another file's sidecar warns no `SQLSRC240`, is never a newer tool's and is never current.  The generator passes the engine of the parsed file (`SidecarFileChecks.Read`); the tool passes the engine its plan's parse gave the file, `PlannedFile.Unreleased`, when it reads the sidecar and decides what is current (`RunDecisions`, `FileOutcomes`), which is no engine for a `mysql` file with the switch off even when none of its queries needs an entry, and the gate of the entry's own dialect when it builds one (`EntryBuilder`).  MySQL's and MariaDB's revisions stay 1 until they are released.

### The guard

A describer's fixtures show what it writes, so [`DescriberRevisionGuardTests`](../../tests/SqlSource.Tool.Tests/Describing/DescriberRevisionGuardTests.cs) forces a decision on every change to them.  Beside each engine's cases, `tests/SqlSource.Tool.Tests/Fixtures/Describers/<engine>/revision.json` holds the engine's `revision` and, for each case, the `fingerprint` of its `expected.json` and a `reason`.  [`FixtureFingerprint`](../../tests/SqlSource.Tool.Testing/Fixtures/FixtureFingerprint.cs) hashes the entry with what it may differ in between describes cleared: the versions, `serverVersion`, `plan`, `tableMatch`, `typeSource`, `nullableSource`, `identity` and `computed`.  The test fails when the `revision` is not the engine's in `DescriberRevisions`, when the cases are not the fixture cases, or when a case's fingerprint is not recorded, and its message names the constant to raise.

To record a decision after a fixture changes:

- **The change shows in what a user's entry holds**: raise `DescriberRevisions.Postgres` or `DescriberRevisions.SqlServer`, set the `revision` of the engine's `revision.json` to it, and write the new `fingerprint` of each changed case.  The `reason` is new, written for this change, and says what changed.
- **It does not**: write the new `fingerprint` and a `reason` that says why no user's entry changes, such as a new case or a change of an informational key.

A new `fingerprint` never keeps the old `reason`: pasting the fingerprint under "recorded at revision 1" answers the guard and records no decision.  Write a reason for this change, or raise the revision.

**An engine that is not released** (`DarkEngines` of `tests/SqlSource.Repository`, MySQL and MariaDB until they launch) needs no decision, since no user has an entry of it to go stale.  The guard takes the engines with the switch on, and holds the revision of each such engine at 1, asked of `DescriberRevisions.Of` with the switch on, from the start.  It asks nothing else of one until its folder of fixtures exists; then its `revision.json` and its cases are held as any engine's.  A changed case gets its new `fingerprint` and nothing is raised; every case keeps the reason `recorded while dark`, and the rule above does not apply to it.  Phase 6 of the MySQL and MariaDB epic ends the exemption, and the engines launch at revision 1.

The guard sees only the fixtures, so a change that no case shows passes it.

## What `--check` compares

`--check` compares each query's described entry with its committed one, as [a describe run](tool.md#a-describe-run) describes, through [`SidecarComparer.FindDifference`](../../src/SqlSource/Snapshot/SidecarComparer.cs): `hash`, `engine`, `database`, `resultKind`, `matchesTable`, each parameter's and column's `name`, `ordinal`, `type` and `nullable`, and each column's `origin`, in that order.  A `type` is compared whole, `bindName` included, since it changes what the generated code does.  An `origin` is compared as present or `null`, then by `schema`, `table` and `column`, each exactly, since the keys of `columnTypes` are matched against it, a quoted part exactly, so a table moved to another schema that the `search_path` still finds can change a column's type.  `_WARNING`, `$schema`, `formatVersion`, `describerRevision`, `toolVersion`, the file's and each entry's, `serverVersion`, `typeSource`, `nullableSource`, `plan`, `tableMatch`, `identity` and `computed` are not compared: the versions and the server differ between a developer's machine and CI by design, and provenance, `identity` and `computed` are informational.
