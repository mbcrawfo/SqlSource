# AGENTS.md - tests/DatabaseTests/Postgres.Npgsql8

- **This project holds only the tests that [its section of the README](../README.md#the-npgsql-8-project) lists, and nothing else.**
- **`NodaTimeQueryTests` holds a copy of the rows of the end-to-end project's `EndToEnd/NodaTime/NodaTimeQueryTests.cs`**, since the harness references no NodaTime: a change to one changes the other.
- **`NetTopologySuiteQueryTests` holds a copy of the rows and tests of `EndToEnd/NetTopologySuite/NetTopologySuiteQueryTests.cs`**, for the same reason.
- **`JsonQueryTests` and `Types/` are copies of the end-to-end project's `EndToEnd/Json/JsonQueryTests.cs` and `EndToEnd/Json/Types/`**, in this project's namespaces, since a test project compiles no other project's `.cs`: a change to one changes the other.
- **`ListQueryTests` is a copy of the end-to-end project's `EndToEnd/ListQueryTests.cs`**, on `AppContainer`: a change to one changes the other.
- **`StreamingQueryTests`' break in a transaction, with its accounts, and `SynchronousQueryTests`' `UpdatedInThisTransaction` are copies of the end-to-end project's in `EndToEnd/StreamingQueryTests.cs`, `EndToEnd/SeedRows.cs` and `EndToEnd/SynchronousMethodTests.cs`**, on Npgsql 8 and this project's types, with the SQL of the harness's `StreamingBreaks` and `XminCheck`: a change to one changes the other.
- **`AllTypesQueryTests`' `Int4Array_EachKindOfSequence_RoundTrips`, `Int4Array_LazySequence_IsEnumeratedOnce`, `TextArray_HashSet_RoundTrips` and `InsertWith` are copies of the end-to-end project's in `EndToEnd/AllTypesQueryTests.cs`**, with the harness's `Int4Sequences`: a change to one changes the other.
- **It links its queries and their sidecars from `EndToEnd/` of `tests/DatabaseTests/Postgres`, each named in `Postgres.Npgsql8.csproj`, and commits none of its own, nor a `sqlsource.json`.**  The linked files take the settings of their own folder, the end-to-end project's, so a setting changed there changes this project's models and methods.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.
