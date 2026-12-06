using System.Collections.Generic;
using MySqlConnector;
using SqlSource.DatabaseTests.TestHarness;
using SqlSource.Parsing;
using SqlSource.Snapshot;

namespace SqlSource.DatabaseTests.MySql;

// The MySQL of the collection UsesMySql: the database "fixtures", made once from the describer's fixture schema,
// tests/SqlSource.Tool.Tests/Fixtures/Describers/mysql/schema.sql.  The linked tests of ../MySqlFamily/ name it
// FamilyDatabases, and read what differs from MariaDB through its static members.
public sealed class MySqlDatabases() : MySqlContainer(MySqlConnectorFactory.Instance, Images.Image)
{
    public const string Database = "fixtures";

    // The dialect of the engine, by which a test chooses the describer and the flavour.  Static, so that a test with
    // no server reads it.
    internal static SqlDialect Dialect => SqlDialect.MySql;

    // The engine's row of images, whose image the container runs.
    internal static EngineImage Images => EngineImage.MySql;

    // The folder of the engine's describer fixtures, its schema and its cases.
    internal static DescriberFixtures Fixtures => DescriberFixtures.MySql;

    // The engine's name, as an entry and a capture write it.  Not Engine, which names the harness's row of images.
    internal static string EngineName => SidecarValues.Engine.MySql;

    // The version a session reads of the image whose registry version is given: VERSION(), which leaves out the
    // hotfix part of the tag that the registry holds, 9.7.4 of 9.7.4.1.
    internal static string SessionVersionOf(string registered) => string.Join('.', registered.Split('.')[..3]);

    protected override IReadOnlyList<(string Name, IReadOnlyList<string> Scripts)> DatabasesOf(int major, int minor) =>
        [(Database, [Fixtures.Schema])];
}
