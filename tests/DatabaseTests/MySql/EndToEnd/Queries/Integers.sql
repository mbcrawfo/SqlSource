-- The queries of the integer types, claimed by IntegerQueries.
-- tests/DatabaseTests/MariaDb/EndToEnd/Queries/Integers.sql holds the same text.

-- name: ListIntegerValues
-- summary: Each integer type, signed and unsigned, at its largest value, and a row of nulls.
SELECT
    id,
    tinyint_value,
    tinyint_unsigned,
    smallint_value,
    smallint_unsigned,
    mediumint_value,
    mediumint_unsigned,
    int_value,
    int_unsigned,
    bigint_value,
    bigint_unsigned
FROM integer_values
ORDER BY id;
