-- The schema every fixture case of the describer of MySQL and MariaDB is recorded against, and every container test of
-- tests/DatabaseTests/MySql and tests/DatabaseTests/MariaDb runs against: each project creates the database fixtures
-- and runs this file on it whole, as one command of MySqlConnector, so it holds statements that each end in a
-- semicolon and no DELIMITER.  mysql/ and mariadb/ hold the same text, which runs on every pinned image of both.
-- A change here can change what the describer answers: change both files, and record every case of both engines
-- again with tools/record-fixtures.sh mysql and tools/record-fixtures.sh mariadb.

-- An AUTO_INCREMENT key, a VARCHAR not null and one nullable, a CHAR and a nullable TEXT.
CREATE TABLE accounts (
    id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(100) NOT NULL,
    nickname VARCHAR(50) NULL,
    country CHAR(2) NOT NULL,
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

-- The canary of the tests that prove a text runs nothing: a statement that drops it fails them.
CREATE TABLE victim (id INT NOT NULL PRIMARY KEY);
