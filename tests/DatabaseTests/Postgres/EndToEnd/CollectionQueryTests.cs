using System.Collections.Immutable;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace SqlSource.DatabaseTests.Postgres.EndToEnd;

// The two immutable lists of Queries/Collections.sql, which read their rows through no row buffer, run on the seed of
// "app" through the methods that CollectionQueries gets, each returning the three accounts in the collection type of
// its marker.  One gives the method an open connection and the other a closed one, which the method opens.  What the
// types that read through the row buffer return is held by RowBufferQueryTests, and the types that every method of the
// file declares are read by MethodShapeTests.
[Collection(UsesPostgres.Name)]
public sealed class CollectionQueryTests(PostgresDatabases postgres)
{
    // The seed's three accounts.
    private static readonly CollectedAccount[] Accounts = [new(1, "alice"), new(2, "bob"), new(3, "carol")];

    [Fact]
    public async Task ListAsImmutableList_EveryAccount_ReturnsAnImmutableList()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = await source.OpenConnectionAsync(token);

        var accounts = await connection.ListAsImmutableList(cancellationToken: token);

        accounts.ShouldBe(Accounts);
    }

    [Fact]
    public async Task ListAsIImmutableList_EveryAccount_ReturnsAnIImmutableList()
    {
        var token = TestContext.Current.CancellationToken;
        await using var source = EndToEndSources.App(postgres);
        await using var connection = source.CreateConnection();

        var accounts = await connection.ListAsIImmutableList(cancellationToken: token);

        accounts.ShouldBeOfType<ImmutableList<CollectedAccount>>().ShouldBe(Accounts);
    }
}
