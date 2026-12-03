using System;

namespace SqlSource.Testing;

// How often a text holds a part.
internal static class TextCounts
{
    // The number of times the part occurs in the text, ordinally, counting each match from the end of the last.
    public static int CountOf(string text, string part)
    {
        var count = 0;
        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; )
        {
            count++;
            at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal);
        }

        return count;
    }
}
