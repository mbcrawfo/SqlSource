-- name: GetAccountIntegers
SELECT
    a.id, a.name, a.nickname, a.country, a.notes,
    i.tinyint_value, i.tinyint_unsigned, i.smallint_value, i.smallint_unsigned, i.mediumint_value,
    i.mediumint_unsigned, i.int_value, i.int_unsigned, i.bigint_value, i.bigint_unsigned
FROM accounts AS a
INNER JOIN integer_values AS i ON i.id = a.id;
