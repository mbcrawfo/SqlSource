using System.Globalization;

namespace SqlSource.Snapshot;

/// <summary>
/// The revision of each engine's describer: what an entry's <c>describerRevision</c> is compared with to tell whether
/// the entry is current.  Raise an engine's revision when its describer starts to write something different, as
/// <c>docs/architecture/sidecar-format.md#describer-revision</c> says.
/// </summary>
internal static class DescriberRevisions
{
    /// <summary>The revision of the PostgreSQL describer.</summary>
    public const int Postgres = 1;

    /// <summary>The revision of the SQL Server describer.</summary>
    public const int SqlServer = 1;

    /// <summary>
    /// The release whose describer is revision 1: an entry without a <c>describerRevision</c> that a tool of this
    /// release or a later one wrote is read as revision 1.
    /// </summary>
    public const string FirstRevisedRelease = "0.2.1";

    /// <summary>
    /// The revision of an entry that has no <c>describerRevision</c>, from the <paramref name="toolVersion" /> that
    /// wrote it: 1 when its <c>major.minor.patch</c> prefix, before any <c>-</c> or <c>+</c>, is that of
    /// <see cref="FirstRevisedRelease" /> or later, compared part by part as numbers, and 0 when it is earlier or is no
    /// such version.  An entry of revision 0 is never current, since every engine's revision is at least 1.
    /// </summary>
    public static int OfUnrevised(string toolVersion)
    {
        var released =
            TryParse(toolVersion, out var version)
            && TryParse(FirstRevisedRelease, out var first)
            && Compare(version, first) >= 0;
        return released ? 1 : 0;
    }

    /// <summary>
    /// The current revision of the describer of <paramref name="engine" />, or null for an engine it does not know.
    /// </summary>
    public static int? Of(string engine) =>
        engine switch
        {
            SidecarValues.Engine.Postgres => Postgres,
            SidecarValues.Engine.SqlServer => SqlServer,
            _ => null,
        };

    // Exactly three numeric parts before any '-' or '+'.
    private static bool TryParse(string text, out int[] parts)
    {
        var end = text.IndexOfAny(['-', '+']);
        var fields = (end < 0 ? text : text.Substring(0, end)).Split('.');
        parts = new int[fields.Length];
        if (fields.Length != 3)
        {
            return false;
        }

        for (var i = 0; i < fields.Length; i++)
        {
            if (!int.TryParse(fields[i], NumberStyles.None, CultureInfo.InvariantCulture, out parts[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static int Compare(int[] left, int[] right)
    {
        for (var i = 0; i < left.Length; i++)
        {
            if (left[i] != right[i])
            {
                return left[i].CompareTo(right[i]);
            }
        }

        return 0;
    }
}
