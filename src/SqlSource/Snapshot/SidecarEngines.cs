namespace SqlSource.Snapshot;

/// <summary>Reads the name of an entry's engine.</summary>
internal static class SidecarEngines
{
    /// <summary>
    /// The member of <paramref name="engine" />, compared ordinally, or <see cref="SidecarEngine.Other" /> for a name
    /// that <see cref="SidecarValues.Engine" /> does not hold.  The name comes from a file, so this is the one place
    /// where a name with no arm has an answer, and it never throws.
    /// </summary>
    public static SidecarEngine Of(string engine) =>
        engine switch
        {
            SidecarValues.Engine.Postgres => SidecarEngine.Postgres,
            SidecarValues.Engine.SqlServer => SidecarEngine.SqlServer,
            SidecarValues.Engine.MySql => SidecarEngine.MySql,
            SidecarValues.Engine.MariaDb => SidecarEngine.MariaDb,
            _ => SidecarEngine.Other,
        };
}
