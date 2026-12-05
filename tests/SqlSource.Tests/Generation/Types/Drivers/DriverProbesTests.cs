using Shouldly;
using SqlSource.Generation.Types.Drivers;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Generation.Types.Drivers;

public sealed class DriverProbesTests
{
    [Fact]
    public void Of_EachEngine_IsItsDriversProbe()
    {
        var npgsql = new NpgsqlProbe(true, true, false, null);
        var sqlClient = new SqlClientProbe(true, true, false, null);

        DriverProbes.Of(DatabaseEngine.PostgreSql, npgsql, sqlClient).ShouldBeSameAs(npgsql);
        DriverProbes.Of(DatabaseEngine.SqlServer, npgsql, sqlClient).ShouldBeSameAs(sqlClient);
    }

    // No probe reads MySqlConnector until unit 1-2, so a query of MySQL or MariaDB has a driver that is never
    // referenced, below no floor, and finds nothing.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void Of_MySqlFamily_IsTheUnreferencedProbe(int engine)
    {
        var probe = DriverProbes.Of(
            (DatabaseEngine)engine,
            new NpgsqlProbe(true, true, false, null),
            new SqlClientProbe(true, true, false, null)
        );

        probe.ShouldBeSameAs(UnreferencedDriverProbe.Instance);
        probe.Referenced.ShouldBeFalse();
        probe.IsBelowTheFloor.ShouldBeFalse();
        probe.Findings.ShouldBeEmpty();
    }
}
