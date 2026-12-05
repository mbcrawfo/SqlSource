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

    /// <summary>The revision of the MySQL describer, which stays 1 until the engine is released.</summary>
    public const int MySql = 1;

    /// <summary>The revision of the MariaDB describer, which stays 1 until the engine is released.</summary>
    public const int MariaDb = 1;

    /// <summary>
    /// The release whose describer is revision 1: an entry without a <c>describerRevision</c> that a tool of this
    /// release or a later one wrote is read as revision 1.
    /// </summary>
    public const string FirstRevisedRelease = "0.2.1";

    // The parts of FirstRevisedRelease, which DescriberRevisionsTests ties to it.
    internal const int FirstMajor = 0;
    internal const int FirstMinor = 2;
    internal const int FirstPatch = 1;

    /// <summary>
    /// The revision of an entry that has no <c>describerRevision</c>, from the <paramref name="toolVersion" /> that
    /// wrote it: 1 when its <c>major.minor.patch</c> prefix, before any <c>-</c> or <c>+</c>, is that of
    /// <see cref="FirstRevisedRelease" /> or later, compared part by part as numbers, and 0 when it is earlier or is no
    /// such version.  An entry of revision 0 is never current, since every engine's revision is at least 1.
    /// </summary>
    public static int OfUnrevised(string toolVersion) =>
        TryParse(toolVersion, out var major, out var minor, out var patch)
        && (major, minor, patch).CompareTo((FirstMajor, FirstMinor, FirstPatch)) >= 0
            ? 1
            : 0;

    /// <summary>
    /// The current revision of the describer of <paramref name="engine" />, or null for an engine it does not know.
    /// An engine not yet released has its revision only when <paramref name="unreleased" />, and is otherwise as an
    /// engine this version does not know, so that an entry a person wrote with its name is read as it was before it.
    /// </summary>
    /// <param name="engine">The entry's engine.</param>
    /// <param name="unreleased">
    /// Whether the entry is asked for a file whose engine is one the switch of the unreleased engines holds, which only
    /// a file that a gate let through with the switch on has.  The switch's type is of <c>Parsing/</c>, which
    /// <c>Snapshot/</c> does not name, so it is a <see cref="bool" />, and it has no default.
    /// </param>
    public static int? Of(string engine, bool unreleased)
    {
        // IDE0072 fails the build here for a member of SidecarEngine that this switch does not name.
        var member = SidecarEngines.Of(engine);
        return member switch
        {
            SidecarEngine.Postgres => Postgres,
            SidecarEngine.SqlServer => SqlServer,
            SidecarEngine.MySql => unreleased ? MySql : null,
            SidecarEngine.MariaDb => unreleased ? MariaDb : null,
            SidecarEngine.Other => null,
            _ => throw UnexpectedEnumValueException.Of(member),
        };
    }

    // Exactly three numeric parts before any '-' or '+', read in place so that a read allocates nothing: digits only
    // (no sign, no space), and a part too large for an int is no number, as int.TryParse with NumberStyles.None has it.
    private static bool TryParse(string text, out int major, out int minor, out int patch)
    {
        var length = 0;
        while (length < text.Length && text[length] is not ('-' or '+'))
        {
            length++;
        }

        var index = 0;
        patch = 0;
        minor = 0;
        return Number(text, length, ref index, out major)
            && Separator(text, length, ref index)
            && Number(text, length, ref index, out minor)
            && Separator(text, length, ref index)
            && Number(text, length, ref index, out patch)
            && index == length;
    }

    private static bool Separator(string text, int length, ref int index)
    {
        if (index >= length || text[index] != '.')
        {
            return false;
        }

        index++;
        return true;
    }

    // Reads the digits at index, and stops at the first character that is not one; there must be at least one.
    private static bool Number(string text, int length, ref int index, out int value)
    {
        value = 0;
        var start = index;
        while (index < length && text[index] is >= '0' and <= '9')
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
