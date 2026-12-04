# AGENTS.md - src/SqlSource/Generation/Types

- **A new row of `Generation/Types/Maps/PostgresTypeMap.cs` needs its name in `Settings/TypeOverrides/TypeKeyNames.cs`**, which `PostgresTypeMapTests.Keys_OfTheMap_AreTheKnownPostgresNamesOfTheSettings` holds.  A new row of `Generation/Types/Maps/SqlServerTypeMap.cs` needs its name in `TypeKeyNames.KnownSqlServerNames`, which `SqlServerTypeMapTests.Keys_OfTheMap_AreTheKnownSqlServerNamesOfTheSettings` holds.  When the map learns the types of a new Npgsql major, raise `NpgsqlProbe.NewestKnownMajor`, which decides `SQLSRC248`; for a new Microsoft.Data.SqlClient major, raise `SqlClientProbe.NewestKnownMajor`, which decides `SQLSRC268`.
- **Code that carries a level's type override carries every engine's slot**, as `MappedTypeNames` and `FileTypesInput.TypeSettingsOf` do.  See [the type override](../../../../docs/architecture/generator.md#the-type-override).

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
