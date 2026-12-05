// The two names by which the linked tests of ../MySqlFamily/ reach this project's fixture and collection: a linked
// file that named MySqlDatabases would not compile in MariaDb.
global using FamilyDatabases = SqlSource.DatabaseTests.MySql.MySqlDatabases;
global using UsesFamily = SqlSource.DatabaseTests.MySql.UsesMySql;
