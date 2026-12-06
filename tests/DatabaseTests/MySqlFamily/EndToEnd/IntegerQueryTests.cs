using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.EndToEnd;

// The query of EndToEnd/Queries/Integers.sql, run through its generated method on the seed of "app": each integer
// type, signed and unsigned, read as its C# type at its largest value, and a row of nulls.
[Collection(UsesFamily.Name)]
public sealed class IntegerQueryTests(FamilyDatabases databases)
{
    [Fact]
    public async Task ListIntegerValues_Seed_ReadsEachTypeAtItsLargestValueAndARowOfNulls()
    {
        await using var connection = EndToEndSources.App(databases);

        var rows = await connection.ListIntegerValues(cancellationToken: TestContext.Current.CancellationToken);

        rows.ShouldBe([
            new ListIntegerValuesDto(
                1,
                sbyte.MaxValue,
                byte.MaxValue,
                short.MaxValue,
                ushort.MaxValue,
                8_388_607,
                16_777_215u,
                int.MaxValue,
                uint.MaxValue,
                long.MaxValue,
                ulong.MaxValue
            ),
            new ListIntegerValuesDto(2, null, null, null, null, null, null, null, null, null, null),
        ]);
    }
}
