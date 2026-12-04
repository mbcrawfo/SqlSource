# TD-0139: A null read as `object` or as a SqlTypes value is not refused

## Problem

A query method reads a column whose property cannot be null with `GetFieldValue<T>(i)` and no check, so that the driver's throw on a `NULL` is the check ([`RowReaderWriter`](../../src/SqlSource/Generation/Emitting/QueryMethods/RowReaderWriter.cs)).  Not every read type throws:

- Microsoft.Data.SqlClient and Npgsql both return `DBNull.Value` for a `NULL` read as `object`.  `sql_variant` maps to `object` ([`SqlServerTypeMap`](../../src/SqlSource/Generation/Types/Maps/SqlServerTypeMap.cs)), and an override can choose `object` for any column.
- Microsoft.Data.SqlClient returns the `Null` of an `INullable` type of `System.Data.SqlTypes` or `Microsoft.Data.SqlTypes`, such as `SqlInt32` or `SqlJson`, which an override can choose.

The method checks one such type alone, `SqlVector<float>` on SQL Server, from `RowReaderWriter.NullValueTypeOf`.  So a column marked never null, by a `!` alias, a `-- column:` marker or the tool, that is `NULL` at run time gives its property `DBNull.Value` or a `Null` value, and the method does not throw.

## Why it exists

The check of `SqlVector<float>` was added for the one type of the default maps known to give a null of its own; `object` and the SqlTypes were not measured.  The review of the engine-keyed rules (0-3 of the MySQL and MariaDB epic) found it, on Microsoft.Data.SqlClient 7.1.1 and Npgsql 10.0.3.  The owner chose to keep that change's generated code identical and fix the read in a pull request of its own.

## Impact

Medium.  The property breaks the promise that a column that is never null throws on a null.  Code that reads a `sql_variant` property sees `DBNull.Value` where it expects a value.  It needs a column marked never null that holds a null, read as `object` or a SqlTypes type.

## Proposed fix

Make the engine's answer a set of read types, each with its own null test: on SQL Server `SqlVector<float>` and every `INullable` type with `.IsNull`, and `object` with `is global::System.DBNull`; on PostgreSQL `object` with `is global::System.DBNull`.  `QueryMethodLocals` and `RowReaderWriter.AppendVectorChecks` write the matching check for each, and the method throws `InvalidCastException("Column '<name>' is null.")`.  Add an end-to-end test on each engine that a not-null `object` column holding `NULL` throws, and remove the limit "A column that is never null holds `DBNull` or a `Null` value" from `site/reference/query-methods.md` with its row of `site/guides/troubleshooting.md`.

## Trigger

The pull request that fixes the read, which the owner asked for beside this item.
