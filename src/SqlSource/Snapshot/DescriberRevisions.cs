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

    /// <summary>The revision an entry that has no <c>describerRevision</c> is read as.</summary>
    public const int Absent = 1;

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
}
