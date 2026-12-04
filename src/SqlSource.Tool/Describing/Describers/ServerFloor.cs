using System;
using System.Globalization;

namespace SqlSource.Tool.Describing.Describers;

/// <summary>
/// The oldest server a describer supports: a major, or a major and further numbers, such as <c>14</c> or
/// <c>8.4</c>.  An engine's session holds one and refuses a server that it <see cref="Excludes" />.
/// </summary>
internal sealed class ServerFloor
{
    private readonly int[] _parts;

    /// <summary>A floor of the numbers given, from the major on.</summary>
    /// <param name="parts">One number or more, none negative.</param>
    /// <exception cref="ArgumentException">No number is given.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A number is negative.</exception>
    public ServerFloor(params int[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        if (parts.Length == 0)
        {
            throw new ArgumentException("A floor has one number or more.", nameof(parts));
        }

        if (Array.Find(parts, static part => part < 0) is var negative and < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(parts), negative, "A floor's numbers are not negative.");
        }

        _parts = [.. parts];
    }

    /// <summary>
    /// Whether a server of <paramref name="version" /> is below the floor.  The version is read from its start as
    /// ASCII digits separated by single dots, and compared number by number with the floor's: the first that differs
    /// decides.  It is not below when every number is equal, nor when the version gives no number where the floor
    /// has one, since the tool cannot tell what it is: a version that starts with no digit, ends before the floor
    /// does, or holds a number too large for an <see cref="int" />.
    /// </summary>
    /// <param name="version">The version the server reported, such as <c>18.6</c> or <c>10.6.18-MariaDB</c>.</param>
    public bool Excludes(string version)
    {
        var index = 0;
        for (var part = 0; part < _parts.Length; part++)
        {
            if (part > 0)
            {
                if (index >= version.Length || version[index] != '.')
                {
                    return false;
                }

                index++;
            }

            if (!TryReadNumber(version, ref index, out var number))
            {
                return false;
            }

            if (number != _parts[part])
            {
                return number < _parts[part];
            }
        }

        return false;
    }

    /// <summary>The floor as a version is written, its numbers joined by dots: <c>14</c>, <c>8.4</c>.</summary>
    public override string ToString() =>
        string.Join('.', Array.ConvertAll(_parts, static part => part.ToString(CultureInfo.InvariantCulture)));

    // Reads the ASCII digits at index, at least one, into a number that an int holds.
    private static bool TryReadNumber(string text, ref int index, out int value)
    {
        value = 0;
        var start = index;
        while (index < text.Length && text[index] is >= '0' and <= '9')
        {
            var digit = text[index] - '0';
            if (value > (int.MaxValue - digit) / 10)
            {
                return false;
            }

            value = (value * 10) + digit;
            index++;
        }

        return index > start;
    }
}
