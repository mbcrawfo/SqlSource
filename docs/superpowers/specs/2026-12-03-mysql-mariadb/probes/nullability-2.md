# Nullability, set 2

The second of the two nullability probe sets of the [MySQL and MariaDB epic](../../2026-12-03-mysql-mariadb-epic-design.md), written again by 0-1c from the research's section "Outer joins and computed columns" ([the research](../../../../research/additional-databases/mysql-and-mariadb.md#outer-joins-and-computed-columns)), with the cases the review of 2026-12-04 added.  It runs on [the probe schema](schema.md); [the findings](../verified-findings.md#nullability) give what each server answered and what the outer-join gate makes of it.

**How it is read.**  As [set 1](nullability-1.md): one statement per fenced `sql` block, a `###` heading naming the probe, and a first line giving the truth of each result column.  The second line, `-- nullable:`, names the aliases on the nullable side of the outer query's own joins, for the gate's alias rule; it is empty when the outer query has no outer join.

The join condition of every outer join here never matches (`v.id = o.id + 1000`, the seed's ids being 1 to 3), so every column read from a nullable side is `NULL` on every row, and its truth is `N`.  The probe program runs each statement and confirms that a `NULL` was seen in each such column.  The truth of the other columns (the controls, and expressions that absorb a `NULL`) is written from the statement.

The eight columns are `v_c`'s ([the schema](schema.md#views)): two `NOT NULL` base columns, a literal, arithmetic, `UPPER`, `CONCAT`, `COALESCE` with a literal default and a `CASE` of literals.

## Both engines

### The eight columns on a nullable side

### view-left

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM orders o LEFT JOIN v_c v ON v.id = o.id + 1000
```

### view-right

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM v_c v RIGHT JOIN orders o ON v.id = o.id + 1000
```

### derived-left

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM orders o LEFT JOIN (SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc, COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs FROM customers) v ON v.id = o.id + 1000
```

### derived-right

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM (SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc, COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs FROM customers) v RIGHT JOIN orders o ON v.id = o.id + 1000
```

### cte-left

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
WITH v AS (SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc, COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs FROM customers) SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM orders o LEFT JOIN v ON v.id = o.id + 1000
```

### cte-right

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
WITH v AS (SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc, COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs FROM customers) SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM v RIGHT JOIN orders o ON v.id = o.id + 1000
```

### derived-nested-left

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM orders o LEFT JOIN (SELECT * FROM (SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc, COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs FROM customers) i) v ON v.id = o.id + 1000
```

### derived-nested-right

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM (SELECT * FROM (SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc, COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs FROM customers) i) v RIGHT JOIN orders o ON v.id = o.id + 1000
```

### derived-over-view-left

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM orders o LEFT JOIN (SELECT * FROM v_c) v ON v.id = o.id + 1000
```

### derived-over-view-right

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM (SELECT * FROM v_c) v RIGHT JOIN orders o ON v.id = o.id + 1000
```

### group-left

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: c2, v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM orders o LEFT JOIN (customers c2 JOIN v_c v ON v.id = c2.id) ON v.id = o.id + 1000
```

### group-right

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: c2, v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM (customers c2 JOIN v_c v ON v.id = c2.id) RIGHT JOIN orders o ON v.id = o.id + 1000
```

### More cases

### view-lj

The outer join inside the view's own definition (`v_lj`).

```sql
-- truth: id NN, lit N, ar N, ce N
-- nullable: 
SELECT id, lit, ar, ce FROM v_lj
```

### cte-lj

```sql
-- truth: id NN, lit N, ar N, ce N
-- nullable: 
WITH x AS (SELECT c.id, d.lit, d.ar, d.ce FROM customers c LEFT JOIN (SELECT id, 'k' AS lit, id + 1 AS ar, COALESCE(email, 'none') AS ce FROM customers) d ON d.id = c.id + 1000) SELECT id, lit, ar, ce FROM x
```

### derived-lj

```sql
-- truth: id NN, lit N, ar N, ce N
-- nullable: 
SELECT id, lit, ar, ce FROM (SELECT c.id, d.lit, d.ar, d.ce FROM customers c LEFT JOIN (SELECT id, 'k' AS lit, id + 1 AS ar, COALESCE(email, 'none') AS ce FROM customers) d ON d.id = c.id + 1000) x
```

### derived-over-view-lj

The view `v_lj` read inside a derived table: the text holds no outer join (the review).

```sql
-- truth: id NN, lit N, ar N, ce N
-- nullable: 
SELECT x.id, x.lit, x.ar, x.ce FROM (SELECT id, lit, ar, ce FROM v_lj) x
```

### cte-over-view-lj

```sql
-- truth: id NN, lit N, ar N, ce N
-- nullable: 
WITH x AS (SELECT id, lit, ar, ce FROM v_lj) SELECT id, lit, ar, ce FROM x
```

### view-of-view-lj

A view of the view `v_lj`.

```sql
-- truth: id NN, lit N, ar N, ce N
-- nullable: 
SELECT id, lit, ar, ce FROM v_v_lj
```

### cte-named-like-table

A CTE named like the table `customers`, whose computed columns are named like its columns.

```sql
-- truth: id NN, name N, email N
-- nullable: 
WITH customers AS (SELECT c.id, d.lit AS name, d.ce AS email FROM customers c LEFT JOIN (SELECT id, 'k' AS lit, COALESCE(email, 'none') AS ce FROM customers) d ON d.id = c.id + 1000) SELECT id, name, email FROM customers
```

### derived-named-like-table

```sql
-- truth: id NN, name N, email N
-- nullable: 
SELECT customers.id, customers.name, customers.email FROM (SELECT c.id, d.lit AS name, d.ce AS email FROM customers c LEFT JOIN (SELECT id, 'k' AS lit, COALESCE(email, 'none') AS ce FROM customers) d ON d.id = c.id + 1000) customers
```

### derived-nested-named-like-table

Two nested derived tables whose outer alias is the name of the real table `orders`, which has a column `id` of the same type.

```sql
-- truth: id N, name N
-- nullable: orders
SELECT orders.id, orders.name FROM customers c LEFT JOIN (SELECT * FROM (SELECT id, name FROM customers) i) orders ON orders.id = c.id + 1000
```

### group-base-left

Base tables, with no view or derived table, inner-joined inside a parenthesised group on the nullable side.

```sql
-- truth: id N, name N, total N
-- nullable: c2, o2
SELECT c2.id, c2.name, o2.total FROM orders o LEFT JOIN (customers c2 JOIN orders o2 ON o2.customer_id = c2.id) ON c2.id = o.id + 1000
```

### group-base-right

```sql
-- truth: id N, name N, total N
-- nullable: c2, o2
SELECT c2.id, c2.name, o2.total FROM (customers c2 JOIN orders o2 ON o2.customer_id = c2.id) RIGHT JOIN orders o ON c2.id = o.id + 1000
```

### group-view-named-like-table

The view `v_c` under the alias `orders`, the name of a real table with a column `id` of the same type, inside a parenthesised group (the review of 0-1c's pull request).

```sql
-- truth: id N, lit N
-- nullable: c2, orders
SELECT orders.id, orders.lit FROM customers c LEFT JOIN (customers c2 JOIN v_c orders ON orders.id = c2.id) ON orders.id = c.id + 1000
```

### group-derived-left

```sql
-- truth: id N, did N, lit N
-- nullable: c2, d
SELECT c2.id, d.id AS did, d.lit FROM orders o LEFT JOIN (customers c2 JOIN (SELECT id, 'k' AS lit FROM customers) d ON d.id = c2.id) ON c2.id = o.id + 1000
```

### nested-join-base-left

A base table on the nullable side of an outer join that is itself on the nullable side of another.

```sql
-- truth: id N, total N
-- nullable: c2, o2
SELECT c2.id, o2.total FROM orders o LEFT JOIN (customers c2 LEFT JOIN orders o2 ON o2.customer_id = c2.id) ON c2.id = o.id + 1000
```

### outer-select-nullable

Expressions of the outer `SELECT` over the nullable side.

```sql
-- truth: a N, b N, c N
-- nullable: v
SELECT CONCAT(v.lit, 'z') AS a, v.ar * 2 AS b, v.cs AS c FROM orders o LEFT JOIN v_c v ON v.id = o.id + 1000
```

### outer-select-absorbing

```sql
-- truth: a NN, b NN, c NN
-- nullable: v
SELECT COALESCE(v.lit, 'z') AS a, v.lit IS NULL AS b, IFNULL(v.ce, 'q') AS c FROM orders o LEFT JOIN v_c v ON v.id = o.id + 1000
```

### Controls: the nullable side materialised

### view-temptable-left

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM orders o LEFT JOIN v_c_tt v ON v.id = o.id + 1000
```

### derived-grouped-left

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM orders o LEFT JOIN (SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc, COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs FROM customers GROUP BY id, name, email) v ON v.id = o.id + 1000
```

### derived-union-left

```sql
-- truth: id N, name N, lit N, ar N, up N, cc N, ce N, cs N
-- nullable: v
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM orders o LEFT JOIN (SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc, COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs FROM customers UNION ALL SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc, COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs FROM customers WHERE 1 = 0) v ON v.id = o.id + 1000
```

### Controls: no outer join on the view's side

### view-inner

```sql
-- truth: id NN, name NN, lit NN, ar NN, up NN, cc NN, ce NN, cs NN
-- nullable: 
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM orders o JOIN v_c v ON v.id = o.customer_id
```

### view-preserved

```sql
-- truth: id NN, name NN, lit NN, ar NN, up NN, cc NN, ce NN, cs NN
-- nullable: o
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM v_c v LEFT JOIN orders o ON o.customer_id = v.id
```

### derived-preserved

```sql
-- truth: id NN, name NN, lit NN, ar NN, up NN, cc NN, ce NN, cs NN
-- nullable: o
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs FROM (SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc, COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs FROM customers) v LEFT JOIN orders o ON o.customer_id = v.id
```
