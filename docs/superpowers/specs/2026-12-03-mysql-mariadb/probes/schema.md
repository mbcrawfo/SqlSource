# The probe schema

The schema and seed that 0-1a, 0-1b and 0-1c of the [MySQL and MariaDB epic](../../2026-12-03-mysql-mariadb-epic-design.md) run their probes on, written again from what [the research](../../../../research/additional-databases/mysql-and-mariadb.md) names.  The [findings](../verified-findings.md) say what was measured on it.

It is Markdown and not a `.sql` file because `tools/sqlfluff.sh` lints every `.sql` file of the repository and the templater's corpus holds a case at each one's path, and these are not SqlSource query files.  A unit that makes a test of a probe copies its statements into its own test project.

**How it is read.**  Each fenced `sql` block is one statement, sent as it stands, so a routine's body may hold `;`.  The blocks run in the order of this page, in a database named `spike`, as `root`.  The blocks under "Both engines" run on every server; those under "MariaDB only" or "MySQL only" run only on that engine, and those under the last heading only on the versions it names.

## Both engines

### Setup

MySQL's images run with binary logging on, and a stored function that is neither `DETERMINISTIC` nor `READS SQL DATA` is refused while it is (error 1418).  The findings' setup item measures what each image needs; this is what the probes ran.  MariaDB's images log no binary, and accept it as a no-op.

```sql
SET GLOBAL log_bin_trust_function_creators = 1
```

### Tables

`customers` holds a column of every type of the research's column-type table: 36 columns.

```sql
CREATE TABLE customers (
    id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(100) NOT NULL,
    email VARCHAR(100) NULL,
    status ENUM('new', 'active', 'closed') NOT NULL DEFAULT 'new',
    tags SET('a', 'b', 'c') NULL,
    active TINYINT(1) NOT NULL DEFAULT 1,
    flag BOOL NULL,
    tiny TINYINT NULL,
    utiny TINYINT UNSIGNED NULL,
    small SMALLINT NULL,
    usmall SMALLINT UNSIGNED NULL,
    medium MEDIUMINT NULL,
    umedium MEDIUMINT UNSIGNED NULL,
    score INT UNSIGNED NULL,
    sbig BIGINT NULL,
    big BIGINT UNSIGNED NULL,
    bits BIT(8) NULL,
    bit1 BIT(1) NULL,
    price DECIMAL(10, 2) NOT NULL DEFAULT 0,
    wide DECIMAL(65, 30) NULL,
    f FLOAT NULL,
    d DOUBLE NULL,
    born DATE NULL,
    t TIME(3) NULL,
    created DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    ts TIMESTAMP(3) NULL,
    yr YEAR NULL,
    code CHAR(3) NULL,
    note TEXT NULL,
    g CHAR(36) NULL,
    bin BINARY(16) NULL,
    vbin VARBINARY(64) NULL,
    data BLOB NULL,
    doc JSON NULL,
    geo GEOMETRY NULL,
    pt POINT NULL
)
```

```sql
CREATE TABLE orders (
    id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    customer_id INT NOT NULL,
    total DECIMAL(10, 2) NOT NULL,
    note VARCHAR(200) NULL,
    owner VARCHAR(100) NULL,
    CONSTRAINT fk_orders_customer FOREIGN KEY (customer_id) REFERENCES customers (id)
)
```

```sql
CREATE TABLE canary (id INT NULL)
```

```sql
CREATE TABLE side_log (
    id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    src VARCHAR(50) NOT NULL,
    at DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6)
)
```

### Views

```sql
CREATE VIEW v_customers AS SELECT id, name, email FROM customers
```

```sql
CREATE VIEW v_cust_orders AS
SELECT c.id, c.name, o.total
FROM customers c LEFT JOIN orders o ON o.customer_id = c.id
```

```sql
CREATE VIEW v_c AS
SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc,
       COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs
FROM customers
```

```sql
CREATE VIEW v_lj AS
SELECT c.id, d.lit, d.ar, d.ce
FROM customers c
LEFT JOIN (SELECT id, 'k' AS lit, id + 1 AS ar, COALESCE(email, 'none') AS ce FROM customers) d
    ON d.id = c.id + 1000
```

`v_c_tt` is `v_c` materialised, for set 2's controls; `v_v_lj` is a view of a view; `v_rollup` holds a `ROLLUP`.  Added by 0-1c.

```sql
CREATE ALGORITHM = TEMPTABLE VIEW v_c_tt AS
SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc,
       COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs
FROM customers
```

```sql
CREATE VIEW v_v_lj AS SELECT id, lit, ar, ce FROM v_lj
```

```sql
CREATE VIEW v_rollup AS SELECT status, COUNT(*) AS n FROM customers GROUP BY status WITH ROLLUP
```

### Generated columns and a second database

Added by 0-1c: generated columns for set 1, and a table of another database for the origins.

```sql
CREATE TABLE gen (
    id INT NOT NULL PRIMARY KEY,
    a INT NOT NULL,
    g1 INT AS (NULLIF(a, 0)) VIRTUAL,
    g2 INT AS (a * 2) STORED
)
```

```sql
INSERT INTO gen (id, a) VALUES (1, 0), (2, 5)
```

```sql
CREATE DATABASE spike_other
```

```sql
CREATE TABLE spike_other.items (id INT NOT NULL PRIMARY KEY, label VARCHAR(50) NULL)
```

```sql
INSERT INTO spike_other.items (id, label) VALUES (1, 'one'), (2, NULL)
```

### Routines and the trigger

`f_side()` writes a row of `side_log`, declared `MODIFIES SQL DATA`.  `f_det_side(n)` does too, declared `DETERMINISTIC`, so that a server could fold a call with constant arguments while preparing.

```sql
CREATE FUNCTION f_side() RETURNS INT NOT DETERMINISTIC MODIFIES SQL DATA
BEGIN
    INSERT INTO side_log (src) VALUES ('f_side');
    RETURN 1;
END
```

```sql
CREATE FUNCTION f_det_side(n INT) RETURNS INT DETERMINISTIC MODIFIES SQL DATA
BEGIN
    INSERT INTO side_log (src) VALUES ('f_det_side');
    RETURN n + 1;
END
```

```sql
CREATE PROCEDURE p_side()
BEGIN
    INSERT INTO side_log (src) VALUES ('p_side');
END
```

```sql
CREATE PROCEDURE p_orders(IN cid INT)
BEGIN
    SELECT id, customer_id, total FROM orders WHERE customer_id = cid;
END
```

```sql
CREATE TRIGGER orders_after_insert AFTER INSERT ON orders FOR EACH ROW
    INSERT INTO side_log (src) VALUES ('orders_after_insert')
```

### Seed

Three customers and three orders, as the research's.

```sql
INSERT INTO customers (name, email, status, price, created) VALUES
    ('Ada', 'ada@example.com', 'active', 10.50, '2026-01-01 10:00:00'),
    ('Bo', NULL, 'new', 20.00, '2026-01-02 11:00:00'),
    ('Cy', 'cy@example.com', 'closed', 30.25, '2026-01-03 12:00:00')
```

```sql
INSERT INTO orders (customer_id, total, note, owner) VALUES
    (1, 5.00, 'first', 'ada'), (1, 7.50, NULL, 'ada'), (2, 9.99, 'third', 'bo')
```

The trigger wrote three rows of `side_log` while seeding; the probes start from an empty one.

```sql
DELETE FROM side_log
```

## MariaDB only

```sql
CREATE SEQUENCE seq1
```

The types MariaDB has and MySQL lacks (10.11 and later).

```sql
CREATE TABLE maria_types (id INT NOT NULL PRIMARY KEY, u UUID NULL, i4 INET4 NULL, i6 INET6 NULL)
```

### Spatial columns with a SRID

`customers` has spatial columns with no SRID, and 3-7 round-trips each spatial type with a non-zero one; MariaDB declares it as `REF_SYSTEM_ID=4326`, written before `NOT NULL`, and refuses MySQL's `SRID 4326` (1064).

```sql
CREATE TABLE spatial_4326 (
    id INT NOT NULL PRIMARY KEY,
    pt POINT REF_SYSTEM_ID=4326 NULL,
    ls LINESTRING REF_SYSTEM_ID=4326 NULL,
    pg POLYGON REF_SYSTEM_ID=4326 NULL,
    g GEOMETRY REF_SYSTEM_ID=4326 NULL,
    mpt MULTIPOINT REF_SYSTEM_ID=4326 NULL,
    mls MULTILINESTRING REF_SYSTEM_ID=4326 NULL,
    mpg MULTIPOLYGON REF_SYSTEM_ID=4326 NULL,
    gc GEOMETRYCOLLECTION REF_SYSTEM_ID=4326 NULL
)
```

## MySQL only

A generated column declared `NOT NULL`, which MariaDB does not accept.  Added by 0-1c.

```sql
CREATE TABLE gen_nn (id INT NOT NULL PRIMARY KEY, a INT NOT NULL, g3 INT AS (a + 1) STORED NOT NULL)
```

### Spatial columns with a SRID

The same table as MariaDB's: MySQL declares the SRID as `SRID 4326` and refuses MariaDB's `REF_SYSTEM_ID=4326` (1064).

```sql
CREATE TABLE spatial_4326 (
    id INT NOT NULL PRIMARY KEY,
    pt POINT SRID 4326 NULL,
    ls LINESTRING SRID 4326 NULL,
    pg POLYGON SRID 4326 NULL,
    g GEOMETRY SRID 4326 NULL,
    mpt MULTIPOINT SRID 4326 NULL,
    mls MULTILINESTRING SRID 4326 NULL,
    mpg MULTIPOLYGON SRID 4326 NULL,
    gc GEOMETRYCOLLECTION SRID 4326 NULL
)
```

## MySQL 9.0 and later, MariaDB 11.7 and later

`VECTOR` exists from these versions, so neither floor has it.  Added by 0-1c.

```sql
CREATE TABLE vec (id INT NOT NULL PRIMARY KEY, v VECTOR(3) NULL)
```
