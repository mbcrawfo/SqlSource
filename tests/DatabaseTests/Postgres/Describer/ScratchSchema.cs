using System;
using Npgsql;
using SqlSource.Tool.Testing;

namespace SqlSource.DatabaseTests.Postgres.Describer;

// Every object that a test of the UsesPostgres collection leaves on its one server beyond the fixture has its text here
// alone, made by SQL that can be run again, and is never dropped beyond what its own text replaces: the container is
// thrown away, and the fixtures are recorded in one of their own.  So a class that runs it first makes the same object
// as any other would.  An object that changes what another test sees while it exists, public."numeric", the schema
// "user", the schema shadow of ShadowCount, ShadowOperators and ShadowPrefixOperators, the aggregate
// pg_catalog.count(text) of CatalogCount, the operator pg_catalog.* of CatalogOperator, the schema zz of
// OperatorsAfterTheCatalog, the schema shadowing_operators of ShadowingOperators, the schema shadowing_equals of
// ShadowingEquals and the schema null_equals of NullEquals, is made by its test and dropped in a finally, and so are
// the schemas pruning, scan_columns and written of Pruning, ScanColumns and Written, describer_canary, command_widgets,
// the schemas command_old and command_new, error_path_widgets, session_gone, transaction_kept, walk_old_view and
// public.td_ordered.
internal static class ScratchSchema
{
    /// <summary>
    /// A table partitioned by <c>kind</c> into <c>scratch_parts_1</c> and <c>scratch_parts_2</c>, of which
    /// <c>note</c> is the one column that may be <c>NULL</c>.  It is empty: a test that needs rows inserts them in a
    /// transaction it rolls back.
    /// </summary>
    public const string Partitioned = """
        CREATE TABLE IF NOT EXISTS scratch_parts (id integer NOT NULL, kind integer NOT NULL, note text)
            PARTITION BY LIST (kind);
        CREATE TABLE IF NOT EXISTS scratch_parts_1 PARTITION OF scratch_parts FOR VALUES IN (1);
        CREATE TABLE IF NOT EXISTS scratch_parts_2 PARTITION OF scratch_parts FOR VALUES IN (2);
        """;

    /// <summary>
    /// The schema <c>pruning</c>: a table <c>p</c> partitioned by <c>k</c>, whose <c>n</c> may be <c>NULL</c> but in
    /// the partition <c>p_kept</c> of <c>k = 1</c>, which makes it <c>NOT NULL</c>, and holds a <c>NULL</c> in the
    /// partition <c>p_open</c> of <c>k = 2</c>; and a table <c>t</c> to join it with.
    /// </summary>
    public const string Pruning = """
        DROP SCHEMA IF EXISTS pruning CASCADE;
        CREATE SCHEMA pruning;
        CREATE TABLE pruning.p (id integer NOT NULL, k integer NOT NULL, n integer) PARTITION BY LIST (k);
        CREATE TABLE pruning.p_kept PARTITION OF pruning.p (n NOT NULL) FOR VALUES IN (1);
        CREATE TABLE pruning.p_open PARTITION OF pruning.p FOR VALUES IN (2);
        INSERT INTO pruning.p VALUES (1, 1, 10), (2, 2, NULL);
        CREATE TABLE pruning.t (id integer NOT NULL);
        INSERT INTO pruning.t VALUES (1), (2), (3);
        """;

    /// <summary>
    /// On <see cref="Pruning" />, a <c>CHECK</c> of <c>p_open</c> that matches its bound, as the PostgreSQL manual
    /// advises before <c>ATTACH PARTITION</c>: constraint exclusion reads it whether partition pruning is on or off.
    /// </summary>
    public const string PruningChecked = "ALTER TABLE pruning.p_open ADD CONSTRAINT p_open_k CHECK (k = 2)";

    /// <summary>Drops <see cref="Pruning" />.</summary>
    public const string DropPruning = "DROP SCHEMA IF EXISTS pruning CASCADE";

    /// <summary>
    /// The schema <c>hiding_types</c>, of domains over <c>integer</c> or <c>text</c> named like the built-in types
    /// <c>text</c>, <c>jsonb</c>, <c>json</c>, <c>uuid</c>, <c>bpchar</c>, <c>"char"</c>, <c>"bit"</c>, <c>oid</c> and
    /// <c>int4</c>.  On <see cref="HidingTypesPath" /> each hides the built-in type of its name; on any path that puts
    /// <c>pg_catalog</c> first, or does not name the schema, it changes nothing.  CREATE DOMAIN has no IF NOT EXISTS,
    /// so the text makes the schema again.
    /// </summary>
    public const string HidingTypes = """
        DROP SCHEMA IF EXISTS hiding_types CASCADE;
        CREATE SCHEMA hiding_types;
        CREATE DOMAIN hiding_types.text AS integer;
        CREATE DOMAIN hiding_types.jsonb AS integer;
        CREATE DOMAIN hiding_types.json AS integer;
        CREATE DOMAIN hiding_types.uuid AS integer;
        CREATE DOMAIN hiding_types.bpchar AS integer;
        CREATE DOMAIN hiding_types."char" AS integer;
        CREATE DOMAIN hiding_types."bit" AS integer;
        CREATE DOMAIN hiding_types.oid AS pg_catalog.text;
        CREATE DOMAIN hiding_types.int4 AS pg_catalog.text;
        """;

    /// <summary>The part of a connection string that puts <see cref="HidingTypes" /> first.</summary>
    public const string HidingTypesPath = "Search Path=hiding_types,pg_catalog";

    /// <summary>
    /// Aggregates <c>shadow.count(*)</c> and <c>shadow.count(integer)</c> that always return <c>NULL</c>.  On a path
    /// that names <c>shadow</c> before <c>pg_catalog</c> the plan prints the first as <c>count(*)</c>; on any path that
    /// names <c>shadow</c>, the second beats <c>pg_catalog.count("any")</c> for an integer by its exact type and prints
    /// as <c>count(id)</c>.
    /// </summary>
    public const string ShadowCount = """
        CREATE SCHEMA IF NOT EXISTS shadow;
        CREATE OR REPLACE FUNCTION shadow.nulls(int8) RETURNS int8 LANGUAGE sql AS 'SELECT NULL::int8';
        CREATE OR REPLACE AGGREGATE shadow.count(*) (sfunc = shadow.nulls, stype = int8);
        CREATE OR REPLACE FUNCTION shadow.nulls(int8, integer) RETURNS int8 LANGUAGE sql AS 'SELECT NULL::int8';
        CREATE OR REPLACE AGGREGATE shadow.count(integer) (sfunc = shadow.nulls, stype = int8);
        """;

    /// <summary>
    /// An aggregate <c>shadow.max(timestamptz)</c> and an operator <c>shadow.*</c> of <c>(numeric, numeric)</c> that
    /// always return <c>NULL</c>.  On a path that names <c>shadow</c> before <c>pg_catalog</c> each is chosen over the
    /// catalog's by the same argument types, and the plan prints it bare, as the catalog's would print.  Their
    /// functions are PL/pgSQL, since the planner inlines a function of SQL and the plan would then show the constant.
    /// </summary>
    public const string ShadowOperators = """
        CREATE SCHEMA IF NOT EXISTS shadow;
        CREATE OR REPLACE FUNCTION shadow.null_timestamptz(timestamptz, timestamptz) RETURNS timestamptz
            LANGUAGE plpgsql AS 'BEGIN RETURN NULL; END';
        CREATE OR REPLACE AGGREGATE shadow.max(timestamptz) (sfunc = shadow.null_timestamptz, stype = timestamptz);
        CREATE OR REPLACE FUNCTION shadow.null_numeric(numeric, numeric) RETURNS numeric
            LANGUAGE plpgsql AS 'BEGIN RETURN NULL; END';
        DROP OPERATOR IF EXISTS shadow.* (numeric, numeric);
        CREATE OPERATOR shadow.* (leftarg = numeric, rightarg = numeric, function = shadow.null_numeric);
        """;

    /// <summary>
    /// Prefix operators <c>shadow.+</c> and <c>shadow.-</c> of an <c>integer</c> that always return <c>NULL</c>.  On a
    /// path that names <c>shadow</c> first, <c>+1</c> calls the first, while the parser folds <c>-1</c> into a constant
    /// and calls neither.
    /// </summary>
    public const string ShadowPrefixOperators = """
        CREATE SCHEMA IF NOT EXISTS shadow;
        CREATE OR REPLACE FUNCTION shadow.null_integer(integer) RETURNS integer
            LANGUAGE plpgsql AS 'BEGIN RETURN NULL; END';
        DROP OPERATOR IF EXISTS shadow.+ (none, integer);
        CREATE OPERATOR shadow.+ (rightarg = integer, function = shadow.null_integer);
        DROP OPERATOR IF EXISTS shadow.- (none, integer);
        CREATE OPERATOR shadow.- (rightarg = integer, function = shadow.null_integer);
        """;

    /// <summary>
    /// Drops the schema <c>shadow</c> with what <see cref="ShadowCount" />, <see cref="ShadowOperators" /> and
    /// <see cref="ShadowPrefixOperators" /> made in it.  Every test that runs any of them runs this in a finally: while
    /// <c>shadow</c> holds a <c>count</c> or a <c>*</c>, the describer reads no <c>count(x)</c> and no range
    /// intersection of any other test.
    /// </summary>
    public const string DropShadow = "DROP SCHEMA IF EXISTS shadow CASCADE";

    /// <summary>
    /// An aggregate <c>pg_catalog.count(text)</c> that always returns <c>NULL</c>, added to <c>pg_catalog</c> itself as
    /// a superuser or an extension installed there may.  Its function is PL/pgSQL, since the planner inlines a function
    /// of SQL, and is in <c>pg_catalog</c> too.  The plan prints a call of it bare, as <c>count(...)</c>, whatever the
    /// path's order.
    /// </summary>
    public const string CatalogCount = """
        CREATE OR REPLACE FUNCTION pg_catalog.sqlsource_test_nulls(int8, text) RETURNS int8
            LANGUAGE plpgsql AS 'BEGIN RETURN NULL; END';
        CREATE OR REPLACE AGGREGATE pg_catalog.count(text) (sfunc = pg_catalog.sqlsource_test_nulls, stype = int8);
        """;

    /// <summary>
    /// Drops what <see cref="CatalogCount" /> made.  Every test that runs it runs this in a finally: while
    /// <c>pg_catalog</c> holds a <c>count</c> that is not built in, the describer reads no <c>count(x)</c> of any
    /// other test.
    /// </summary>
    public const string DropCatalogCount = """
        DROP AGGREGATE IF EXISTS pg_catalog.count(text);
        DROP FUNCTION IF EXISTS pg_catalog.sqlsource_test_nulls(int8, text);
        """;

    /// <summary>
    /// An operator <c>pg_catalog.*</c> over <c>(text, text)</c>, for which <c>pg_catalog</c> has none, that always
    /// returns <c>NULL</c>, added to <c>pg_catalog</c> itself.  Its function is PL/pgSQL and in <c>pg_catalog</c> too.
    /// </summary>
    public const string CatalogOperator = """
        CREATE OR REPLACE FUNCTION pg_catalog.sqlsource_test_null_text(text, text) RETURNS text
            LANGUAGE plpgsql AS 'BEGIN RETURN NULL; END';
        DROP OPERATOR IF EXISTS pg_catalog.* (text, text);
        CREATE OPERATOR pg_catalog.* (leftarg = text, rightarg = text, function = pg_catalog.sqlsource_test_null_text);
        """;

    /// <summary>
    /// Drops what <see cref="CatalogOperator" /> made.  Every test that runs it runs this in a finally: while
    /// <c>pg_catalog</c> holds a <c>*</c> that is not built in, the describer reads no range intersection of any other
    /// test.
    /// </summary>
    public const string DropCatalogOperator = """
        DROP OPERATOR IF EXISTS pg_catalog.* (text, text);
        DROP FUNCTION IF EXISTS pg_catalog.sqlsource_test_null_text(text, text);
        """;

    /// <summary>
    /// The schema <c>zz</c>, of an aggregate <c>zz.count(text)</c> that always returns <c>NULL</c> and of operators
    /// that always return false: <c>&lt;&gt;</c> of <c>(oid, regnamespace)</c> and <c>&gt;=</c> of
    /// <c>(oid, integer)</c>, of which <c>pg_catalog</c> has none of the exact argument types, and <c>=</c> of
    /// <c>(name, text)</c>, which <c>pg_catalog</c> has.  On <see cref="OperatorsAfterTheCatalogPath" /> a comparison
    /// of exactly the first two's types takes them, and one of <c>(name, text)</c> takes the catalog's.  CREATE
    /// OPERATOR has no OR REPLACE, so the text makes the schema again.
    /// </summary>
    public const string OperatorsAfterTheCatalog = """
        DROP SCHEMA IF EXISTS zz CASCADE;
        CREATE SCHEMA zz;
        CREATE FUNCTION zz.never(oid, regnamespace) RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR zz.<> (leftarg = oid, rightarg = regnamespace, function = zz.never);
        CREATE FUNCTION zz.never(oid, integer) RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR zz.>= (leftarg = oid, rightarg = integer, function = zz.never);
        CREATE FUNCTION zz.never(name, text) RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR zz.= (leftarg = name, rightarg = text, function = zz.never);
        CREATE FUNCTION zz.nulls(int8, text) RETURNS int8 LANGUAGE sql AS 'SELECT NULL::int8';
        CREATE AGGREGATE zz.count(text) (sfunc = zz.nulls, stype = int8);
        """;

    /// <summary>
    /// The part of a connection string that puts <see cref="OperatorsAfterTheCatalog" /> after <c>pg_catalog</c>.
    /// </summary>
    public const string OperatorsAfterTheCatalogPath = "Search Path=pg_catalog,zz,public";

    /// <summary>
    /// Drops the schema <c>zz</c> with what <see cref="OperatorsAfterTheCatalog" /> made in it.  Every test that makes
    /// the schema runs this in a finally: while <c>zz</c> holds a <c>count</c>, the describer reads no
    /// <c>count(x)</c> of any other test.
    /// </summary>
    public const string DropOperatorsAfterTheCatalog = "DROP SCHEMA IF EXISTS zz CASCADE";

    /// <summary>
    /// The schema <c>shadowing_operators</c>, of operators that always return false, on the argument types of the
    /// comparisons of the catalog calls: <c>=</c>, <c>&lt;&gt;</c> and <c>&gt;=</c> of <c>(oid, oid)</c>,
    /// <c>&lt;&gt;</c> of <c>(oid, integer)</c>, <c>=</c> of <c>(text, text)</c> and of <c>(name, text)</c>,
    /// <c>=</c> and <c>&lt;&gt;</c> of <c>("char", "char")</c>, <c>&gt;</c> of <c>(smallint, integer)</c>, <c>=</c>
    /// of <c>(smallint[], smallint[])</c> and of <c>(oid, regclass)</c>, and <c>&lt;&gt;</c> of
    /// <c>(regclass, oid)</c>.  On <see cref="ShadowingOperatorsPath" /> a comparison that the server resolves by the
    /// path takes them.  CREATE OPERATOR has no OR REPLACE, so the text makes the schema again.
    /// </summary>
    public const string ShadowingOperators = """
        DROP SCHEMA IF EXISTS shadowing_operators CASCADE;
        CREATE SCHEMA shadowing_operators;
        CREATE FUNCTION shadowing_operators.never(oid, oid) RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR shadowing_operators.= (leftarg = oid, rightarg = oid, function = shadowing_operators.never);
        CREATE OPERATOR shadowing_operators.<> (leftarg = oid, rightarg = oid, function = shadowing_operators.never);
        CREATE OPERATOR shadowing_operators.>= (leftarg = oid, rightarg = oid, function = shadowing_operators.never);
        CREATE FUNCTION shadowing_operators.never(oid, integer) RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR shadowing_operators.<> (
            leftarg = oid, rightarg = integer, function = shadowing_operators.never
        );
        CREATE FUNCTION shadowing_operators.never(text, text) RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR shadowing_operators.= (leftarg = text, rightarg = text, function = shadowing_operators.never);
        CREATE FUNCTION shadowing_operators.never(name, text) RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR shadowing_operators.= (leftarg = name, rightarg = text, function = shadowing_operators.never);
        CREATE FUNCTION shadowing_operators.never("char", "char") RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR shadowing_operators.= (
            leftarg = "char", rightarg = "char", function = shadowing_operators.never
        );
        CREATE OPERATOR shadowing_operators.<> (
            leftarg = "char", rightarg = "char", function = shadowing_operators.never
        );
        CREATE FUNCTION shadowing_operators.never(smallint, integer) RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR shadowing_operators.> (
            leftarg = smallint, rightarg = integer, function = shadowing_operators.never
        );
        CREATE FUNCTION shadowing_operators.never(smallint[], smallint[]) RETURNS boolean
            LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR shadowing_operators.= (
            leftarg = smallint[], rightarg = smallint[], function = shadowing_operators.never
        );
        CREATE FUNCTION shadowing_operators.never(oid, regclass) RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR shadowing_operators.= (
            leftarg = oid, rightarg = regclass, function = shadowing_operators.never
        );
        CREATE FUNCTION shadowing_operators.never(regclass, oid) RETURNS boolean LANGUAGE sql AS 'SELECT false';
        CREATE OPERATOR shadowing_operators.<> (
            leftarg = regclass, rightarg = oid, function = shadowing_operators.never
        );
        """;

    /// <summary>
    /// The part of a connection string that puts <see cref="ShadowingOperators" /> first.  <c>public</c> follows, so
    /// that <c>format_type</c> writes a type of <c>public</c> without its schema, as on the default path.
    /// </summary>
    public const string ShadowingOperatorsPath = "Search Path=shadowing_operators,pg_catalog,public";

    /// <summary>
    /// Drops the schema <c>shadowing_operators</c> with what <see cref="ShadowingOperators" /> made in it.  Every
    /// test that makes the schema runs this in a finally: while it holds a <c>=</c>, <c>overloads</c> answers that
    /// name for any other test.
    /// </summary>
    public const string DropShadowingOperators = "DROP SCHEMA IF EXISTS shadowing_operators CASCADE";

    /// <summary>
    /// The schema <c>scan_columns</c>: a table <c>t</c> whose first row holds <c>NULL</c> in every column that may, a
    /// partitioned table <c>p</c> of the same kind, a domain, a function <c>"grouping"</c> that returns <c>NULL</c>,
    /// and two SQL functions the planner inlines, whose result reaches its declared <c>text</c> by an assignment cast
    /// the plan does not print.  The text makes the schema again.
    /// </summary>
    public const string ScanColumns = """
        DROP SCHEMA IF EXISTS scan_columns CASCADE;
        CREATE SCHEMA scan_columns;
        CREATE DOMAIN scan_columns.mail AS text;
        CREATE TABLE scan_columns.t (
            id integer NOT NULL,
            n integer,
            label text NOT NULL,
            note text,
            day date,
            at timestamptz NOT NULL,
            amount numeric NOT NULL,
            mail scan_columns.mail,
            big bigint NOT NULL
        );
        INSERT INTO scan_columns.t VALUES
            (1, NULL, 'a', NULL, NULL, '2026-01-01', 1, NULL, 10),
            (2, 1, 'b', 'x', '2026-01-02', '2026-01-02', 2, 'm', 20);
        CREATE TABLE scan_columns.p (id integer NOT NULL, n integer) PARTITION BY RANGE (id);
        CREATE TABLE scan_columns.p_low PARTITION OF scan_columns.p FOR VALUES FROM (0) TO (100);
        CREATE TABLE scan_columns.p_high PARTITION OF scan_columns.p FOR VALUES FROM (100) TO (200);
        INSERT INTO scan_columns.p VALUES (1, NULL), (150, 1);
        CREATE FUNCTION scan_columns."grouping"(integer) RETURNS integer LANGUAGE plpgsql IMMUTABLE AS
            'BEGIN RETURN NULL; END';
        CREATE FUNCTION scan_columns.as_text() RETURNS TABLE (t text, c bigint) LANGUAGE sql STABLE AS
            'SELECT s.n, count(*) FROM scan_columns.t s GROUP BY s.n OFFSET 0';
        CREATE FUNCTION scan_columns.union_as_text() RETURNS TABLE (t text, i bigint) LANGUAGE sql STABLE AS
            'SELECT s.n, s.id::bigint FROM scan_columns.t s
            UNION ALL (SELECT s2.n, s2.id::bigint FROM scan_columns.t s2 LIMIT 5)';
        """;

    /// <summary>
    /// On <see cref="ScanColumns" />, a user's assignment cast from <c>date</c> to <c>bigint</c>, which joins two
    /// families of <c>SetOperationTypes</c>, and a function the planner inlines whose <c>d</c> is a nullable
    /// <c>date</c> through it.  The cast's function is in PL/pgSQL, which the planner does not inline, so that the plan
    /// prints the <c>date</c> alone.  Dropping the schema drops the cast with its function.
    /// </summary>
    public const string ScanColumnsCast = """
        CREATE FUNCTION scan_columns.day_number(date) RETURNS bigint LANGUAGE plpgsql IMMUTABLE AS
            'BEGIN RETURN ($1 - DATE ''2000-01-01'')::bigint; END';
        CREATE CAST (date AS bigint) WITH FUNCTION scan_columns.day_number(date) AS ASSIGNMENT;
        CREATE FUNCTION scan_columns.as_bigint() RETURNS TABLE (d bigint, c bigint) LANGUAGE sql STABLE AS
            'SELECT s.day, count(*) FROM scan_columns.t s GROUP BY s.day OFFSET 0';
        """;

    /// <summary>Drops <see cref="ScanColumns" />.</summary>
    public const string DropScanColumns = "DROP SCHEMA IF EXISTS scan_columns CASCADE";

    /// <summary>
    /// The schema <c>written</c>: tables an <c>INSERT</c> writes, each with what may change the row it returns, and
    /// views over <c>src</c>, a table whose first row holds <c>NULL</c> in <c>note</c>.  The text makes the schema
    /// again.
    /// </summary>
    public const string Written = """
        DROP SCHEMA IF EXISTS written CASCADE;
        CREATE SCHEMA written;
        CREATE TABLE written.src (id integer NOT NULL, label text NOT NULL, note text);
        INSERT INTO written.src VALUES (1, 'a', NULL), (2, 'b', 'x');
        CREATE TABLE written.t (
            id integer PRIMARY KEY,
            a text,
            b text DEFAULT 'x',
            c text DEFAULT NULL,
            g text GENERATED ALWAYS AS (NULLIF(a, 'v')) STORED
        );
        INSERT INTO written.t (id, a) VALUES (1, 'old');
        CREATE TABLE written.gone (a integer, dropped integer, b text);
        ALTER TABLE written.gone DROP COLUMN dropped;
        CREATE FUNCTION written.to_null() RETURNS trigger LANGUAGE plpgsql AS
            'BEGIN NEW.a := NULL; RETURN NEW; END';
        CREATE FUNCTION written.nothing() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN RETURN NULL; END';
        CREATE TABLE written.fired (id integer, a text);
        CREATE TRIGGER nulls BEFORE INSERT ON written.fired FOR EACH ROW EXECUTE FUNCTION written.to_null();
        CREATE TABLE written.disabled (id integer, a text);
        CREATE TRIGGER nulls BEFORE INSERT ON written.disabled FOR EACH ROW EXECUTE FUNCTION written.to_null();
        ALTER TABLE written.disabled DISABLE TRIGGER nulls;
        CREATE TABLE written.after_insert (id integer, a text);
        CREATE TRIGGER nulls AFTER INSERT ON written.after_insert FOR EACH ROW EXECUTE FUNCTION written.to_null();
        CREATE TABLE written.per_statement (id integer, a text);
        CREATE TRIGGER none BEFORE INSERT ON written.per_statement FOR EACH STATEMENT
            EXECUTE FUNCTION written.nothing();
        CREATE TABLE written.before_update (id integer, a text);
        CREATE TRIGGER nulls BEFORE UPDATE ON written.before_update FOR EACH ROW EXECUTE FUNCTION written.to_null();
        CREATE TABLE written.p (id integer NOT NULL, a text) PARTITION BY RANGE (id);
        CREATE TABLE written.p_low PARTITION OF written.p FOR VALUES FROM (0) TO (100);
        CREATE TABLE written.p_high PARTITION OF written.p FOR VALUES FROM (100) TO (200) PARTITION BY RANGE (id);
        CREATE TABLE written.p_deep PARTITION OF written.p_high FOR VALUES FROM (100) TO (200);
        CREATE TRIGGER nulls BEFORE INSERT ON written.p_deep FOR EACH ROW EXECUTE FUNCTION written.to_null();
        CREATE TABLE written.q (id integer NOT NULL, a text) PARTITION BY RANGE (id);
        CREATE TABLE written.q_low PARTITION OF written.q FOR VALUES FROM (0) TO (100);
        CREATE TABLE written.sink (id integer, a text);
        CREATE TABLE written.ruled (id integer, a text);
        CREATE RULE r AS ON INSERT TO written.ruled DO INSTEAD
            INSERT INTO written.sink VALUES (NEW.id, NULL) RETURNING sink.id, sink.a;
        CREATE TABLE written.also (id integer, a text);
        CREATE RULE r AS ON INSERT TO written.also DO ALSO INSERT INTO written.sink VALUES (NEW.id, NULL);
        CREATE VIEW written.v_plain AS
            SELECT s.id, s.label, s.note, s.id + 1 AS next FROM written.src s;
        CREATE VIEW written.v_left AS
            SELECT u.id, o.label AS other FROM written.src u LEFT JOIN written.src o ON o.id = u.id + 1;
        CREATE VIEW written.v_view AS SELECT v.id, v.other FROM written.v_left v;
        CREATE VIEW written.v_group AS
            SELECT s.label, count(*) AS c, max(s.note) AS m FROM written.src s GROUP BY s.label;
        CREATE VIEW written.v_union AS SELECT s.id FROM written.src s UNION ALL SELECT NULL::integer;
        CREATE VIEW written.v_null AS SELECT s.id, NULLIF(s.label, 'a') AS x FROM written.src s;
        CREATE MATERIALIZED VIEW written.mv AS SELECT s.id FROM written.src s;
        """;

    /// <summary>
    /// On <see cref="Written" />, a partitioned table whose plain column <c>a</c> is a partition's generated column of
    /// <c>NULL</c>.  PostgreSQL 14 and 15 attach such a partition, and 16 and later refuse it.
    /// </summary>
    public const string WrittenGeneratedPartition = """
        CREATE TABLE written.pg (id integer NOT NULL, a text, b text) PARTITION BY RANGE (id);
        CREATE TABLE written.pg_1 (id integer NOT NULL, a text GENERATED ALWAYS AS (NULL::text) STORED, b text);
        ALTER TABLE written.pg ATTACH PARTITION written.pg_1 FOR VALUES FROM (0) TO (100);
        """;

    /// <summary>Drops <see cref="Written" />.</summary>
    public const string DropWritten = "DROP SCHEMA IF EXISTS written CASCADE";

    /// <summary>
    /// The schema <c>shadowing_equals</c>, of one operator <c>=</c> on two of <paramref name="type" /> that always
    /// returns false.  On <see cref="ShadowingEqualsPath" />, Npgsql, which reads the database's types when it opens
    /// a connection by SQL that compares them with <c>=</c>, cannot read them.  CREATE OPERATOR has no OR REPLACE, so
    /// the text makes the schema again.
    /// </summary>
    public static string ShadowingEquals(string type) =>
        $"""
            DROP SCHEMA IF EXISTS shadowing_equals CASCADE;
            CREATE SCHEMA shadowing_equals;
            CREATE FUNCTION shadowing_equals.never({type}, {type}) RETURNS boolean LANGUAGE sql AS 'SELECT false';
            CREATE OPERATOR shadowing_equals.= (leftarg = {type}, rightarg = {type}, function = shadowing_equals.never);
            """;

    /// <summary>The part of a connection string that puts <see cref="ShadowingEquals" /> first.</summary>
    public const string ShadowingEqualsPath = "Search Path=shadowing_equals,pg_catalog,public";

    /// <summary>
    /// Drops the schema <c>shadowing_equals</c>.  Every test that makes it runs this in a finally: while it holds a
    /// <c>=</c>, <c>overloads</c> answers that name for any other test.
    /// </summary>
    public const string DropShadowingEquals = "DROP SCHEMA IF EXISTS shadowing_equals CASCADE";

    /// <summary>
    /// The schema <c>null_equals</c>, of a table <c>t</c> with one row of two <c>NOT NULL</c> columns and an operator
    /// <c>=(integer, text)</c> that answers <c>NULL</c>, which <c>IS DISTINCT FROM</c> over the two columns calls on
    /// <see cref="NullEqualsPath" />.
    /// </summary>
    public const string NullEquals = """
        DROP SCHEMA IF EXISTS null_equals CASCADE;
        CREATE SCHEMA null_equals;
        CREATE TABLE null_equals.t (a integer NOT NULL, b text NOT NULL);
        INSERT INTO null_equals.t VALUES (1, 'x');
        CREATE FUNCTION null_equals.eq(integer, text) RETURNS boolean LANGUAGE plpgsql
            AS $body$ BEGIN RETURN NULL; END $body$;
        CREATE OPERATOR null_equals.= (LEFTARG = integer, RIGHTARG = text, FUNCTION = null_equals.eq);
        """;

    /// <summary>
    /// The part of a connection string that finds the operator of <see cref="NullEquals" />, with <c>pg_catalog</c>
    /// first so that the describer reads the catalog's operators over the test.  <c>pg_catalog</c> holds no
    /// <c>=(integer, text)</c>, so the parser still chooses that one.
    /// </summary>
    public const string NullEqualsPath = "Search Path=pg_catalog,null_equals,public";

    /// <summary>
    /// Drops the schema <c>null_equals</c>.  Every test that makes it runs this in a finally: while it holds a
    /// <c>=</c>, <c>overloads</c> answers that name for any other test.
    /// </summary>
    public const string DropNullEquals = "DROP SCHEMA IF EXISTS null_equals CASCADE";

    /// <summary>
    /// The extension <c>postgres_fdw</c> and one loopback server, <c>scratch_loop</c>, to the container's own
    /// database at the server's port inside the container, with a user mapping for the connection's user.  Every
    /// foreign table of the tests is through it; each text that makes one starts with this.
    /// </summary>
    public static string ForeignServer(NpgsqlConnectionStringBuilder connection) =>
        $$"""
            CREATE EXTENSION IF NOT EXISTS postgres_fdw;
            CREATE SERVER IF NOT EXISTS scratch_loop FOREIGN DATA WRAPPER postgres_fdw
                OPTIONS (dbname {{Literal(connection.Database)}}, host 'localhost', port '5432');
            CREATE USER MAPPING IF NOT EXISTS FOR CURRENT_USER SERVER scratch_loop
                OPTIONS (user {{Literal(connection.Username)}}, password {{Literal(connection.Password)}});
            """;

    private static string Literal(string? value) =>
        $"'{(value ?? string.Empty).Replace("'", "''", StringComparison.Ordinal)}'";

    // Made by ColumnTests.

    /// <summary>
    /// <c>column_types</c>, a table with the modifiers the fixture schema lacks, and <c>column_empty</c>, a table with
    /// no column.  Both are empty.
    /// </summary>
    public const string ColumnTypes = """
        CREATE TABLE IF NOT EXISTS column_types (
            n0 numeric(18, 0),
            n1 numeric(5),
            n numeric,
            ts3 timestamp(3),
            tstz0 timestamptz(0),
            ttz2 timetz(2),
            t4 time(4),
            i3 interval(3),
            b3 bit(3),
            b1 bit,
            vb5 varbit(5),
            vb varbit,
            c1 char,
            bp bpchar,
            vc varchar,
            em email_t NOT NULL,
            ems email_t[],
            statuses user_status[]
        );
        CREATE TABLE IF NOT EXISTS column_empty ();
        """;

    /// <summary>
    /// <c>column_not_valid</c>, whose <c>id</c> has a NOT NULL constraint that is NOT VALID, which sets
    /// <c>attnotnull</c> while rows that were there before may hold <c>NULL</c>.  Only PostgreSQL 18 has one, so a
    /// test runs this only after it skips below 18.
    /// </summary>
    public const string NotValid = """
        CREATE TABLE IF NOT EXISTS column_not_valid (id int, name text NOT NULL);
        DO $$
        BEGIN
            ALTER TABLE column_not_valid ADD CONSTRAINT column_not_valid_id NOT NULL id NOT VALID;
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $$;
        """;

    /// <summary>
    /// A legacy inheritance parent <c>inh_parent</c>, whose columns are NOT NULL, and its child <c>inh_child</c>.
    /// Before PostgreSQL 18 the child drops the NOT NULL of <c>v</c> that it inherited, which 18 refuses: before 18 the
    /// child's <c>v</c> may hold <c>NULL</c>.  Both are empty.
    /// </summary>
    public const string Inheritance = """
        CREATE TABLE IF NOT EXISTS inh_parent (id integer NOT NULL, v text NOT NULL);
        CREATE TABLE IF NOT EXISTS inh_child () INHERITS (inh_parent);
        DO $$
        BEGIN
            IF current_setting('server_version_num')::int < 180000 THEN
                ALTER TABLE inh_child ALTER COLUMN v DROP NOT NULL;
            END IF;
        END
        $$;
        """;

    /// <summary>
    /// <c>fp_parted</c>, partitioned by <c>kind</c>, whose columns are NOT NULL, into <c>fp_parted_1</c>, empty, and
    /// the foreign partition <c>fp_parted_2</c> over <c>fp_remote</c>, whose one row, of id 1, holds <c>NULL</c> in
    /// <c>v</c>.  Made by ColumnTests and ShadowingOperatorsCallTests.
    /// </summary>
    public static string ForeignPartitions(NpgsqlConnectionStringBuilder connection) =>
        $$"""
            {{ForeignServer(connection)}}
            CREATE TABLE IF NOT EXISTS fp_remote (id integer NOT NULL, kind integer NOT NULL, v text);
            INSERT INTO fp_remote SELECT 1, 2, NULL WHERE NOT EXISTS (SELECT 1 FROM fp_remote);
            CREATE TABLE IF NOT EXISTS fp_parted (id integer NOT NULL, kind integer NOT NULL, v text NOT NULL)
                PARTITION BY LIST (kind);
            CREATE TABLE IF NOT EXISTS fp_parted_1 PARTITION OF fp_parted FOR VALUES IN (1);
            CREATE FOREIGN TABLE IF NOT EXISTS fp_parted_2 PARTITION OF fp_parted FOR VALUES IN (2)
                SERVER scratch_loop OPTIONS (table_name 'fp_remote');
            """;

    /// <summary>
    /// The foreign table <c>ft_foreign</c>, whose columns are NOT NULL, over <c>ft_remote</c>, whose one row, of id 1,
    /// holds <c>NULL</c> in <c>v</c>, which PostgreSQL does not hold to the foreign table's NOT NULL.
    /// </summary>
    public static string ForeignTable(NpgsqlConnectionStringBuilder connection) =>
        $$"""
            {{ForeignServer(connection)}}
            CREATE TABLE IF NOT EXISTS ft_remote (id integer NOT NULL, v text);
            INSERT INTO ft_remote SELECT 1, NULL WHERE NOT EXISTS (SELECT 1 FROM ft_remote);
            CREATE FOREIGN TABLE IF NOT EXISTS ft_foreign (id integer NOT NULL, v text NOT NULL)
                SERVER scratch_loop OPTIONS (table_name 'ft_remote');
            """;

    /// <summary>
    /// <c>ir_target</c>, whose <c>id</c> is NOT NULL, with a DO INSTEAD rule on INSERT that writes <c>NULL</c> into
    /// the id of <c>ir_other</c> and returns that row.  Both are empty: a test that inserts rolls back.  Made by
    /// ColumnTests and ShadowingOperatorsCallTests.
    /// </summary>
    public const string InsteadRule = """
        CREATE TABLE IF NOT EXISTS ir_target (id integer NOT NULL, x integer);
        CREATE TABLE IF NOT EXISTS ir_other (id integer, x integer);
        CREATE OR REPLACE RULE ir_target_insert AS ON INSERT TO ir_target
            DO INSTEAD INSERT INTO ir_other VALUES (NULL, NEW.x) RETURNING ir_other.*;
        """;

    /// <summary>The materialized view <c>column_users</c>, of the <c>id</c> and <c>name</c> of <c>users</c>.</summary>
    public const string MaterializedUsers =
        "CREATE MATERIALIZED VIEW IF NOT EXISTS column_users AS SELECT id, name FROM users";

    // Made by TableMatchTests.

    /// <summary>
    /// <c>match_dropped</c>, whose second attribute, <c>gone</c>, is dropped, leaving <c>id</c> and <c>kept</c>.
    /// </summary>
    public const string DroppedColumn = """
        CREATE TABLE IF NOT EXISTS match_dropped (id integer PRIMARY KEY, gone text, kept text);
        ALTER TABLE match_dropped DROP COLUMN IF EXISTS gone;
        """;

    // Made by ExplainTests.

    /// <summary><c>walk_explain_rows</c>, with one row: id 1, labelled <c>kept</c>.</summary>
    public const string ExplainRows = """
        CREATE TABLE IF NOT EXISTS walk_explain_rows (id integer PRIMARY KEY, label text);
        INSERT INTO walk_explain_rows VALUES (1, 'kept') ON CONFLICT (id) DO UPDATE SET label = 'kept';
        """;

    // Made by SetOperationTests.

    /// <summary>
    /// The view <c>setop_leaf_alias</c>, whose subquery is named <c>"*SELECT* 9"</c> like a leaf scan of a set
    /// operation, and prints <c>b</c>, <c>NULLIF(name, 'x')</c>, before <c>a</c>, the name of each of <c>users</c>.
    /// </summary>
    public const string LeafAliasView =
        "CREATE OR REPLACE VIEW setop_leaf_alias AS SELECT \"*SELECT* 9\".b, \"*SELECT* 9\".a FROM "
        + "(SELECT u.name AS a, NULLIF(u.name, 'x') AS b FROM users u OFFSET 0) AS \"*SELECT* 9\"";

    /// <summary>
    /// The SQL function <c>setop_pairs()</c>, which the planner inlines: a UNION ALL of the names of <c>users</c>
    /// twice and of the names with <c>NULLIF(name, 'x')</c> under a LIMIT.
    /// </summary>
    public const string PairsFunction =
        "CREATE OR REPLACE FUNCTION setop_pairs() RETURNS TABLE (a varchar, b varchar) LANGUAGE sql STABLE AS "
        + "$$ SELECT u.name, u.name FROM users u "
        + "UNION ALL (SELECT x.name, NULLIF(x.name, 'x') FROM users x LIMIT 5) $$";

    // Made by ExpressionTests.

    /// <summary>
    /// <c>expression_amounts</c>, empty, whose NOT NULL <c>amount</c> is the domain <c>money_t</c>, a type that no
    /// signature of the tables takes.
    /// </summary>
    public const string Amounts =
        "CREATE TABLE IF NOT EXISTS expression_amounts (id integer NOT NULL PRIMARY KEY, amount money_t NOT NULL)";

    /// <summary>
    /// The view <c>expression_lonely</c>: the users with no order, by a LEFT JOIN ... IS NULL, with the constant
    /// <c>k</c> of the side it extends, so the anti join it plans as returns <c>k</c> as <c>NULL</c>.
    /// </summary>
    public const string LonelyView =
        "CREATE OR REPLACE VIEW expression_lonely AS SELECT u.id, s.k FROM users u "
        + "LEFT JOIN (SELECT o.user_id, 'x'::text AS k FROM orders o) s ON s.user_id = u.id "
        + "WHERE s.user_id IS NULL";

    // Made by NpgsqlCheckTests.

    /// <summary>The longest name a type can have: PostgreSQL keeps 63 bytes of a name.</summary>
    public const string LongTypeName = "check_enum_with_a_name_of_exactly_sixty_three_characters_long00";

    /// <summary>
    /// What the check's tests need and the fixture schema lacks: the enum <c>"My Schema"."Status"</c> in a schema
    /// whose name needs quotes, <c>check_d2</c>, a domain over a domain, the composite type <c>check_pair</c>, the
    /// enum <see cref="LongTypeName"/>, and <c>check_canary</c>, an empty table that a describe must leave as it is.
    /// </summary>
    public const string CheckTypes = $$"""
        CREATE SCHEMA IF NOT EXISTS "My Schema";
        DO $do$
        BEGIN
            CREATE TYPE "My Schema"."Status" AS ENUM ('a', 'b');
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE DOMAIN check_d2 AS email_t;
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE TYPE check_pair AS (a int, b int);
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE TYPE {{LongTypeName}} AS ENUM ('a', 'b');
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        CREATE TABLE IF NOT EXISTS check_canary (id int);
        """;

    /// <summary>
    /// Types of a user's own that Npgsql reads only after <c>EnableUnmappedTypes</c>: the range
    /// <c>user_floatrange</c> over <c>float8</c>, its multirange <c>user_floatmultirange</c> and
    /// <c>user_floatrange_d</c>, a domain over it.  Types whose names start with <c>_</c>: the enum <c>_user_feel</c>,
    /// the composite <c>_user_tag</c>, the range <c>_user_span</c> and <c>_user_dom</c>, a domain over <c>int</c>.  The
    /// enum <c>user_clash</c>, made after the enum <c>_user_clash</c> took the name its array would have, and the enum
    /// <c>user_later</c>, made before the enum <c>_user_later</c>, which takes its array's name and makes the server
    /// rename that array: the server names each array otherwise.  And <c>user_types</c>, an empty table with a column
    /// of the range, of its multirange, of its domain and of an array of it, and a column of an array of each of the
    /// others but <c>_user_clash</c> and <c>_user_later</c>.  Made by ColumnTests and NpgsqlCheckTests.
    /// </summary>
    public const string UserTypes = """
        DO $do$
        BEGIN
            CREATE TYPE user_floatrange AS RANGE (subtype = float8, multirange_type_name = user_floatmultirange);
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE DOMAIN user_floatrange_d AS user_floatrange;
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE TYPE _user_feel AS ENUM ('a', 'b');
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE TYPE _user_tag AS (a int);
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE TYPE _user_span AS RANGE (subtype = float8);
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE DOMAIN _user_dom AS int;
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE TYPE _user_clash AS ENUM ('a');
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE TYPE user_clash AS ENUM ('b');
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE TYPE user_later AS ENUM ('a');
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        DO $do$
        BEGIN
            CREATE TYPE _user_later AS ENUM ('b');
        EXCEPTION WHEN duplicate_object THEN NULL;
        END
        $do$;
        CREATE TABLE IF NOT EXISTS user_types (
            span user_floatrange,
            spans user_floatmultirange,
            span_list user_floatrange[],
            span_d user_floatrange_d,
            feels _user_feel[],
            tags _user_tag[],
            doms _user_dom[],
            underscore_spans _user_span[],
            clashes user_clash[],
            laters user_later[]
        );
        """;

    // Made by ScanTests.

    /// <summary>
    /// The foreign table <c>scan_foreign</c>, whose <c>id</c> is NOT NULL, over <c>orders</c> of the same database.
    /// </summary>
    public static string ScanForeign(NpgsqlConnectionStringBuilder connection) =>
        $$"""
            {{ForeignServer(connection)}}
            CREATE FOREIGN TABLE IF NOT EXISTS scan_foreign (id bigint NOT NULL, note text)
                SERVER scratch_loop OPTIONS (table_name 'orders');
            """;

    // Made by DescribeCommandTests.

    /// <summary>The role of the log test, a word that nothing else of a run writes.</summary>
    public const string LogRoleName = "sqlsrc_wombat";

    /// <summary>The database of the log test, a word that nothing else of a run writes.</summary>
    public const string LogDatabaseName = "sqlsrc_numbat";

    /// <summary>
    /// The role <see cref="LogRoleName"/>, which logs in with the password <see cref="Secrets.Marker"/>.  CREATE ROLE
    /// has no IF NOT EXISTS, so a DO block asks the catalog first.
    /// </summary>
    public const string LogRole = $$"""
        DO $$
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = '{{LogRoleName}}') THEN
                CREATE ROLE {{LogRoleName}} LOGIN PASSWORD '{{Secrets.Marker}}';
            END IF;
        END
        $$;
        """;

    /// <summary>
    /// The empty database <see cref="LogDatabaseName"/>, owned by <see cref="LogRoleName"/>, made after
    /// <see cref="LogRole"/>.  CREATE DATABASE has no IF NOT EXISTS and cannot run in a DO block, so a test runs this
    /// only when <c>pg_database</c> has no database of the name.
    /// </summary>
    public const string LogDatabase = $"CREATE DATABASE {LogDatabaseName} OWNER {LogRoleName}";
}
