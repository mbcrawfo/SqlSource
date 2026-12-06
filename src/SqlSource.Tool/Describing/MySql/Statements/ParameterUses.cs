using System;
using System.Collections.Generic;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Describers;

namespace SqlSource.Tool.Describing.MySql.Statements;

/// <summary>One use of a parameter in a statement's text.</summary>
/// <param name="Name">The parameter's name without its prefix, as written.</param>
/// <param name="HasNoContext">Whether the server types the use with a filler, so that its type says nothing.</param>
/// <param name="InSelectList">Whether the innermost <c>SELECT</c> around the use is still in its select list.</param>
internal readonly record struct ParameterUse(string Name, bool HasNoContext, bool InSelectList);

/// <summary>Reads each use of each parameter of a statement, from the lexer's lexemes alone.</summary>
/// <remarks>
/// <para>
/// <c>HasNoContext</c> exists because the server types a use that has no expression around it with a filler:
/// <c>(? IS NULL OR id = ?)</c> gives the first marker a type that is not the column's, so such a use says nothing of
/// the parameter.  The uses it holds are <c>IS NULL</c> and <c>IS NOT NULL</c>, and a whole item of a select list.
/// </para>
/// <para>
/// <c>InSelectList</c> exists because a column computed from a parameter is typed from the marker, which the value
/// sent may not match, so the describer refuses it.  A reader of tokens cannot tell the select list of a subquery of
/// a <c>WHERE</c> from that of a derived table, and so refuses a use in the former too.
/// </para>
/// <para>
/// The words of a text lexeme are runs of letters, digits, <c>_</c> and <c>$</c>; every other character that is not
/// white space is a token of its own.  A quoted lexeme is one token that is neither, and comments and hints are
/// skipped.  A <c>SELECT</c> at a depth of parentheses opens a select list there and replaces one already open at
/// that depth, a <c>FROM</c> at the depth of the innermost select ends its list, and a <c>)</c> that leaves the depth
/// of a select ends the select.  Parentheses that wrap a use alone, <c>(@p)</c>, are looked through.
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

    private sealed record Frame(int Depth, bool InList);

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
                if (frames.Count > 0 && frames[^1].Depth == depth)
                {
                    frames.RemoveAt(frames.Count - 1);
                }

                frames.Add(new Frame(depth, InList: true));
            }
            else if (token.IsWord("FROM") && frames.Count > 0 && frames[^1].Depth == depth)
            {
                frames[^1] = frames[^1] with { InList = false };
            }
        }

        return uses;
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

        return IsNullTest(tokens, last + 1) || IsWholeItem(tokens, first, last, unitDepth, top);
    }

    // The two words after the use are IS NULL, or the three are IS NOT NULL.
    private static bool IsNullTest(List<Token> tokens, int next) =>
        next + 1 < tokens.Count
        && tokens[next].IsWord("IS")
        && (
            tokens[next + 1].IsWord("NULL")
            || (next + 2 < tokens.Count && tokens[next + 1].IsWord("NOT") && tokens[next + 2].IsWord("NULL"))
        );

    // The use is, at the depth of the innermost select, a whole item of that select's list.
    private static bool IsWholeItem(List<Token> tokens, int first, int last, int unitDepth, Frame? top)
    {
        if (top is not { InList: true } || top.Depth != unitDepth || first == 0)
        {
            return false;
        }

        var before = tokens[first - 1];
        if (!before.IsWord("SELECT") && !before.IsPunctuation(","))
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
            || after.IsWord("AS")
            || after.IsWord("FROM");
    }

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
