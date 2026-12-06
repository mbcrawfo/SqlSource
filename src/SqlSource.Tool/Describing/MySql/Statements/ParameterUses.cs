using System;
using System.Collections.Generic;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Describers;

namespace SqlSource.Tool.Describing.MySql.Statements;

/// <summary>One use of a parameter in a statement's text.</summary>
/// <param name="Name">The parameter's name without its prefix, as written.</param>
/// <param name="HasNoContext">
/// Whether the server types the use with a filler, so that its type says nothing: a null test of the use, a comparison
/// of it with <c>NULL</c>, or a whole item of a select list.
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
/// without <c>AS</c> among them.  <c>IS [NOT] TRUE</c> and <c>IS [NOT] FALSE</c> are not among them: the server types
/// their use as a number.  A whole item of the outermost select of an <c>INSERT</c> is typed by its column, but is
/// held all the same, since the reader does not tell it from a derived table's.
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
/// that depth, a <c>FROM</c> at the depth of the innermost select ends its list, and a <c>)</c> that leaves the depth
/// of a select ends the select.  A <c>VALUES</c> that starts a query opens a list in the same way, which only that
/// <c>)</c> ends, since a constructor has no <c>FROM</c>: one that is the first token, or follows a <c>(</c>, the
/// <c>)</c> of a common table expression's <c>AS (...)</c>, or <c>UNION</c>, <c>INTERSECT</c> or <c>EXCEPT</c> with
/// an optional <c>ALL</c> or <c>DISTINCT</c>.  The <c>VALUES</c> of an <c>INSERT</c> or a <c>REPLACE</c> follows a
/// table's name or a list of columns, and opens nothing.  A whole item is looked for in a select's list alone, never
/// in a constructor's rows.  Parentheses that wrap a use alone, <c>(@p)</c>, are looked through.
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
            else if (token.IsWord("FROM") && frames.Count > 0 && frames[^1].Depth == depth)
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
            || IsWholeItem(tokens, first, last, unitDepth, top);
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
    // quoted name that is not an operator, such as AS, FROM or an alias written without AS.  A constructor's rows are
    // never looked in.
    private static bool IsWholeItem(List<Token> tokens, int first, int last, int unitDepth, Frame? top)
    {
        if (top is not { InList: true, IsConstructor: false } || top.Depth != unitDepth)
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
