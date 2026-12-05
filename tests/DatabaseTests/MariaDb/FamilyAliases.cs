// The two names by which the linked tests of ../MySqlFamily/ reach this project's fixture and collection: a linked
// file that named MariaDbDatabases would not compile in MySql.
global using FamilyDatabases = SqlSource.DatabaseTests.MariaDb.MariaDbDatabases;
global using UsesFamily = SqlSource.DatabaseTests.MariaDb.UsesMariaDb;
