using System;
using System.Linq;
using Shouldly;
using SqlSource.Generation.Methods;
using SqlSource.Parsing;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Generation.Methods;

public sealed class DatabaseEngineExtensionsTests
{
    [Theory]
    [InlineData((int)DatabaseEngine.PostgreSql, (int)MethodEngines.Postgres)]
    [InlineData((int)DatabaseEngine.SqlServer, (int)MethodEngines.SqlServer)]
    [InlineData((int)DatabaseEngine.MySql, (int)MethodEngines.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb, (int)MethodEngines.MariaDb)]
    public void ToMethodEngines_EachEngine_IsItsFlag(int engine, int expected) =>
        ((DatabaseEngine)engine).ToMethodEngines().ShouldBe((MethodEngines)expected);

    [Theory]
    [InlineData((int)DatabaseEngine.PostgreSql, "Npgsql")]
    [InlineData((int)DatabaseEngine.SqlServer, "Microsoft.Data.SqlClient")]
    [InlineData((int)DatabaseEngine.MySql, "MySqlConnector")]
    [InlineData((int)DatabaseEngine.MariaDb, "MySqlConnector")]
    public void DriverName_EachEngine_IsItsDriversPackage(int engine, string expected) =>
        ((DatabaseEngine)engine).DriverName().ShouldBe(expected);

    [Theory]
    [InlineData((int)DatabaseEngine.PostgreSql, "global::Npgsql.NpgsqlConnection")]
    [InlineData((int)DatabaseEngine.SqlServer, "global::Microsoft.Data.SqlClient.SqlConnection")]
    [InlineData((int)DatabaseEngine.MySql, "global::MySqlConnector.MySqlConnection")]
    [InlineData((int)DatabaseEngine.MariaDb, "global::MySqlConnector.MySqlConnection")]
    public void ConnectionTypeText_Engine_IsTheDriversConnection(int engine, string expected) =>
        ((DatabaseEngine)engine).ConnectionTypeText().ShouldBe(expected);

    [Theory]
    [InlineData((int)DatabaseEngine.PostgreSql, "PostgreSQL")]
    [InlineData((int)DatabaseEngine.SqlServer, "SQL Server")]
    [InlineData((int)DatabaseEngine.MySql, "MySQL")]
    [InlineData((int)DatabaseEngine.MariaDb, "MariaDB")]
    public void DatabaseName_EachEngine_IsItsNameInAMessage(int engine, string expected) =>
        ((DatabaseEngine)engine).DatabaseName().ShouldBe(expected);

    // The levels Npgsql has no SET TRANSACTION ISOLATION LEVEL answer for are read uncommitted and snapshot; SQL
    // Server has every one.  The engines whose arm is stubbed are apart, below, until their unit fills it.
    public static TheoryData<int, int, bool> Isolations()
    {
        var data = new TheoryData<int, int, bool>();
        foreach (var engine in DatabaseEngines.All.Where(engine => !UnreleasedEngines.Holds(engine)))
        {
            foreach (var mode in Enum.GetValues<TransactionMode>())
            {
                data.Add(
                    (int)engine,
                    (int)mode,
                    engine == DatabaseEngine.PostgreSql
                        && mode is TransactionMode.ReadUncommitted or TransactionMode.Snapshot
                );
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Isolations))]
    public void RefusesIsolation_EngineAndMode_IsPostgresWithReadUncommittedOrSnapshot(
        int engine,
        int mode,
        bool expected
    ) => ((DatabaseEngine)engine).RefusesIsolation((TransactionMode)mode).ShouldBe(expected);

    // Unit 3-3 decides the isolation of MySQL and MariaDB.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void RefusesIsolation_StubbedEngine_ThrowsNamingUnit3To3(int engine)
    {
        foreach (var mode in Enum.GetValues<TransactionMode>())
        {
            Should
                .Throw<NotSupportedException>(() => ((DatabaseEngine)engine).RefusesIsolation(mode))
                .Message.ShouldContain("unit 3-3 ");
        }
    }

    [Theory]
    [InlineData((int)DatabaseEngine.PostgreSql, "Npgsql")]
    [InlineData((int)DatabaseEngine.SqlServer, "Microsoft.Data.SqlClient")]
    // Null until unit 3-5, so that a MySqlConnector. type stays no driver's.
    [InlineData((int)DatabaseEngine.MySql, null)]
    [InlineData((int)DatabaseEngine.MariaDb, null)]
    public void DriverNamespace_EachEngine_IsItsDriversNamespace(int engine, string? expected) =>
        ((DatabaseEngine)engine).DriverNamespace().ShouldBe(expected);
}
