using Xunit;

namespace SqlSource.DatabaseTests.MySql;

// The collection of the tests that need the server.  Its classes share one MySqlDatabases and run one after another, as
// a session describes one query at a time.  The linked tests of ../MySqlFamily/ name it UsesFamily.
[CollectionDefinition(Name)]
public sealed class UsesMySql : ICollectionFixture<MySqlDatabases>
{
    public const string Name = "mysql";
}
