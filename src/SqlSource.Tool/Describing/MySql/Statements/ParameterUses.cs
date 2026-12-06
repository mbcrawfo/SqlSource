using System;
using System.Collections.Generic;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Describers;

namespace SqlSource.Tool.Describing.MySql.Statements;

/// <summary>One use of a parameter in a statement's text.</summary>
/// <param name="Name">The parameter's name without its prefix, as written.</param>
/// <param name="HasNoContext">
/// Whether the server types the use with a filler, so that its type says nothing: a null test of the use, a comparison
/// of it with <c>NULL</c>, a whole item of a select list, or a whole item of a row of a table value constructor.
/// </param>
/// <param name="InSelectList">
/// Whether the innermost <c>SELECT</c> around the use is still in its select list, or the innermost query around it is
/// a table value constructor, <c>VALUES</c>, whose rows are its select list.
/// </param>
internal readonly record struct ParameterUse(string Name, bool HasNoContext, bool InSelectList);

/// <summary>Reads each use of each parameter of a statement, from the lexer's lexemes alone.</summary>
/// <remarks>
/// <para>
/// <c>HasNoContext</c> exists because the server types a use that has no expression around it with a filler:
/// <c>(? IS NULL OR id = ?)</c> gives the first marker a type that is not the column's, so such a use says nothing of
/// the parameter.  The uses it holds, each measured on MySQL 8.4 and 9.7: a null test, <c>IS [NOT] NULL</c>,
/// <c>IS [NOT] UNKNOWN</c> or <c>ISNULL(?)</c>; a comparison with the word <c>NULL</c> on either side, by <c>=</c>,
/// <c>&lt;=&gt;</c>, <c>&lt;&gt;</c>, <c>!=</c>, <c>&lt;</c>, <c>&gt;</c>, <c>&lt;=</c> or <c>&gt;=</c>; and a whole
/// item of a select list, after <c>SELECT</c> and its modifiers or after a comma, and before a comma, a <c>)</c>, a
/// <c>;</c>, the end, or a word or a quoted name that is not an operator, so <c>AS</c>, <c>FROM</c> and an alias
/// without <c>AS</c> among them; and a whole item of a row of a table value constructor, after the row's <c>(</c> or
/// a comma of it and before a comma or the row's <c>)</c>.  <c>IS [NOT] TRUE</c> and <c>IS [NOT] FALSE</c> are not
/// among them: the server types their use as a number.  A whole item of the outermost select of an <c>INSERT</c>, or
/// of a row of its outermost constructor, is typed by its column, but is held all the same, since the reader does
/// not tell it from a derived table's.
/// </para>
/// <para>
/// <c>InSelectList</c> exists because a column computed from a parameter is typed from the marker, which the value
/// sent may not match, so the describer refuses it.  A reader of tokens cannot tell the select list of a subquery of
/// a <c>WHERE</c> from that of a derived table, and so refuses a use in the former too.  MySQL's table value
/// constructor, <c>VALUES ROW(?)</c>, types its column from the marker the same way, measured on MySQL 8.4 and 9.7,
/// so a use in its rows is in a select list as well, and so is one in MariaDB's, <c>VALUES (?)</c>.
/// </para>
/// <para>
/// The words of a text lexeme are runs of letters, digits, <c>_</c> and <c>$</c>; every other character that is not
/// white space is a token of its own.  A quoted lexeme is one token that is neither, and comments and hints are
/// skipped.  A <c>SELECT</c> at a depth of parentheses opens a select list there and replaces one already open at
/// that depth, and a <c>)</c> that leaves the depth of a select ends the select.  A <c>VALUES</c> that starts a query
/// opens a list in the same way, whose rows are the list: one that is the first token, or follows a <c>(</c>, the
/// <c>)</c> of a common table expression's <c>AS (...)</c>, or <c>UNION</c>, <c>INTERSECT</c> or <c>EXCEPT</c> with
/// an optional <c>ALL</c> or <c>DISTINCT</c>.  The <c>VALUES</c> of an <c>INSERT</c> or a <c>REPLACE</c> follows a
/// table's name or a list of columns, and opens nothing.  A clause at the depth of the innermost select or
/// constructor ends its list: <c>FROM</c>, <c>INTO</c>, <c>WHERE</c>, <c>GROUP</c>, <c>HAVING</c>, <c>ORDER</c>,
/// <c>LIMIT</c>, <c>FOR</c> or <c>LOCK</c>, but not after a <c>.</c>, where MySQL reads a reserved word as a name; and
/// <c>WINDOW</c> only when the word after its name is <c>AS</c>, since MariaDB takes <c>window</c> as an alias.
/// Parentheses that wrap a use alone, <c>(@p)</c>, are looked through.  Measured on MySQL 8.4 and 9.7, a marker after
/// such a clause is typed from its context, as <c>LIMIT ?</c> of <c>SELECT 1 LIMIT ?</c> is a <c>bigint unsigned</c>.
/// </para>
/// </remarks>
internal static class ParameterUses
{
    private enum TokenKind
    {
        Word,
        Punctuation,
        Opaque,
        Use,
    }

    private readonly record struct Token(TokenKind Kind, string Text)
    {
        public bool IsWord(string word) =>
            Kind == TokenKind.Word && Text.Equals(word, StringComparison.OrdinalIgnoreCase);

        public bool IsPunctuation(string text) => Kind == TokenKind.Punctuation && Text == text;
    }

    // A select or a table value constructor open at a depth of parentheses, and whether it is still in its list.
    private sealed record Frame(int Depth, bool InList, bool IsConstructor);

    // The comparisons of SQL, each spelled as its punctuation tokens in order, the longest first.
    private static readonly string[][] Comparisons =
    [
        ["<", "=", ">"],
        ["<", ">"],
        ["!", "="],
        ["<", "="],
        [">", "="],
        ["="],
        ["<"],
        [">"],
    ];

    // The words that may follow an operand and continue its expression, which an alias without AS is not.
    private static readonly HashSet<string> Operators = new(
        [
            "AND",
            "OR",
            "XOR",
            "NOT",
            "IS",
            "LIKE",
            "IN",
            "BETWEEN",
            "DIV",
            "MOD",
            "REGEXP",
            "RLIKE",
            "SOUNDS",
            "COLLATE",
            "MEMBER",
        ],
        StringComparer.OrdinalIgnoreCase
    );

    // The words that start a clause of a select or a constructor, and so end its list, but WINDOW, which MariaDB takes
    // as an alias too.  MySQL has no QUALIFY.
    private static readonly HashSet<string> Clauses = new(
        ["FROM", "INTO", "WHERE", "GROUP", "HAVING", "ORDER", "LIMIT", "FOR", "LOCK"],
        StringComparer.OrdinalIgnoreCase
    );

    // The modifiers that may stand between SELECT and its first item, beside every word that starts with SQL_.
    private static readonly HashSet<string> SelectModifiers = new(
        ["ALL", "DISTINCT", "DISTINCTROW", "HIGH_PRIORITY", "STRAIGHT_JOIN"],
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>Every use of a parameter in the SQL, in order.</summary>
    /// <exception cref="InvalidOperationException">
    /// The SQL does not lex: a bug of the plan, whose parser read the same text.
    /// </exception>
    public static IReadOnlyList<ParameterUse> Read(string sql, SqlDialectRules rules)
    {
        var tokens = Tokenize(sql, rules);
        var uses = new List<ParameterUse>();
        var frames = new List<Frame>();
        var depth = 0;
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (token.Kind == TokenKind.Use)
            {
                var top = frames.Count > 0 ? frames[^1] : null;
                var inList = top is { InList: true };
                uses.Add(new ParameterUse(token.Text, HasNoContext(tokens, index, depth, top), inList));
            }
            else if (token.IsPunctuation("("))
            {
                depth++;
            }
            else if (token.IsPunctuation(")"))
            {
                depth--;
                while (frames.Count > 0 && frames[^1].Depth > depth)
                {
                    frames.RemoveAt(frames.Count - 1);
                }
            }
            else if (token.IsWord("SELECT"))
            {
                Open(frames, new Frame(depth, InList: true, IsConstructor: false));
            }
            else if (token.IsWord("VALUES") && StartsQuery(tokens, index))
            {
                Open(frames, new Frame(depth, InList: true, IsConstructor: true));
            }
            else if (frames.Count > 0 && frames[^1].Depth == depth && StartsClause(tokens, index))
            {
                frames[^1] = frames[^1] with { InList = false };
            }
        }

        return uses;
    }

    // Opens the frame, in place of one open at its depth.
    private static void Open(List<Frame> frames, Frame frame)
    {
        if (frames.Count > 0 && frames[^1].Depth == frame.Depth)
        {
            frames.RemoveAt(frames.Count - 1);
        }

        frames.Add(frame);
    }

    // The token at the index, after the SELECT or VALUES of an open list, starts a clause, which ends the list: one of
    // the clauses, but after a . that makes it a name, or WINDOW when the word after its name is AS, as in
    // WINDOW w AS (ORDER BY a), since MariaDB takes window as an alias too.  A punctuation's or a quoted name's text
    // is never one of them, and a use never comes here.
    private static bool StartsClause(List<Token> tokens, int index)
    {
        var token = tokens[index];
        if (tokens[index - 1].IsPunctuation("."))
        {
            return false;
        }

        return Clauses.Contains(token.Text)
            || (token.IsWord("WINDOW") && index + 2 < tokens.Count && tokens[index + 2].IsWord("AS"));
    }

    // The VALUES at the index starts a query, as a table value constructor does: it is the first token, or follows a
    // (, the ) that ends a common table expression's AS (...), or UNION, INTERSECT or EXCEPT with an optional ALL or
    // DISTINCT.  The VALUES of an INSERT or a REPLACE follows a table's name or a list of columns.
    private static bool StartsQuery(List<Token> tokens, int index)
    {
        var previous = index - 1;
        if (previous < 0 || tokens[previous].IsPunctuation("("))
        {
            return true;
        }

        if (tokens[previous].IsPunctuation(")"))
        {
            return ClosesAsGroup(tokens, previous);
        }

        if (previous > 0 && (tokens[previous].IsWord("ALL") || tokens[previous].IsWord("DISTINCT")))
        {
            previous--;
        }

        return tokens[previous].IsWord("UNION")
            || tokens[previous].IsWord("INTERSECT")
            || tokens[previous].IsWord("EXCEPT");
    }

    // The ) at the index closes a parenthesis that follows AS, as the body of a common table expression does.
    private static bool ClosesAsGroup(List<Token> tokens, int index)
    {
        var open = 0;
        for (var at = index; at >= 0; at--)
        {
            if (tokens[at].IsPunctuation(")"))
            {
                open++;
            }
            else if (tokens[at].IsPunctuation("(") && --open == 0)
            {
                return at > 0 && tokens[at - 1].IsWord("AS");
            }
        }

        return false;
    }

    private static bool HasNoContext(List<Token> tokens, int index, int depth, Frame? top)
    {
        var first = index;
        var last = index;
        var unitDepth = depth;
        while (
            first > 0
            && last + 1 < tokens.Count
            && tokens[first - 1].IsPunctuation("(")
            && tokens[last + 1].IsPunctuation(")")
        )
        {
            first--;
            last++;
            unitDepth--;
        }

        return IsNullTest(tokens, first, last + 1)
            || IsNullComparison(tokens, first, last + 1)
            || IsWholeItem(tokens, first, last, unitDepth, top)
            || IsWholeRowItem(tokens, index, depth, top);
    }

    // The words after the use are IS NULL, IS UNKNOWN, IS NOT NULL or IS NOT UNKNOWN, or the use is the one argument
    // of ISNULL.
    private static bool IsNullTest(List<Token> tokens, int first, int next)
    {
        if (first > 0 && tokens[first - 1].IsWord("ISNULL"))
        {
            return true;
        }

        if (next >= tokens.Count || !tokens[next].IsWord("IS"))
        {
            return false;
        }

        var tested = next + 1 < tokens.Count && tokens[next + 1].IsWord("NOT") ? next + 2 : next + 1;
        return tested < tokens.Count && (tokens[tested].IsWord("NULL") || tokens[tested].IsWord("UNKNOWN"));
    }

    // The use is compared with the word NULL, on either side, by one of the comparisons: each is its punctuation
    // tokens in order.
    private static bool IsNullComparison(List<Token> tokens, int first, int next)
    {
        foreach (var comparison in Comparisons)
        {
            var after = next + comparison.Length;
            if (after < tokens.Count && Spells(tokens, next, comparison) && tokens[after].IsWord("NULL"))
            {
                return true;
            }

            var before = first - comparison.Length;
            if (before > 0 && Spells(tokens, before, comparison) && tokens[before - 1].IsWord("NULL"))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Spells(List<Token> tokens, int start, string[] comparison)
    {
        for (var offset = 0; offset < comparison.Length; offset++)
        {
            if (!tokens[start + offset].IsPunctuation(comparison[offset]))
            {
                return false;
            }
        }

        return true;
    }

    // The use is, at the depth of the innermost select, a whole item of that select's list: after SELECT and its
    // modifiers, or after a comma; and before a comma, a closing parenthesis, a semicolon, the end, or a word or a
    // quoted name that is not an operator, such as AS, FROM or an alias written without AS.  In a constructor the unit
    // is a row of one use, which IsWholeRowItem holds as well.
    private static bool IsWholeItem(List<Token> tokens, int first, int last, int unitDepth, Frame? top)
    {
        if (top is not { InList: true } || top.Depth != unitDepth)
        {
            return false;
        }

        var previous = first - 1;
        while (previous >= 0 && IsSelectModifier(tokens[previous]))
        {
            previous--;
        }

        if (previous < 0 || !(tokens[previous].IsWord("SELECT") || tokens[previous].IsPunctuation(",")))
        {
            return false;
        }

        if (last + 1 >= tokens.Count)
        {
            return true;
        }

        var after = tokens[last + 1];
        return after.IsPunctuation(",")
            || after.IsPunctuation(")")
            || after.IsPunctuation(";")
            || after.Kind == TokenKind.Opaque
            || (after.Kind == TokenKind.Word && !Operators.Contains(after.Text));
    }

    // The use is a whole item of a row of the innermost constructor, which is still in its list: after the row's ( or
    // a comma of it, and before a comma or the row's ), looked for through parentheses around the use alone inside the
    // row.  A row's parentheses are the only ones at the constructor's depth, and its VALUES comes before them, so
    // there is always a token before the unit.
    private static bool IsWholeRowItem(List<Token> tokens, int index, int depth, Frame? top)
    {
        if (top is not { InList: true, IsConstructor: true })
        {
            return false;
        }

        var rowDepth = top.Depth + 1;
        var first = index;
        var last = index;
        var unitDepth = depth;
        while (
            unitDepth > rowDepth
            && last + 1 < tokens.Count
            && tokens[first - 1].IsPunctuation("(")
            && tokens[last + 1].IsPunctuation(")")
        )
        {
            first--;
            last++;
            unitDepth--;
        }

        return unitDepth == rowDepth
            && last + 1 < tokens.Count
            && (tokens[first - 1].IsPunctuation("(") || tokens[first - 1].IsPunctuation(","))
            && (tokens[last + 1].IsPunctuation(")") || tokens[last + 1].IsPunctuation(","));
    }

    private static bool IsSelectModifier(Token token) =>
        token.Kind == TokenKind.Word
        && (SelectModifiers.Contains(token.Text) || token.Text.StartsWith("SQL_", StringComparison.OrdinalIgnoreCase));

    private static List<Token> Tokenize(string sql, SqlDialectRules rules)
    {
        var tokens = new List<Token>();
        foreach (var lexeme in DescriberSql.Lex(sql, rules))
        {
            if (DescriberSql.IsCommentOrHint(lexeme.Kind))
            {
                continue;
            }

            if (lexeme.Kind == SqlLexemeKind.Parameter)
            {
                var name = lexeme.ParameterName;
                tokens.Add(new Token(TokenKind.Use, sql.Substring(name.Start, name.Length)));
            }
            else if (lexeme.Kind == SqlLexemeKind.Quoted)
            {
                tokens.Add(new Token(TokenKind.Opaque, string.Empty));
            }
            else
            {
                AddWords(tokens, sql.Substring(lexeme.Span.Start, lexeme.Span.Length));
            }
        }

        return tokens;
    }

    private static void AddWords(List<Token> tokens, string text)
    {
        var start = -1;
        for (var index = 0; index <= text.Length; index++)
        {
            var isWord = index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] is '_' or '$');
            if (isWord)
            {
                if (start < 0)
                {
                    start = index;
                }

                continue;
            }

            if (start >= 0)
            {
                tokens.Add(new Token(TokenKind.Word, text[start..index]));
                start = -1;
            }

            if (index < text.Length && !char.IsWhiteSpace(text[index]))
            {
                tokens.Add(new Token(TokenKind.Punctuation, text[index].ToString()));
            }
        }
    }
}
