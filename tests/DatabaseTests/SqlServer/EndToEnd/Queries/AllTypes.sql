-- The queries of every type of the type map that SQL Server 2017 has, claimed by AllTypesQueries.  Their rows are read
-- into the default record model, with date given back to the type map, a DateTime.  InsertAllTypes writes the columns
-- whose parameter Dapper can send exactly: not datetime2_value, which Dapper sends as a datetime, to 1/300 of a
-- second, nor rowversion_value, which the server fills.  WriteAllTypes writes every column but rowversion_value through
-- its method, which binds each parameter as its type; the queries after it bind the types whose binding has facets, in
-- a WHERE or a write.  tests/DatabaseTests/SqlServer.SqlClient61 links this file, so ListTinyintLevels names an
-- enum of tests/DatabaseTests/TestHarness, which both projects reference.

-- name: ListAllTypes
-- summary: Every row of all_types, with date given back to the type map.
-- type-override: date = default
SELECT *
FROM dbo.all_types
ORDER BY id;

-- name: ListAllTypesForDapper
-- summary: ListAllTypes again, at the output models, whose constant the Dapper tests run.
-- type-override: date = default
-- output: models
-- member-location: class
SELECT *
FROM dbo.all_types
ORDER BY id;

-- name: InsertAllTypes
-- summary: Inserts a row of all_types with a parameter for each column that Dapper can send, and returns it.
-- type-override: date = default
INSERT INTO dbo.all_types (
    id,
    bigint_value, int_value, smallint_value, tinyint_value, bit_value, decimal_value, numeric_value, money_value,
    smallmoney_value, float_value, real_value,
    date_value, datetime_value, smalldatetime_value, time_value, datetimeoffset_value,
    char_value, varchar_value, text_value, nchar_value, nvarchar_value, ntext_value, xml_value,
    binary_value, varbinary_value, image_value,
    uniqueidentifier_value, sql_variant_value, sysname_value
)
OUTPUT INSERTED.*
VALUES (
    @id,
    @bigintValue, @intValue, @smallintValue, @tinyintValue, @bitValue, @decimalValue, @numericValue, @moneyValue,
    @smallmoneyValue, @floatValue, @realValue,
    @dateValue, @datetimeValue, @smalldatetimeValue, @timeValue, @datetimeoffsetValue,
    @charValue, @varcharValue, @textValue, @ncharValue, @nvarcharValue, @ntextValue, @xmlValue,
    @binaryValue, @varbinaryValue, @imageValue,
    @uniqueidentifierValue, @sqlVariantValue, @sysnameValue
);

-- name: InsertAllTypesForDapper
-- summary: InsertAllTypes again, at the output models, whose constant the Dapper tests run.
-- type-override: date = default
-- output: models
-- member-location: class
-- input-model: InsertAllTypesArgs
INSERT INTO dbo.all_types (
    id,
    bigint_value, int_value, smallint_value, tinyint_value, bit_value, decimal_value, numeric_value, money_value,
    smallmoney_value, float_value, real_value,
    date_value, datetime_value, smalldatetime_value, time_value, datetimeoffset_value,
    char_value, varchar_value, text_value, nchar_value, nvarchar_value, ntext_value, xml_value,
    binary_value, varbinary_value, image_value,
    uniqueidentifier_value, sql_variant_value, sysname_value
)
OUTPUT INSERTED.*
VALUES (
    @id,
    @bigintValue, @intValue, @smallintValue, @tinyintValue, @bitValue, @decimalValue, @numericValue, @moneyValue,
    @smallmoneyValue, @floatValue, @realValue,
    @dateValue, @datetimeValue, @smalldatetimeValue, @timeValue, @datetimeoffsetValue,
    @charValue, @varcharValue, @textValue, @ncharValue, @nvarcharValue, @ntextValue, @xmlValue,
    @binaryValue, @varbinaryValue, @imageValue,
    @uniqueidentifierValue, @sqlVariantValue, @sysnameValue
);

-- name: WriteAllTypes -> one
-- summary: Inserts a row of all_types with a parameter for every column but the rowversion, which the server fills,
-- each of which can be null, and returns it.
-- type-override: date = default
-- param: @bigintValue null
-- param: @intValue null
-- param: @smallintValue null
-- param: @tinyintValue null
-- param: @bitValue null
-- param: @decimalValue null
-- param: @numericValue null
-- param: @moneyValue null
-- param: @smallmoneyValue null
-- param: @floatValue null
-- param: @realValue null
-- param: @dateValue null
-- param: @datetimeValue null
-- param: @datetime2Value null
-- param: @smalldatetimeValue null
-- param: @timeValue null
-- param: @datetimeoffsetValue null
-- param: @charValue null
-- param: @varcharValue null
-- param: @textValue null
-- param: @ncharValue null
-- param: @nvarcharValue null
-- param: @ntextValue null
-- param: @xmlValue null
-- param: @binaryValue null
-- param: @varbinaryValue null
-- param: @imageValue null
-- param: @uniqueidentifierValue null
-- param: @sqlVariantValue null
-- param: @sysnameValue null
INSERT INTO dbo.all_types (
    id,
    bigint_value, int_value, smallint_value, tinyint_value, bit_value, decimal_value, numeric_value, money_value,
    smallmoney_value, float_value, real_value,
    date_value, datetime_value, datetime2_value, smalldatetime_value, time_value, datetimeoffset_value,
    char_value, varchar_value, text_value, nchar_value, nvarchar_value, ntext_value, xml_value,
    binary_value, varbinary_value, image_value,
    uniqueidentifier_value, sql_variant_value, sysname_value
)
OUTPUT INSERTED.*
VALUES (
    @id,
    @bigintValue, @intValue, @smallintValue, @tinyintValue, @bitValue, @decimalValue, @numericValue, @moneyValue,
    @smallmoneyValue, @floatValue, @realValue,
    @dateValue, @datetimeValue, @datetime2Value, @smalldatetimeValue, @timeValue, @datetimeoffsetValue,
    @charValue, @varcharValue, @textValue, @ncharValue, @nvarcharValue, @ntextValue, @xmlValue,
    @binaryValue, @varbinaryValue, @imageValue,
    @uniqueidentifierValue, @sqlVariantValue, @sysnameValue
);

-- name: FindByRowversion
-- summary: The ids of the rows of a rowversion, a parameter that no insert can write.
SELECT id
FROM dbo.all_types
WHERE rowversion_value = @rowversion
ORDER BY id;

-- name: FindByDatetime2
-- summary: The ids of the rows of a datetime2(7), whose seventh digit a datetime would lose.
SELECT id
FROM dbo.all_types
WHERE datetime2_value = @value
ORDER BY id;

-- name: FindByChar
-- summary: The ids of the rows of a char(5), to which a longer value is compared whole.
SELECT id
FROM dbo.all_types
WHERE char_value = @value
ORDER BY id;

-- name: FindByDecimal
-- summary: The ids of the rows of a decimal(12,4), to whose scale a value with more is rounded.
SELECT id
FROM dbo.all_types
WHERE decimal_value = @value
ORDER BY id;

-- name: WriteDecimalsOfScale0 -> one
-- summary: Writes a value to a numeric(5,0) and one to a decimal(12,0), whose scale 0 the value is rounded to, and
-- reads them back.
DECLARE @written TABLE (numeric_value numeric(5, 0) NULL, decimal_value decimal(12, 0) NULL);
INSERT INTO @written (numeric_value, decimal_value) VALUES (@numericValue, @decimalValue);
SELECT
    numeric_value,
    decimal_value
FROM @written;

-- name: FindDecimalOfScale0
-- summary: Finds 2, -2 or 0, held in a decimal(12,0), by a value with a fraction, which is rounded to scale 0.
DECLARE @stored TABLE (value decimal(12, 0) NOT NULL);
INSERT INTO @stored (value) VALUES (2), (-2), (0);
SELECT value FROM @stored
WHERE value = @value;

-- name: WriteDatetime2Of3 -> one
-- summary: Writes a value to a datetime2(3), which the server rounds, and reads it back.
DECLARE @written TABLE (value datetime2(3) NULL);
INSERT INTO @written (value) VALUES (@value);
SELECT value FROM @written;

-- name: FindDatetime2Of3
-- summary: Finds 13:45:30.124, held in a datetime2(3), by a value that is compared with all seven of its digits.
DECLARE @stored TABLE (value datetime2(3) NOT NULL);
INSERT INTO @stored (value) VALUES ('2024-03-15T13:45:30.124');
SELECT value FROM @stored
WHERE value = @value;

-- name: ListTinyintLevels
-- summary: The tinyint values of the rows that hold a level, sent and read as a C# enum over byte.
-- type-override: tinyint = SqlSource.DatabaseTests.TestHarness.EndToEnd.Level
SELECT tinyint_value
FROM dbo.all_types
WHERE tinyint_value = @level
ORDER BY id;

-- name: GetVariant -> one
-- summary: The sql_variant of one row, which the marker says is never null, so that a NULL throws.
-- column: sql_variant_value not null
SELECT
    id,
    sql_variant_value
FROM dbo.all_types
WHERE id = @id;

-- name: GetSqlString -> one
-- summary: The nvarchar of one row, read as a SqlString, which the marker says is never null, so that a NULL throws.
-- column: nvarchar_value not null -> System.Data.SqlTypes.SqlString
SELECT
    id,
    nvarchar_value
FROM dbo.all_types
WHERE id = @id;
