-- The queries of the streaming method, claimed by StreamingQueries: every one is a many query that the header's
-- collection type gives an IAsyncEnumerable, so that the method yields each row as the reader reads it.
-- collection-type: IAsyncEnumerable

-- name: StreamAccounts
-- summary: Every account, streamed.
-- output-model: CollectedAccount
SELECT
    id,
    name
FROM dbo.accounts
ORDER BY id;

-- name: StreamAccountsBoth
-- summary: StreamAccounts under method-type=both, which gives a stream its asynchronous method alone, named with Async
-- summary: after it.
-- generator: method-type=both
-- output-model: CollectedAccount
SELECT
    id,
    name
FROM dbo.accounts
ORDER BY id;

-- name: StreamAccountsNamedFrom
-- summary: The accounts from an id on, streamed, for a method that takes parameters.
-- output-model: CollectedAccount
SELECT
    id,
    name
FROM dbo.accounts
WHERE id >= @firstId
ORDER BY id;

-- name: StreamNullAtThird
-- summary: Every account, with a NULL for the name of the third, which the marker says is never NULL.
-- column: name not null
SELECT
    id,
    CASE WHEN id = 3 THEN NULL ELSE name END AS name
FROM dbo.accounts
ORDER BY id;

-- name: StreamNullAtThirdThenFailConversion
-- summary: StreamNullAtThird, and then a conversion that fails, an error that the NULL's exception hides.
-- The iterator throws at the third row, and the reader's disposal reads the failed conversion, which with XACT_ABORT
-- off rolls back a transaction: its test pins that the loop throws the rollback after the first two rows.
-- output-model: CollectedAccount
-- column: name not null
SELECT
    id,
    CASE WHEN id = 3 THEN NULL ELSE name END AS name
FROM dbo.accounts
ORDER BY id;
SELECT CAST('x' AS int);

-- name: StreamNumbers
-- summary: The numbers from 1 to a count, for a break and a cancellation partway through many rows.
-- The cross join of six digits is a million numbers, which SQL Server must sort before it sends the first, so that it
-- is still sending when a loop stops partway and a stream that cancelled its command would show.  It runs on every
-- supported version, where GENERATE_SERIES needs 2022.
WITH digits (v) AS (SELECT v FROM (VALUES (0), (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS d(v))

SELECT n
FROM (
    SELECT d1.v + 10 * d2.v + 100 * d3.v + 1000 * d4.v + 10000 * d5.v + 100000 * d6.v + 1 AS n
    FROM digits AS d1
    CROSS JOIN digits AS d2
    CROSS JOIN digits AS d3
    CROSS JOIN digits AS d4
    CROSS JOIN digits AS d5
    CROSS JOIN digits AS d6
) AS numbers
WHERE n <= @count
ORDER BY n;

-- name: StreamFromTable
-- summary: The ids of the rows of a table that the caller names, for a method that takes a token.
SELECT id
FROM {{table:dbo.accounts}}
ORDER BY id;

-- name: StreamThenSelect
-- summary: The accounts, and then a second result set, whose rows the stream does not yield.
-- output-model: CollectedAccount
SELECT
    id,
    name
FROM dbo.accounts
ORDER BY id;
SELECT 1;

-- name: StreamThenRaise
-- summary: The accounts, a mark on the session, and then an error that the loop throws at its end or at a break.
-- output-model: CollectedAccount
-- SET CONTEXT_INFO keeps its value for the session, which a test reads from the same connection: the mark is there when
-- the batch ran as far as the THROW.
SELECT
    id,
    name
FROM dbo.accounts
ORDER BY id;
SET CONTEXT_INFO 0x02;
THROW 50000, 'after the rows', 1;

-- name: StreamThenFailConversion
-- summary: The accounts, and then a conversion that fails, an error that the loop throws after the rows.
-- StreamThenRaise with a failed conversion, error 245, in the place of the THROW: with XACT_ABORT off, as SqlClient
-- leaves it, SQL Server rolls back the transaction for this error, where it leaves it open for the THROW.
-- output-model: CollectedAccount
SELECT
    id,
    name
FROM dbo.accounts
ORDER BY id;
SELECT CAST('x' AS int);

-- name: StreamThenOverflow
-- summary: The accounts, and then a value too large for its type, an error that the loop throws after the rows.
-- StreamThenFailConversion with an overflow, error 220, in the place of the failed conversion: with XACT_ABORT off
-- SQL Server ends that statement alone and leaves the transaction open, and under XACT_ABORT ON rolls it back.
-- output-model: CollectedAccount
SELECT
    id,
    name
FROM dbo.accounts
ORDER BY id;
SELECT CAST(300 AS tinyint);

-- name: StreamFailingAtSecondThenFailConversion
-- summary: Every account with 10 divided by its id less 2, which fails at the second, and then a conversion that
-- fails.
-- ListFailingAtSecondThenFailConversion of Methods.sql, streamed: the divide by zero is the database's error, at the
-- read of the second row or at the drain of a break at the first, and the iterator reads the failed conversion after
-- it, which with XACT_ABORT off rolls back a transaction: its tests pin that the loop throws the rollback, with the
-- divide by zero inside it.
SELECT
    id,
    10 / (id - 2) AS quotient
FROM dbo.accounts
ORDER BY id;
SELECT CAST('x' AS int);

-- name: StreamThenOverflowThenFailConversion
-- summary: The accounts, then an overflow, which the loop throws after the rows, and then a conversion that fails.
-- ListThenOverflowThenFailConversion of Methods.sql, streamed: the overflow is the error that the drain after the loop
-- throws, and the failed conversion after it rolls back a transaction with XACT_ABORT off: its test pins that the loop
-- throws the rollback, with the overflow inside it.
-- output-model: CollectedAccount
SELECT
    id,
    name
FROM dbo.accounts
ORDER BY id;
SELECT CAST(300 AS tinyint);
SELECT CAST('x' AS int);

-- name: StreamNumbersThenMark
-- summary: The numbers from 1 to a count, and then a statement that marks the session once the numbers are read.
-- This is StreamNumbers with the mark after it, and the two are meant to match.
-- SET CONTEXT_INFO keeps its value for the session, which a test reads from the same connection: the mark is there only
-- when the batch ran to its end, and a command that was cancelled partway through the numbers never reaches it.
WITH digits (v) AS (SELECT v FROM (VALUES (0), (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS d(v))

SELECT n
FROM (
    SELECT d1.v + 10 * d2.v + 100 * d3.v + 1000 * d4.v + 10000 * d5.v + 100000 * d6.v + 1 AS n
    FROM digits AS d1
    CROSS JOIN digits AS d2
    CROSS JOIN digits AS d3
    CROSS JOIN digits AS d4
    CROSS JOIN digits AS d5
    CROSS JOIN digits AS d6
) AS numbers
WHERE n <= @count
ORDER BY n;
SET CONTEXT_INFO 0x01;

-- name: StreamNumbersFailingHalfway
-- summary: The numbers from 1 to a million, each with 10 divided by its distance from 500,000, which fails at that row.
-- The division is by zero at the row of 500,000, which the server sends after the rows before it, so a loop that stops
-- before that row leaves it to the rows still to come.  It is StreamNumbers' cross join of six digits, which SQL Server
-- must sort before it sends the first number, so the server is still sending when the loop stops, and it runs on every
-- supported version.  The division is by the number's place in that order, which is the number itself: SQL Server
-- would compute a division by the number before its sort, and fail before the first row is sent, while a place in the
-- order is known only after it.
WITH digits (v) AS (SELECT v FROM (VALUES (0), (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS d(v))

SELECT
    n,
    10 / (CAST(ROW_NUMBER() OVER (ORDER BY n) AS int) - 500000) AS quotient
FROM (
    SELECT d1.v + 10 * d2.v + 100 * d3.v + 1000 * d4.v + 10000 * d5.v + 100000 * d6.v + 1 AS n
    FROM digits AS d1
    CROSS JOIN digits AS d2
    CROSS JOIN digits AS d3
    CROSS JOIN digits AS d4
    CROSS JOIN digits AS d5
    CROSS JOIN digits AS d6
) AS numbers
ORDER BY n;

-- name: StreamAccountsCallerOpens
-- summary: StreamAccounts under open-connection=off.
-- generator: open-connection=off
-- output-model: CollectedAccount
SELECT
    id,
    name
FROM dbo.accounts
ORDER BY id;
