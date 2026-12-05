using SqlSource.Parsing;
using SqlSource.Settings;
using SqlSource.Tool.Bundles.Renaming.Postgres;
using SqlSource.Tool.Bundles.Renaming.SqlServer;

namespace SqlSource.Tool.Bundles.Renaming;

/// <summary>The engine's part of the renaming, for each engine.</summary>
internal static class EngineRenamings
{
    /// <summary>The part of the engine.</summary>
    public static IEngineRenaming For(DatabaseEngine engine) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => PostgresRenaming.Instance,
            DatabaseEngine.SqlServer => SqlServerRenaming.Instance,
            DatabaseEngine.MySql or DatabaseEngine.MariaDb => throw UnreleasedEngines.FilledBy("4-2"),
            _ => throw UnexpectedEnumValueException.Of(engine),
        };
}
