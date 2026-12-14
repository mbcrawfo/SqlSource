using System.Collections.Generic;
using MySqlConnector;
using SqlSource.DatabaseTests.TestHarness;
using SqlSource.Parsing;
using SqlSource.Repository;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.MySql;

namespace SqlSource.DatabaseTests.MariaDb;

// The MariaDB of the collection UsesMariaDb: the database "fixtures", made once from the describer's fixture schema,
// tests/SqlSource.Tool.Tests/Fixtures/Describers/mariadb/schema.sql, and the end-to-end database "app", made from the
// schema.sql and seed.sql of EndToEnd/app/, in the order that tools/describe-end-to-end.sh applies them.  The linked
// tests of ../MySqlFamily/ name it FamilyDatabases, and read what differs from MySQL through its static members.
public sealed class MariaDbDatabases() : MariaDbContainer(MySqlConnectorFactory.Instance, Images.Image)
{
    public const string Database = "fixtures";

    // The logical database of the end-to-end queries of EndToEnd/Queries/.
    public const string AppDatabase = "app";

    // The project file, which the end-to-end CheckTests runs "describe --check" on.
    internal static string Project { get; } =
        RepositoryRoot.Path("tests", "DatabaseTests", "MariaDb", "MariaDb.csproj");

    // The folder of the end-to-end queries and their sidecars, whose entries CheckTests counts.
    internal static string Queries { get; } =
        RepositoryRoot.Path("tests", "DatabaseTests", "MariaDb", "EndToEnd", "Queries");

    // The dialect of the engine, by which a test chooses the describer and the flavour.  Static, so that a test with
    // no server reads it.
    internal static SqlDialect Dialect => SqlDialect.MariaDb;

    // The engine's row of images, whose image the container runs.
    internal static EngineImage Images => EngineImage.MariaDb;

    // The folder of the engine's describer fixtures, its schema and its cases.
    internal static DescriberFixtures Fixtures => DescriberFixtures.MariaDb;

    // The engine's name, as an entry and a capture write it.  Not Engine, which names the harness's row of images.
    internal static string EngineName => SidecarValues.Engine.MariaDb;

    // The version a session reads of the image whose registry version is given: VERSION(), which the registry holds
    // as it is.
    internal static string SessionVersionOf(string registered) => registered;

    // Whether the server types a parameter with no declaration: MySQL types one from its context, and MariaDB gives
    // every parameter the type NULL, so one with no declaration is SQLSRC226.
    internal static bool TypesUndeclaredParameters => false;

    // The protocol's type of the column of SELECT id * @factor AS scaled FROM integer_values, DOUBLE, as
    // MySqlFamilyDescribeTests of the tool's unit tests answers "prepare" for the engine.
    internal static int ScaledWireType => 5;

    // The ids of accounts and a table value constructor of one row that holds the parameter p, as the engine writes
    // it: MariaDB writes a row in parentheses alone, and refuses ROW(...).
    internal static string UnionWithAConstructor => "SELECT id FROM accounts UNION VALUES (@p)";

    // An INSERT of the rows of a derived table, a constructor whose one row holds the parameter p as a whole item, as
    // the engine writes it: in parentheses alone.
    internal static string InsertFromAConstructor =>
        "INSERT INTO integer_values (int_value, bigint_value) SELECT * FROM (VALUES (@p, 1)) AS d";

    // What an account that may set the definer prepares a view whose definer was dropped as, on a server of this major:
    // the shared error of a definer that does not exist from 10.11 to 11.8, and MariaDB's own error of a definer that
    // is not valid on 12.3.
    internal static (int Number, string Text) DefinerGoneOf(int major) =>
        major >= 12 ? (1446, ConnectionErrors.DefinerRefused) : (1449, ConnectionErrors.DefinerMissing);

    protected override IReadOnlyList<(string Name, IReadOnlyList<string> Scripts)> DatabasesOf(int major, int minor) =>
        [
            (Database, [Fixtures.Schema]),
            (AppDatabase, EndToEndFiles.SchemaAndSeed(EndToEndEngine.MariaDb, AppDatabase)),
        ];
}
