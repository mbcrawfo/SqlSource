-- The queries of the accounts, claimed by AccountQueries.  tests/DatabaseTests/MySql/EndToEnd/Queries/Accounts.sql
-- names the same queries and one more, so that the linked tests of tests/DatabaseTests/MySqlFamily/EndToEnd/ call both
-- projects' methods by one name.  Every parameter declares its type, since MariaDB's server types none.

-- name: ListAccounts
-- summary: Every account, a VARCHAR not null and one nullable, a CHAR and a nullable TEXT.
SELECT
    id,
    name,
    email,
    code,
    notes
FROM accounts
ORDER BY id;

-- name: GetAccount -> one
-- summary: One account, by its id.
-- param: @accountId int
SELECT
    id,
    name,
    email
FROM accounts
WHERE id = @accountId;

-- name: FindAccountsByName
-- summary: The accounts of a name.
-- param: @name varchar(100)
SELECT
    id,
    name
FROM accounts
WHERE name = @name
ORDER BY id;

-- name: TouchAccount -> none
-- summary: Writes an account's name as it is, a statement that reads no rows and leaves the seed as it was.
-- param: @accountId int
UPDATE accounts SET name = name
WHERE id = @accountId;
