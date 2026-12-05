using System.Collections.Generic;
using MySqlConnector;
using SqlSource.DatabaseTests.TestHarness;
using SqlSource.Parsing;

namespace SqlSource.DatabaseTests.MariaDb;

// The MariaDB of the collection UsesMariaDb: the database "fixtures", made once from the describer's fixture schema,
// tests/SqlSource.Tool.Tests/Fixtures/Describers/mariadb/schema.sql.  The linked tests of ../MySqlFamily/ name it
// FamilyDatabases, and read what differs from MySQL through its static members.
public sealed class MariaDbDatabases() : MariaDbContainer(MySqlConnectorFactory.Instance, Images.Image)
{
    public const string Database = "fixtures";

    // The dialect of the engine, by which a test chooses the describer and the flavour.  Static, so that a test with
    // no server reads it.
    internal static SqlDialect Dialect => SqlDialect.MariaDb;

    // The engine's row of images, whose image the container runs.
    internal static EngineImage Images => EngineImage.MariaDb;

    protected override IReadOnlyList<(string Name, IReadOnlyList<string> Scripts)> DatabasesOf(int major, int minor) =>
        [(Database, [DescriberFixtures.MariaDb.Schema])];
}
