using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.EndToEnd;

// The queries of EndToEnd/Queries/Accounts.sql, run through their generated methods on the seed of "app": the methods
// of the project's own AccountQueries, which FamilyAliases.cs brings into scope, so that one test runs both engines'.
// Each method is given a closed connection, which it opens and closes again.
[Collection(UsesFamily.Name)]
public sealed class AccountQueryTests(FamilyDatabases databases)
{
    // The seed's three accounts; the third has no email and no notes.
    private static readonly ListAccountsDto[] Accounts =
    [
        new(1, "alice", "alice@example.com", "ALICE001", "The first account."),
        new(2, "bob", "bob@example.com", "BOB00002", "The second account."),
        new(3, "carol", null, "CAROL003", null),
    ];

    [Fact]
    public async Task ListAccounts_Seed_ReadsEveryAccountWithItsNulls()
    {
        await using var connection = EndToEndSources.App(databases);

        var accounts = await connection.ListAccounts(cancellationToken: TestContext.Current.CancellationToken);

        accounts.ShouldBe(Accounts);
    }

    [Fact]
    public async Task GetAccount_DeclaredInt_ReadsTheOneAccount()
    {
        await using var connection = EndToEndSources.App(databases);

        var account = await connection.GetAccount(
            new GetAccountParams(3),
            cancellationToken: TestContext.Current.CancellationToken
        );

        account.ShouldBe(new GetAccountDto(3, "carol", null));
    }

    [Fact]
    public async Task FindAccountsByName_DeclaredVarchar_ReadsTheAccountsOfTheName()
    {
        await using var connection = EndToEndSources.App(databases);

        var accounts = await connection.FindAccountsByName(
            new FindAccountsByNameParams("bob"),
            cancellationToken: TestContext.Current.CancellationToken
        );

        accounts.ShouldBe([new FindAccountsByNameDto(2, "bob")]);
    }

    // The statement writes each name as it was, so the seed that the other tests read is unchanged.
    [Fact]
    public async Task TouchAccount_StatementWithoutRows_LeavesTheSeedAsItWas()
    {
        await using var connection = EndToEndSources.App(databases);

        await connection.TouchAccount(
            new TouchAccountParams(1),
            cancellationToken: TestContext.Current.CancellationToken
        );

        var accounts = await connection.ListAccounts(cancellationToken: TestContext.Current.CancellationToken);
        accounts.ShouldBe(Accounts);
    }
}
