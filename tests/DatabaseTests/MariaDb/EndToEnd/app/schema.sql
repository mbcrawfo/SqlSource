-- The schema of the end-to-end database "app" of MariaDB, which MariaDbDatabases builds and
-- tools/describe-end-to-end.sh builds through the image's client before it describes EndToEnd/Queries.  The harness
-- runs this file whole, as one command of MySqlConnector, and the script pipes it into the client, so it uses no
-- DELIMITER, which is the client's alone.  tests/DatabaseTests/MySql/EndToEnd/app/schema.sql holds the same text.

-- An AUTO_INCREMENT key, a VARCHAR not null and one nullable, a CHAR and a nullable TEXT.
CREATE TABLE accounts (
    id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(100) NOT NULL,
    email VARCHAR(320) NULL,
    code CHAR(8) NOT NULL,
    notes TEXT NULL
);

-- A nullable column of each of the five integer types, signed and unsigned.
CREATE TABLE integer_values (
    id INT NOT NULL PRIMARY KEY,
    tinyint_value TINYINT NULL,
    tinyint_unsigned TINYINT UNSIGNED NULL,
    smallint_value SMALLINT NULL,
    smallint_unsigned SMALLINT UNSIGNED NULL,
    mediumint_value MEDIUMINT NULL,
    mediumint_unsigned MEDIUMINT UNSIGNED NULL,
    int_value INT NULL,
    int_unsigned INT UNSIGNED NULL,
    bigint_value BIGINT NULL,
    bigint_unsigned BIGINT UNSIGNED NULL
);
