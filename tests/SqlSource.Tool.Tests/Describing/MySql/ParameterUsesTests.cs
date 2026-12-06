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
