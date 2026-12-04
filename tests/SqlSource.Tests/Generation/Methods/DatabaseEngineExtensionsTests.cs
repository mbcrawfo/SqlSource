using System;
using Shouldly;
using SqlSource.Generation.Methods;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Generation.Methods;

public sealed class DatabaseEngineExtensionsTests
{
    [Theory]
    [InlineData((int)DatabaseEngine.PostgreSql, (int)MethodEngines.Postgres)]
    [InlineData((int)DatabaseEngine.SqlServer, (int)MethodEngines.SqlServer)]
    public void ToMethodEngines_EachEngine_IsItsFlag(int engine, int expected) =>
        ((DatabaseEngine)engine).ToMethodEngines().ShouldBe((MethodEngines)expected);

    [Theory]
    [InlineData((int)DatabaseEngine.PostgreSql, "Npgsql")]
    [InlineData((int)DatabaseEngine.SqlServer, "Microsoft.Data.SqlClient")]
    public void DriverName_EachEngine_IsItsDriversPackage(int engine, string expected) =>
        ((DatabaseEngine)engine).DriverName().ShouldBe(expected);

    [Theory]
    [InlineData((int)DatabaseEngine.PostgreSql, "global::Npgsql.NpgsqlConnection")]
    [InlineData((int)DatabaseEngine.SqlServer, "global::Microsoft.Data.SqlClient.SqlConnection")]
    public void ConnectionTypeText_Engine_IsTheDriversConnection(int engine, string expected) =>
        ((DatabaseEngine)engine).ConnectionTypeText().ShouldBe(expected);

    // The levels Npgsql has no SET TRANSACTION ISOLATION LEVEL answer for are read uncommitted and snapshot; SQL
    // Server has every one.
    public static TheoryData<int, int, bool> Isolations()
    {
        var data = new TheoryData<int, int, bool>();
        foreach (var engine in DatabaseEngines.All)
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

    [Theory]
    [InlineData((int)DatabaseEngine.PostgreSql, "Npgsql")]
    [InlineData((int)DatabaseEngine.SqlServer, "Microsoft.Data.SqlClient")]
    public void DriverNamespace_EachEngine_IsItsDriversNamespace(int engine, string expected) =>
        ((DatabaseEngine)engine).DriverNamespace().ShouldBe(expected);
}
