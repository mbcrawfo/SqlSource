using System;
using System.Threading.Tasks;
using MySqlConnector;
using Shouldly;
using SqlSource.DatabaseTests.MySqlFamily.Describer;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using Xunit;

namespace SqlSource.DatabaseTests.MariaDb.Describer;

// MariaDB's own number whose message names the connection's account and which a prepare gives: 1959,
// ER_INVALID_ROLE, for SET DEFAULT ROLE of a role the account was never granted, read by an account that may read the
// grant tables.  MySQL gives 1959 no meaning, so the test is MariaDB's alone.  The failure, the run's log and a capture
// of the describe hold neither the account's name nor the "@" of its host.
[Collection(UsesMariaDb.Name)]
public sealed class RoleErrorTests(MariaDbDatabases server)
{
    // The password of the account the test makes.
    private const string Password = "sqlsrc_pw_test";

    [Fact]
    public async Task DescribeAsync_DefaultRoleNeverGranted_GivesTheFixedTextOf1959()
    {
        var user = NewName("sqlsrc_rl");
        var role = NewName("sqlsrc_role");
        await server.ExecuteAsync($"CREATE USER '{user}'@'%' IDENTIFIED BY '{Password}'");
        try
        {
            await server.ExecuteAsync($"CREATE ROLE {role}");
            await server.ExecuteAsync($"GRANT SELECT ON mysql.* TO '{user}'@'%'");
            await server.ExecuteAsync($"GRANT SELECT ON {MariaDbDatabases.Database}.* TO '{user}'@'%'");
            var connection = new MySqlConnectionStringBuilder(server.ConnectionString)
            {
                UserID = user,
                Password = Password,
            }.ConnectionString;

            var failure = await RefusedDescribes.DescribeNamingNothingAsync(
                connection,
                $"SET DEFAULT ROLE {role}",
                user
            );

            failure.ServerLines.ShouldBe([$"Error 1959 (OP000): {ConnectionErrors.AccountNamed}"]);
            failure.Descriptor.Id.ShouldBe("SQLSRC225");
            failure.Step.ShouldBe(DescribeStep.DescribeColumns);
            failure.Help.ShouldBeNull();
        }
        finally
        {
            await server.ExecuteAsync($"DROP ROLE IF EXISTS {role}");
            await server.ExecuteAsync($"DROP USER IF EXISTS '{user}'@'%'");
        }
    }

    // A name of the test's own: the prefix and a GUID, within the 32 characters that MariaDB's tests keep a user to.
    private static string NewName(string prefix) => $"{prefix}_{Guid.NewGuid():N}"[..32];
}
