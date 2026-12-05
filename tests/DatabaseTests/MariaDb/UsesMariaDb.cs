using Xunit;

namespace SqlSource.DatabaseTests.MariaDb;

// The collection of the tests that need the server.  Its classes share one MariaDbDatabases and run one after another,
// as a session describes one query at a time.  The linked tests of ../MySqlFamily/ name it UsesFamily.
[CollectionDefinition(Name)]
public sealed class UsesMariaDb : ICollectionFixture<MariaDbDatabases>
{
    public const string Name = "mariadb";
}
