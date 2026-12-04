# Nullability, set 1

The first of the two nullability probe sets of the [MySQL and MariaDB epic](../../2026-12-03-mysql-mariadb-epic-design.md), written again by 0-1c from the research's table "Probe by probe" ([the research](../../../../research/additional-databases/mysql-and-mariadb.md#column-nullability)) and its list of the rows that differed from the truth.  It runs on [the probe schema](schema.md); [the findings](../verified-findings.md#nullability) give what each server answered.

**How it is read.**  As `schema.md` is: each fenced `sql` block is one statement, and the `##` headings say which engine runs it.  A `###` heading names the probe.  The block's first line is the truth, written from the schema and the statement before the statement was run: one entry per result column, in order, `NN` when no data the schema admits can make the column `NULL` and `N` when some can.  The truth is about every database the schema admits, not about the seed's three rows.  The truth of a function is what 0-1c's attempt to make it return `NULL` found ([the findings](../verified-findings.md#functions-thought-never-null)), not what reasoning says.

## Both engines

### plain

```sql
-- truth: id NN, name NN, email N, status NN, tags N, active NN, flag N, tiny N, utiny N, small N, usmall N, medium N, umedium N, score N, sbig N, big N, bits N, bit1 N, price NN, wide N, f N, d N, born N, t N, created NN, ts N, yr N, code N, note N, g N, bin N, vbin N, data N, doc N, geo N, pt N
SELECT * FROM customers
```

### left-join

```sql
-- truth: id NN, name NN, oid N, total N, note N
SELECT c.id, c.name, o.id AS oid, o.total, o.note FROM customers c LEFT JOIN orders o ON o.customer_id = c.id
```

### right-join

```sql
-- truth: cid N, name N, id NN, total NN
SELECT c.id AS cid, c.name, o.id, o.total FROM customers c RIGHT JOIN orders o ON o.customer_id = c.id AND c.status = 'active'
```

### left-join-view

```sql
-- truth: id NN, name N, email N
SELECT o.id, v.name, v.email FROM orders o LEFT JOIN v_customers v ON v.id = o.customer_id + 1
```

### view-outer

`v_cust_orders` holds a `LEFT JOIN` in its own definition.

```sql
-- truth: id NN, name NN, total N
SELECT id, name, total FROM v_cust_orders
```

### derived-left

```sql
-- truth: id NN, total N
SELECT c.id, d.total FROM customers c LEFT JOIN (SELECT customer_id, total FROM orders) d ON d.customer_id = c.id
```

### cte-left

```sql
-- truth: id NN, total N
WITH d AS (SELECT customer_id, total FROM orders) SELECT c.id, d.total FROM customers c LEFT JOIN d ON d.customer_id = c.id
```

### left-join-where-notnull

```sql
-- truth: id NN, total NN
SELECT c.id, o.total FROM customers c LEFT JOIN orders o ON o.customer_id = c.id WHERE o.id IS NOT NULL
```

### t-left-nullreject

```sql
-- truth: id NN, total NN
SELECT c.id, o.total FROM customers c LEFT JOIN orders o ON o.customer_id = c.id WHERE o.total > 0
```

### count

```sql
-- truth: n NN, ne NN
SELECT COUNT(*) AS n, COUNT(email) AS ne FROM customers
```

### agg-nogroup

```sql
-- truth: s N, mx N, mn N, a N, gc N
SELECT SUM(price) AS s, MAX(id) AS mx, MIN(name) AS mn, AVG(price) AS a, GROUP_CONCAT(name) AS gc FROM customers
```

### agg-group

```sql
-- truth: status NN, s NN, mx NN, mn NN, a NN, gc NN
SELECT status, SUM(price) AS s, MAX(id) AS mx, MIN(name) AS mn, AVG(price) AS a, GROUP_CONCAT(name) AS gc FROM customers GROUP BY status
```

### agg-group-nullable

An aggregate over a nullable column, grouped.

```sql
-- truth: status NN, me N, se N
SELECT status, MAX(email) AS me, SUM(score) AS se FROM customers GROUP BY status
```

### coalesce

```sql
-- truth: a NN, b NN, c NN, d N, e NN
SELECT COALESCE(email, 'none') AS a, IFNULL(email, '') AS b, IF(id > 1, 'a', 'b') AS c, CASE WHEN id > 1 THEN email ELSE 'x' END AS d, CASE WHEN id > 1 THEN 'y' ELSE 'x' END AS e FROM customers
```

### nullable-functions

```sql
-- truth: a N, b N, c N, d N, e N
SELECT COALESCE(email, email) AS a, NULLIF(name, 'Ada') AS b, CASE WHEN id > 1 THEN 'x' END AS c, GREATEST(id, NULL) AS d, ELT(id, 'a', 'b') AS e FROM customers
```

### literals

```sql
-- truth: i NN, s NN, dc NN, f NN, b NN, n N, nw NN, cd NN, u NN, x NN
SELECT 1 AS i, 'k' AS s, 1.5 AS dc, 1e0 AS f, TRUE AS b, NULL AS n, NOW() AS nw, CURRENT_DATE AS cd, UUID() AS u, X'01' AS x
```

### arithmetic

```sql
-- truth: a NN, b NN, c NN, d NN, e NN
SELECT id + 1 AS a, id * price AS b, -id AS c, LENGTH(name) AS d, id - 1 AS e FROM customers
```

### division

`active` is `NOT NULL` and may be 0.

```sql
-- truth: a N, b N, c N, d NN
SELECT id / active AS a, id DIV active AS b, id % active AS c, id / 2 AS d FROM customers
```

### expr-notnull

```sql
-- truth: b NN, e NN, g NN, l NN
SELECT CONCAT(name, 'x') AS b, UPPER(name) AS e, CAST(id AS CHAR) AS g, LOWER(name) AS l FROM customers
```

### cast-conv

```sql
-- truth: c NN
SELECT CONVERT(name, CHAR(5)) AS c FROM customers
```

### union

```sql
-- truth: id NN, email N
SELECT id, email FROM customers UNION SELECT id, note FROM orders
```

### union-all

```sql
-- truth: id NN, name N
SELECT id, name FROM customers UNION ALL SELECT id, note FROM orders
```

### intersect

```sql
-- truth: id NN, name NN
SELECT id, name FROM customers INTERSECT SELECT customer_id, owner FROM orders
```

### scalar-subquery

```sql
-- truth: n NN, m N, e NN
SELECT (SELECT COUNT(*) FROM orders o WHERE o.customer_id = c.id) AS n, (SELECT MAX(total) FROM orders o WHERE o.customer_id = c.id) AS m, EXISTS (SELECT 1 FROM orders o WHERE o.customer_id = c.id) AS e FROM customers c
```

### derived

```sql
-- truth: id NN, email N
SELECT x.id, x.email FROM (SELECT id, email FROM customers) x
```

### cte

```sql
-- truth: id NN, name NN, email N
WITH c AS (SELECT id, name, email FROM customers) SELECT id, name, email FROM c
```

### view

```sql
-- truth: id NN, name NN, email N
SELECT id, name, email FROM v_customers
```

### cte-recursive

```sql
-- truth: n NN
WITH RECURSIVE r (n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM r WHERE n < 5) SELECT n FROM r
```

### window

```sql
-- truth: id NN, rn NN, rk NN, cnt NN
SELECT id, ROW_NUMBER() OVER (ORDER BY id) AS rn, RANK() OVER (ORDER BY id) AS rk, COUNT(*) OVER () AS cnt FROM customers
```

### window-aggregate

The default frame holds the current row.

```sql
-- truth: s NN, fv NN
SELECT SUM(price) OVER (ORDER BY id) AS s, FIRST_VALUE(name) OVER (ORDER BY id) AS fv FROM customers
```

### window-offset

```sql
-- truth: lg N, ld N, nv N
SELECT LAG(id) OVER (ORDER BY id) AS lg, LEAD(id) OVER (ORDER BY id) AS ld, NTH_VALUE(id, 2) OVER (ORDER BY id) AS nv FROM customers
```

### generated

```sql
-- truth: id NN, a NN, g1 N, g2 NN
SELECT id, a, g1, g2 FROM gen
```

### rollup

```sql
-- truth: status N, n NN
SELECT status, COUNT(*) AS n FROM customers GROUP BY status WITH ROLLUP
```

### t-rollup-2

```sql
-- truth: status N, name N, n NN, s NN
SELECT status, name, COUNT(*) AS n, SUM(price) AS s FROM customers GROUP BY status, name WITH ROLLUP
```

### rollup-expression

```sql
-- truth: un N, n NN
SELECT UPPER(name) AS un, COUNT(*) AS n FROM customers GROUP BY UPPER(name) WITH ROLLUP
```

### json-table

```sql
-- truth: v N
SELECT j.v FROM JSON_TABLE('[1, 2]', '$[*]' COLUMNS (v INT PATH '$')) j
```

### json

```sql
-- truth: jo NN, ja NN
SELECT JSON_OBJECT('a', id) AS jo, JSON_ARRAY(id) AS ja FROM customers
```

## MariaDB only

### cast-date

A zero `DATETIME` casts to a zero `DATE` on MariaDB.

```sql
-- truth: d NN
SELECT CAST(created AS DATE) AS d FROM customers
```

### seq-nextval

```sql
-- truth: n NN
SELECT NEXT VALUE FOR seq1 AS n
```

## MySQL only

### cast-date

A zero `DATETIME` casts to `NULL` on MySQL 9.7, though not on 8.4: the truth is the engine's worst.

```sql
-- truth: d N
SELECT CAST(created AS DATE) AS d FROM customers
```

### left-join-lateral

```sql
-- truth: id NN, total N
SELECT c.id, l.total FROM customers c LEFT JOIN LATERAL (SELECT o.total FROM orders o WHERE o.customer_id = c.id LIMIT 1) l ON TRUE
```

### t-rollup-mysql-grouping

```sql
-- truth: status N, g NN, n NN
SELECT status, GROUPING(status) AS g, COUNT(*) AS n FROM customers GROUP BY status WITH ROLLUP
```

### generated-not-null

```sql
-- truth: id NN, a NN, g3 NN
SELECT id, a, g3 FROM gen_nn
```
