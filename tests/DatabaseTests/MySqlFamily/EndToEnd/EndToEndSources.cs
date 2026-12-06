using MySqlConnector;

namespace SqlSource.DatabaseTests.MySqlFamily.EndToEnd;

// The connections that the tests run the end-to-end queries on, through the generated methods.  A test disposes the
// connection it is given, which a method opens and closes again.
internal static class EndToEndSources
{
    public static MySqlConnection App(FamilyDatabases databases) =>
        new(databases.ConnectionStringOf(FamilyDatabases.AppDatabase));
}
