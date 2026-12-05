using Shouldly;
using SqlSource.Generation.Methods;
using SqlSource.Generation.Types.Drivers;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Generation.Methods;

public sealed class MethodDriversTests
{
    [Theory]
    [InlineData(false, false, (int)DatabaseEngine.PostgreSql, false)]
    [InlineData(false, false, (int)DatabaseEngine.SqlServer, false)]
    [InlineData(false, true, (int)DatabaseEngine.PostgreSql, false)]
    [InlineData(false, true, (int)DatabaseEngine.SqlServer, true)]
    [InlineData(true, false, (int)DatabaseEngine.PostgreSql, true)]
    [InlineData(true, false, (int)DatabaseEngine.SqlServer, false)]
    [InlineData(true, true, (int)DatabaseEngine.PostgreSql, true)]
    [InlineData(true, true, (int)DatabaseEngine.SqlServer, true)]
    public void Allows_EachEngine_IsItsDriversFlag(bool postgres, bool sqlServer, int engine, bool expected) =>
        new MethodDrivers(
            PerEngine.Only(DatabaseEngine.PostgreSql, postgres).With(DatabaseEngine.SqlServer, sqlServer),
            false
        )
            .Allows((DatabaseEngine)engine)
            .ShouldBe(expected);

    // Each engine's methods are allowed by its own driver alone, referenced and not below the floor: MySqlConnector
    // for both engines of the family.
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    public void Of_EachDriver_AllowsItsEnginesAlone(bool npgsql, bool sqlClient, bool mySqlConnector)
    {
        var drivers = MethodDrivers.Of(
            new ReferencedDrivers(
                new NpgsqlProbe(npgsql, npgsql, false, null),
                new SqlClientProbe(sqlClient, sqlClient, false, null),
                new MySqlConnectorProbe(mySqlConnector)
            ),
            new LibraryProbe(false, false, null)
        );

        drivers.Allows(DatabaseEngine.PostgreSql).ShouldBe(npgsql);
        drivers.Allows(DatabaseEngine.SqlServer).ShouldBe(sqlClient);
        drivers.Allows(DatabaseEngine.MySql).ShouldBe(mySqlConnector);
        drivers.Allows(DatabaseEngine.MariaDb).ShouldBe(mySqlConnector);
    }

    // A driver below the floor allows no method of its engine.
    [Fact]
    public void Of_DriversBelowTheFloor_AllowNoMethod()
    {
        var drivers = MethodDrivers.Of(
            new ReferencedDrivers(
                new NpgsqlProbe(true, false, false, null),
                new SqlClientProbe(true, false, false, null),
                new MySqlConnectorProbe(true)
            ),
            new LibraryProbe(false, false, null)
        );

        drivers.Allows(DatabaseEngine.PostgreSql).ShouldBeFalse();
        drivers.Allows(DatabaseEngine.SqlServer).ShouldBeFalse();
        drivers.Allows(DatabaseEngine.MySql).ShouldBeTrue();
    }

    // Npgsql 10 is a target of its own for a library's converters.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Of_Npgsql10_SetsPostgresAtLeast10(bool atLeast10, bool expected) =>
        MethodDrivers
            .Of(
                new ReferencedDrivers(
                    new NpgsqlProbe(true, true, atLeast10, null),
                    new SqlClientProbe(false, false, false, null),
                    new MySqlConnectorProbe(false)
                ),
                new LibraryProbe(false, false, null)
            )
            .PostgresAtLeast10.ShouldBe(expected);

    // SQL Server's spatial read path needs NetTopologySuite and its reader and writer of SQL Server's bytes.
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Of_NetTopologySuiteAndSqlServerBytes_SetsSqlServerSpatial(
        bool netTopologySuite,
        bool sqlServerBytes,
        bool expected
    ) =>
        MethodDrivers
            .Of(
                new ReferencedDrivers(
                    new NpgsqlProbe(false, false, false, null),
                    new SqlClientProbe(true, true, false, null),
                    new MySqlConnectorProbe(false)
                ),
                new LibraryProbe(false, false, null, NetTopologySuite: netTopologySuite, SqlServerBytes: sqlServerBytes)
            )
            .SqlServerSpatial.ShouldBe(expected);
}
