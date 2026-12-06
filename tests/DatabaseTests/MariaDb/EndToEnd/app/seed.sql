-- The rows of the end-to-end database "app" of MariaDB, run after schema.sql, as one command, with no DELIMITER.
-- tests/DatabaseTests/MySql/EndToEnd/app/seed.sql holds the same text.

-- Three accounts; the third has no email and no notes.
INSERT INTO accounts (id, name, email, code, notes) VALUES
(1, 'alice', 'alice@example.com', 'ALICE001', 'The first account.'),
(2, 'bob', 'bob@example.com', 'BOB00002', 'The second account.'),
(3, 'carol', NULL, 'CAROL003', NULL);

-- Row 1 holds the largest value of each type, row 2 NULL in every column but id.
INSERT INTO integer_values (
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
) VALUES
(
    1,
    127,
    255,
    32767,
    65535,
    8388607,
    16777215,
    2147483647,
    4294967295,
    9223372036854775807,
    18446744073709551615
),
(2, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL);
