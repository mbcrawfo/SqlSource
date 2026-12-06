using System.Threading.Tasks;
using Shouldly;
using SqlSource.DatabaseTests.MySqlFamily.EndToEnd;
using Xunit;

namespace SqlSource.DatabaseTests.MySql.EndToEnd;

// GetAccountInferred of Queries/Accounts.sql, whose parameter no declaration types: MySQL's server types it bigint
// from its context, and the method takes it as a long.  MariaDB's server types no parameter, so the query is MySQL's
// alone.
[Collection(UsesMySql.Name)]
public sealed class InferredParameterTests(MySqlDatabases databases)
{
    [Fact]
    public async Task GetAccountInferred_ServersBigint_ReadsTheAccountByALong()
    {
        await using var connection = EndToEndSources.App(databases);

        var account = await connection.GetAccountInferred(
            new GetAccountInferredParams(2L),
            cancellationToken: TestContext.Current.CancellationToken
        );

        account.ShouldBe(new GetAccountInferredDto(2, "bob"));
    }
}
