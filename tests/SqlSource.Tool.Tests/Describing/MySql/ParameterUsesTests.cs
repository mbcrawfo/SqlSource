using System.Linq;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.MySql.Statements;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The reader of each parameter's uses, which works on the lexer's lexemes alone: one fact per form of text, the whole
// list asserted, over the rules of both dialects since the texts lex alike.
public sealed class ParameterUsesTests
{
    private static (string Name, bool HasNoContext, bool InSelectList) Use(
        string name,
        bool hasNoContext,
        bool inSelectList
    ) => (name, hasNoContext, inSelectList);

    private static ParameterUse[] Of((string Name, bool HasNoContext, bool InSelectList)[] uses) =>
        [.. uses.Select(use => new ParameterUse(use.Name, use.HasNoContext, use.InSelectList))];

    public static TheoryData<string, (string Name, bool HasNoContext, bool InSelectList)[]> Texts =>
        new()
        {
            { "SELECT id FROM accounts WHERE id = @id", [Use("id", false, false)] },
            {
                "SELECT id FROM accounts WHERE (@id IS NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            { "SELECT id FROM accounts WHERE (@id IS NOT NULL OR id = 1)", [Use("id", true, false)] },
            { "SELECT @p", [Use("p", true, true)] },
            { "SELECT @p;", [Use("p", true, true)] },
            { "SELECT @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT a, @p, b FROM t", [Use("p", true, true)] },
            { "SELECT (@p) FROM t", [Use("p", true, true)] },
            { "SELECT id * @f AS scaled FROM t", [Use("f", false, true)] },
            { "SELECT COALESCE(@p, id) FROM t", [Use("p", false, true)] },
            { "SELECT COUNT(@p) FROM t", [Use("p", false, true)] },
            { "SELECT a FROM t WHERE x IN (SELECT b FROM u WHERE c = @p)", [Use("p", false, false)] },
            { "SELECT (SELECT @p) AS x FROM t", [Use("p", true, true)] },
            { "SELECT a FROM (SELECT @p AS b FROM t) d", [Use("p", true, true)] },
            { "WITH c AS (SELECT @p AS b) SELECT b FROM c", [Use("p", true, true)] },
            { "SELECT EXTRACT(YEAR FROM @d) AS y FROM t", [Use("d", false, true)] },
            { "SELECT a FROM t UNION SELECT @p", [Use("p", true, true)] },
            { "SELECT a FROM t UNION SELECT b FROM u WHERE b = @p", [Use("p", false, false)] },
            { "SELECT a FROM t LIMIT @n", [Use("n", false, false)] },
            { "INSERT INTO t (a) VALUES (@a)", [Use("a", false, false)] },
            { "UPDATE t SET a = @a WHERE id = @id", [Use("a", false, false), Use("id", false, false)] },
            { "SELECT 'x FROM @y', a FROM t WHERE a = @p", [Use("p", false, false)] },
            { "SELECT a /* FROM */ , @p FROM t", [Use("p", true, true)] },
            { "SELECT a FROM t WHERE (NULL IS NULL OR a IN (@ids))", [Use("ids", false, false)] },
            // The null tests and the comparisons with NULL, through parentheses around the use alone.
            {
                "SELECT id FROM accounts WHERE (ISNULL(@id) OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (ISNULL((@id)) OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (ISNULL (@id) OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id IS UNKNOWN OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE ((@id) IS UNKNOWN OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id IS NOT UNKNOWN OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE ((@id) IS NOT NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            { "SELECT id FROM accounts WHERE ISNULL(@id)", [Use("id", true, false)] },
            {
                "SELECT id FROM accounts WHERE (@id <=> NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (NULL <=> @id OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id = NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (NULL = @id OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id <> NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (NULL <> @id OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id != NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (NULL != @id OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id < NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (NULL < @id OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id > NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (NULL > @id OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id <= NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (NULL <= @id OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id >= NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (NULL >= @id OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE ((@id) <=> NULL OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (NULL <=> (@id) OR id = @id)",
                [Use("id", true, false), Use("id", false, false)]
            },
            // Near misses, whose use has a context.
            {
                "SELECT id FROM accounts WHERE (ISNULL(@id + 1) OR id = @id)",
                [Use("id", false, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (ABS(@id) = 1 OR id = @id)",
                [Use("id", false, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id IS TRUE OR id = @id)",
                [Use("id", false, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id IS FALSE OR id = @id)",
                [Use("id", false, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id IS NOT TRUE OR id = @id)",
                [Use("id", false, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id IS NOT FALSE OR id = @id)",
                [Use("id", false, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id <=> id OR id = @id)",
                [Use("id", false, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id = 'NULL' OR id = @id)",
                [Use("id", false, false), Use("id", false, false)]
            },
            {
                "SELECT id FROM accounts WHERE (@id = NULLIF(id, 0) OR id = @id)",
                [Use("id", false, false), Use("id", false, false)]
            },
            { "SELECT id FROM accounts WHERE isnull = @id", [Use("id", false, false)] },
            { "SELECT a FROM t WHERE isnull IN (@id)", [Use("id", false, false)] },
            // A whole item after the modifiers of SELECT, or before an alias without AS.
            { "SELECT DISTINCT @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT DISTINCTROW @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT ALL @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT HIGH_PRIORITY @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT STRAIGHT_JOIN @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT SQL_SMALL_RESULT @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT SQL_BIG_RESULT @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT SQL_BUFFER_RESULT @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT SQL_NO_CACHE @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT SQL_CALC_FOUND_ROWS @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT SQL_SMALL_RESULT DISTINCT @p AS x FROM t", [Use("p", true, true)] },
            { "SELECT DISTINCT (@p) FROM t", [Use("p", true, true)] },
            { "SELECT @p x FROM t", [Use("p", true, true)] },
            { "SELECT @p `x` FROM t", [Use("p", true, true)] },
            { "SELECT @p 'x' FROM t", [Use("p", true, true)] },
            { "SELECT @p \"x\" FROM t", [Use("p", true, true)] },
            { "SELECT a, @p x FROM t", [Use("p", true, true)] },
            { "SELECT @p x, 1 AS a FROM t", [Use("p", true, true)] },
            { "SELECT DISTINCT @p x FROM t", [Use("p", true, true)] },
            { "INSERT INTO t (a) SELECT v FROM (SELECT @v v) d", [Use("v", true, true)] },
            { "UPDATE t SET a = 1 WHERE id IN (SELECT v FROM (SELECT @v v) d)", [Use("v", true, true)] },
            { "SELECT @p UNION SELECT 1", [Use("p", true, true)] },
            { "SELECT @p LIMIT 1", [Use("p", true, true)] },
            { "SELECT (SELECT MAX(b) FROM u) AS m, @p AS x FROM t", [Use("p", true, true)] },
            // Near misses: an operator after the use, or a modifier inside a call.
            { "SELECT @p AND 1 AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p OR 1 AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p XOR 1 AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p IS TRUE AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p NOT LIKE 'a' AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p LIKE 'a' AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p IN (1) AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p BETWEEN 1 AND 2 AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p DIV 2 AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p MOD 2 AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p REGEXP 'a' AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p RLIKE 'a' AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p SOUNDS LIKE 'a' AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p COLLATE utf8mb4_bin AS x FROM t", [Use("p", false, true)] },
            { "SELECT @p MEMBER OF ('[1]') AS x FROM t", [Use("p", false, true)] },
            { "SELECT DISTINCT @p + 1 AS x FROM t", [Use("p", false, true)] },
            { "SELECT COUNT(DISTINCT @p) FROM t", [Use("p", false, true)] },
            // A table value constructor that starts a query, whose rows are its select list, each use a whole item of
            // its row: first, after a parenthesis, after a common table expression or after a set operation.
            { "VALUES ROW(@p)", [Use("p", true, true)] },
            { "VALUES ROW(1), ROW(@p)", [Use("p", true, true)] },
            { "VALUES ROW((SELECT MAX(b) FROM u), @p)", [Use("p", true, true)] },
            { "(VALUES ROW(@p))", [Use("p", true, true)] },
            { "SELECT * FROM (VALUES ROW(@p)) AS v", [Use("p", true, true)] },
            { "SELECT a FROM t WHERE a IN (VALUES ROW(@p))", [Use("p", true, true)] },
            { "WITH c AS (SELECT 1) VALUES ROW(@p)", [Use("p", true, true)] },
            { "WITH c AS (SELECT (1)) VALUES ROW(@p)", [Use("p", true, true)] },
            { "WITH c (a) AS (SELECT 1) VALUES ROW(@p)", [Use("p", true, true)] },
            { "WITH c AS (SELECT 1) (VALUES ROW(@p))", [Use("p", true, true)] },
            { "SELECT a FROM t UNION VALUES ROW(@p)", [Use("p", true, true)] },
            { "SELECT a FROM t UNION ALL VALUES ROW(@p)", [Use("p", true, true)] },
            { "SELECT a FROM t UNION DISTINCT VALUES ROW(@p)", [Use("p", true, true)] },
            { "SELECT a FROM t INTERSECT VALUES ROW(@p)", [Use("p", true, true)] },
            { "SELECT a FROM t INTERSECT ALL VALUES ROW(@p)", [Use("p", true, true)] },
            { "SELECT a FROM t INTERSECT DISTINCT VALUES ROW(@p)", [Use("p", true, true)] },
            { "SELECT a FROM t EXCEPT VALUES ROW(@p)", [Use("p", true, true)] },
            { "SELECT a FROM t EXCEPT ALL VALUES ROW(@p)", [Use("p", true, true)] },
            { "SELECT a FROM t EXCEPT DISTINCT VALUES ROW(@p)", [Use("p", true, true)] },
            { "VALUES ROW(1) UNION SELECT @p", [Use("p", true, true)] },
            { "INSERT INTO t (a) WITH c AS (SELECT 1) VALUES ROW(@a)", [Use("a", true, true)] },
            // MariaDB's constructor, whose rows are in parentheses alone.
            { "VALUES (@p)", [Use("p", true, true)] },
            { "VALUES (1), (@p)", [Use("p", true, true)] },
            { "SELECT a FROM t UNION VALUES (@p)", [Use("p", true, true)] },
            { "SELECT * FROM (VALUES (1), (@p)) AS v", [Use("p", true, true)] },
            { "SELECT * FROM (VALUES (@p, 1)) AS v", [Use("p", true, true)] },
            // A whole item of a row: after its ( or a comma, before a comma or its ), through parentheses around it.
            { "VALUES ROW(@p, 1)", [Use("p", true, true)] },
            { "VALUES ROW(1, @p)", [Use("p", true, true)] },
            { "VALUES ROW(1, @p, 2)", [Use("p", true, true)] },
            { "VALUES ROW((@p), 1)", [Use("p", true, true)] },
            { "VALUES ROW(((@p)))", [Use("p", true, true)] },
            { "SELECT * FROM (VALUES ROW(@p, 1)) AS d", [Use("p", true, true)] },
            { "INSERT INTO t (a, b) SELECT * FROM (VALUES ROW(@p, 1)) AS d", [Use("p", true, true)] },
            { "INSERT INTO t (a) SELECT * FROM (VALUES ROW(1), ROW(@p)) AS d", [Use("p", true, true)] },
            { "VALUES ROW(@p, @q)", [Use("p", true, true), Use("q", true, true)] },
            // Near misses: the use is part of an expression of the row.
            { "VALUES ROW(@p + 0, 1)", [Use("p", false, true)] },
            { "VALUES ROW(1, 0 + @p)", [Use("p", false, true)] },
            { "VALUES ROW(-@p)", [Use("p", false, true)] },
            { "VALUES ROW(COALESCE(@p, 1))", [Use("p", false, true)] },
            { "VALUES ROW(ABS((@p)))", [Use("p", false, true)] },
            { "VALUES ROW((@p) + 1)", [Use("p", false, true)] },
            // A clause at the depth of a select or a constructor ends its list, but not after a . that makes it a name.
            { "SELECT a FROM t JOIN u ON u.b = @p", [Use("p", false, false)] },
            { "SELECT 1 LIMIT @n", [Use("n", false, false)] },
            { "select 1 limit @n", [Use("n", false, false)] },
            { "SELECT 1 AS a ORDER BY a + @p", [Use("p", false, false)] },
            { "SELECT 1 AS a WHERE a = @p", [Use("p", false, false)] },
            { "SELECT 1 AS a GROUP BY a + @p", [Use("p", false, false)] },
            { "SELECT 1 AS a HAVING a = @p", [Use("p", false, false)] },
            { "SELECT 1 AS a INTO @x", [Use("x", false, false)] },
            { "SELECT 1 AS a WINDOW w AS (ORDER BY a + @p)", [Use("p", false, false)] },
            { "VALUES ROW(1) LIMIT @n", [Use("n", false, false)] },
            { "VALUES ROW(1) ORDER BY column_0 LIMIT @n", [Use("n", false, false)] },
            { "VALUES ROW(1) ORDER BY (@p)", [Use("p", false, false)] },
            { "SELECT (SELECT 1 LIMIT 1), @p FROM t", [Use("p", true, true)] },
            { "SELECT GROUP_CONCAT(a ORDER BY a), @p FROM t", [Use("p", true, true)] },
            { "SELECT t.from, @p FROM t", [Use("p", true, true)] },
            { "SELECT t.limit, @p FROM t", [Use("p", true, true)] },
            { "SELECT @limit, @p FROM t", [Use("limit", true, true), Use("p", true, true)] },
            // MariaDB takes window as an alias: it ends the list only when the word after its name is AS.
            { "SELECT a window, @p FROM t", [Use("p", true, true)] },
            { "SELECT a AS window, @p FROM t", [Use("p", true, true)] },
            { "SELECT a window, COALESCE(@p, 1) FROM t", [Use("p", false, true)] },
            // The VALUES of an INSERT or a REPLACE, after a table's name or a list of columns, and the function VALUES.
            { "INSERT INTO t (a, b) VALUES (@a, @b)", [Use("a", false, false), Use("b", false, false)] },
            { "INSERT INTO t VALUES (@a), (@b)", [Use("a", false, false), Use("b", false, false)] },
            { "INSERT INTO t VALUES ROW(@a)", [Use("a", false, false)] },
            { "INSERT INTO t (a) VALUES ROW(@a)", [Use("a", false, false)] },
            { "INSERT INTO t PARTITION (p0) (a) VALUES (@a)", [Use("a", false, false)] },
            { "REPLACE INTO t VALUES (@a)", [Use("a", false, false)] },
            { "REPLACE INTO t (a) VALUES (@a)", [Use("a", false, false)] },
            { "INSERT INTO t (a) VALUES (1) ON DUPLICATE KEY UPDATE a = VALUES(a) + @p", [Use("p", false, false)] },
            // Texts no server prepares, which the reader reads all the same.
            { "ALL VALUES ROW(@p)", [Use("p", false, false)] },
            { "(SELECT 1) VALUES ROW(@p)", [Use("p", false, false)] },
            { ") VALUES ROW(@p)", [Use("p", false, false)] },
            { "VALUES ROW(@p", [Use("p", false, true)] },
            { "VALUES ROW((@p", [Use("p", false, true)] },
            { "VALUES ROW((, @p))", [Use("p", false, true)] },
            { "VALUES ROW((@p, ))", [Use("p", false, true)] },
            { "SELECT 1 FOR @p", [Use("p", false, false)] },
            { "SELECT 1 LOCK @p", [Use("p", false, false)] },
            { "SELECT @p window", [Use("p", true, true)] },
        };

    // Each text gives its uses in order, whole, whichever MySQL's rules or MariaDB's lex it.
    [Theory]
    [MemberData(nameof(Texts))]
    public void Read_Text_GivesTheUses(string sql, (string Name, bool HasNoContext, bool InSelectList)[] uses)
    {
        var expected = Of(uses);
        ParameterUses.Read(sql, SqlDialectRules.MySql).ShouldBe(expected);
        ParameterUses.Read(sql, SqlDialectRules.MariaDb).ShouldBe(expected);
    }

    // The words are read in any case, and a name keeps its case as written.
    [Fact]
    public void Read_LowerCaseWords_AreReadAsUpperCase() =>
        ParameterUses
            .Read("select @Id from t where @Id is   null", SqlDialectRules.MySql)
            .ShouldBe(Of([Use("Id", true, true), Use("Id", true, false)]));

    // A text with no parameter has no uses.
    [Fact]
    public void Read_NoParameter_GivesNothing() =>
        ParameterUses.Read("SELECT 1", SqlDialectRules.MySql).ShouldBeEmpty();
}
