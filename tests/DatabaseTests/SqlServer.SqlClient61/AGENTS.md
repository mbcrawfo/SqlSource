# AGENTS.md - tests/DatabaseTests/SqlServer.SqlClient61

- **This project holds the read of `all_types` and `new_types` through Dapper, and their write and read through the methods, the write and read of `noda_values` through the methods and NodaTime 3.1.9, of `json_values` and `json_columns` through the methods, the write and read of `spatial_values` through the methods and NetTopologySuite 2.5.0, a streaming method's read and early `break`, the list parameters, a collection method's failed item, asynchronous and synchronous, and each shape's synchronous method, on Microsoft.Data.SqlClient 6.1, and nothing else.**
- **`NodaTimeQueryTests` holds a copy of the rows and tests of the end-to-end project's `EndToEnd/NodaTime/NodaTimeQueryTests.cs`, and `NetTopologySuiteQueryTests` of `EndToEnd/NetTopologySuite/`'s**, since a test project compiles no `.cs` file of another: a change to one changes the other.
- **`ListQueryTests` is a copy of the end-to-end project's `EndToEnd/ListQueryTests.cs`**, on `AppContainer`: a change to one changes the other.
- **`StreamingQueryTests`' `StreamNumbersThenMark_BreakPartway_RunsTheStatementAfterTheNumbers` is a copy of the end-to-end project's in `EndToEnd/StreamingBatchTests.cs`, and its accounts of `EndToEnd/StreamingRows.cs`'s**, on SqlClient 6.1 and this project's types, with the SQL of the harness's `StreamingBreaks` and `SessionMarkTexts`: a change to one changes the other.
- **`EndToEndSources.RolledBackAsync` is a copy of the end-to-end project's**, which the copied tests call by the same name: a change to one changes the other.
- **It references neither Microsoft.SqlServer.Types nor anything that brings it**, so that the spatial read and write run as they do in a project without it.
- **`JsonQueryTests` and `Types/` are copies of the end-to-end project's `EndToEnd/Json/JsonQueryTests.cs` and `EndToEnd/Json/Types/`**, in this project's namespaces, since a test project compiles no `.cs` file of another: a change to one changes the other.
- **It links its queries and their sidecars from the end-to-end project's folders, as `SqlServer.SqlClient61.csproj` lists them, and commits none of its own, nor a `sqlsource.json`.**  The linked files take the settings of their own folder, the end-to-end project's, so a setting changed there changes this project's models and methods.
- **It claims each linked file once, and Dapper reads by the constants of the `ForDapper` copies of `AllTypes.sql` and `NewTypes.sql`.**
- **A type that a query of those files names by a type override is in `tests/DatabaseTests/TestHarness`**, as `Level` is.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.
