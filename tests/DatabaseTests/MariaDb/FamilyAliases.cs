// The two names by which the linked tests of ../MySqlFamily/ reach this project's fixture and collection: a linked
// file that named MariaDbDatabases would not compile in MySql.
// The project's own end-to-end namespace, by which a linked test of ../MySqlFamily/EndToEnd/ calls the methods that the
// generator writes for this project's queries and names their models: the two projects' queries have the same names,
// so the compiler binds each name to the project's own.
global using SqlSource.DatabaseTests.MariaDb.EndToEnd;
global using FamilyDatabases = SqlSource.DatabaseTests.MariaDb.MariaDbDatabases;
global using UsesFamily = SqlSource.DatabaseTests.MariaDb.UsesMariaDb;
