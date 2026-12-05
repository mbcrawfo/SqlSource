using Shouldly;
using SqlSource.Generation.Types.Drivers;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Generation.Types.Drivers;

public sealed class ReferencedDriversTests
{
    private static readonly ReferencedDrivers Drivers = new(
        new NpgsqlProbe(true, true, false, null),
        new SqlClientProbe(true, true, false, null),
        new MySqlConnectorProbe(true)
    );

    [Fact]
    public void Of_PostgreSql_IsNpgsqlsProbe() => Drivers.Of(DatabaseEngine.PostgreSql).ShouldBeSameAs(Drivers.Npgsql);

    [Fact]
    public void Of_SqlServer_IsSqlClientsProbe() =>
        Drivers.Of(DatabaseEngine.SqlServer).ShouldBeSameAs(Drivers.SqlClient);

    // MySqlConnector is the driver of both engines of the family.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void Of_MySqlFamily_IsMySqlConnectorsProbe(int engine) =>
        Drivers.Of((DatabaseEngine)engine).ShouldBeSameAs(Drivers.MySqlConnector);
}
