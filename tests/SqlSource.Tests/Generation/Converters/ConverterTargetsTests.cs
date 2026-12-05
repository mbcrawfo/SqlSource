using System;
using System.Linq;
using Shouldly;
using SqlSource.Generation.Converters;
using SqlSource.Generation.Methods;
using SqlSource.Settings;
using SqlSource.Settings.Libraries;
using Xunit;

namespace SqlSource.Tests.Generation.Converters;

public sealed class ConverterTargetsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Of_SqlServer_IsSqlServer(bool npgsqlAtLeast10) =>
        ConverterTargetsExtensions
            .Of(DatabaseEngine.SqlServer, DriversWith(npgsqlAtLeast10))
            .ShouldBe(ConverterTargets.SqlServer);

    [Fact]
    public void Of_PostgresBefore10_IsNpgsqlBefore10() =>
        ConverterTargetsExtensions
            .Of(DatabaseEngine.PostgreSql, DriversWith(false))
            .ShouldBe(ConverterTargets.NpgsqlBefore10);

    [Fact]
    public void Of_Postgres10_IsNpgsql10() =>
        ConverterTargetsExtensions.Of(DatabaseEngine.PostgreSql, DriversWith(true)).ShouldBe(ConverterTargets.Npgsql10);

    [Fact]
    public void AllOf_PostgreSql_IsBothNpgsqlTargets() =>
        ConverterTargetsExtensions
            .AllOf(DatabaseEngine.PostgreSql)
            .ShouldBe(ConverterTargets.NpgsqlBefore10 | ConverterTargets.Npgsql10);

    [Fact]
    public void AllOf_SqlServer_IsSqlServer() =>
        ConverterTargetsExtensions.AllOf(DatabaseEngine.SqlServer).ShouldBe(ConverterTargets.SqlServer);

    // MySqlConnector serves MySQL and MariaDB alike.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void AllOf_MySqlFamily_IsMySqlConnector(int engine) =>
        ConverterTargetsExtensions.AllOf((DatabaseEngine)engine).ShouldBe(ConverterTargets.MySqlConnector);

    [Theory]
    [InlineData((int)DatabaseEngine.MySql, false)]
    [InlineData((int)DatabaseEngine.MySql, true)]
    [InlineData((int)DatabaseEngine.MariaDb, false)]
    [InlineData((int)DatabaseEngine.MariaDb, true)]
    public void Of_MySqlFamily_IsMySqlConnector(int engine, bool npgsqlAtLeast10) =>
        ConverterTargetsExtensions
            .Of((DatabaseEngine)engine, DriversWith(npgsqlAtLeast10))
            .ShouldBe(ConverterTargets.MySqlConnector);

    public static TheoryData<int> SingleTargets() =>
        [.. Enum.GetValues<ConverterTargets>().Where(target => target != ConverterTargets.None).Select(t => (int)t)];

    [Theory]
    [MemberData(nameof(SingleTargets))]
    public void All_EveryMemberButNone_IsOneBitInSomeEnginesSet(int value)
    {
        var target = (ConverterTargets)value;
        ((int)target & ((int)target - 1)).ShouldBe(0);
        (target & ConverterTargetsExtensions.All).ShouldBe(target);
        DatabaseEngines.All.ShouldContain(engine => (ConverterTargetsExtensions.AllOf(engine) & target) == target);
    }

    public static TheoryData<int, bool> EnginesAndDrivers()
    {
        var data = new TheoryData<int, bool>();
        foreach (var engine in DatabaseEngines.All)
        {
            data.Add((int)engine, false);
            data.Add((int)engine, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EnginesAndDrivers))]
    public void Of_EachEngine_IsOneBitInsideItsSet(int engineValue, bool npgsqlAtLeast10)
    {
        var engine = (DatabaseEngine)engineValue;
        var target = ConverterTargetsExtensions.Of(engine, DriversWith(npgsqlAtLeast10));

        ((int)target & ((int)target - 1)).ShouldBe(0);
        target.ShouldNotBe(ConverterTargets.None);
        (target & ConverterTargetsExtensions.AllOf(engine)).ShouldBe(target);
    }

    [Fact]
    public void SlotOf_EveryMemberButNone_IsDistinctAndBelowSlotCount()
    {
        var slots = Enum.GetValues<ConverterTargets>()
            .Where(target => target != ConverterTargets.None)
            .Select(ConverterTargetsExtensions.SlotOf)
            .ToArray();

        slots.Distinct().Count().ShouldBe(slots.Length);
        slots.ShouldAllBe(slot => slot >= 0 && slot < ConverterTargetsExtensions.SlotCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData((int)(ConverterTargets.SqlServer | ConverterTargets.Npgsql10))]
    [InlineData(1 << 30)]
    public void SlotOf_NotOneTargetOfAnEngine_Throws(int value) =>
        Should.Throw<UnexpectedEnumValueException>(() => ConverterTargetsExtensions.SlotOf((ConverterTargets)value));

    [Fact]
    public void LibraryScopeOf_EveryEnginesWholeSet_IsAll() =>
        LibraryScope
            .Of(SqlLibrary.Json, ConverterTargetsExtensions.AllOf)
            .Targets.ShouldBe(ConverterTargetsExtensions.All);

    [Fact]
    public void LibraryScopeOf_OneEngineServed_IsThatEnginesAnswer() =>
        LibraryScope
            .Of(
                SqlLibrary.NodaTime,
                engine => engine == DatabaseEngine.SqlServer ? ConverterTargets.SqlServer : ConverterTargets.None
            )
            .ShouldBe(new LibraryScope(SqlLibrary.NodaTime, ConverterTargets.SqlServer));

    [Fact]
    public void Serves_ProjectConverter_ServesEveryTarget()
    {
        var converter = ConverterOf(null);

        converter.Serves(ConverterTargets.SqlServer).ShouldBeTrue();
        converter.Serves(ConverterTargets.NpgsqlBefore10).ShouldBeTrue();
        converter.Serves(ConverterTargets.Npgsql10).ShouldBeTrue();
        converter.Serves(ConverterTargets.MySqlConnector).ShouldBeTrue();
    }

    [Fact]
    public void Serves_SqlServerEdge_DoesNotServeNpgsql10()
    {
        var converter = ConverterOf(new LibraryScope(SqlLibrary.NodaTime, ConverterTargets.SqlServer));

        converter.Serves(ConverterTargets.SqlServer).ShouldBeTrue();
        converter.Serves(ConverterTargets.Npgsql10).ShouldBeFalse();
        converter.Serves(ConverterTargets.NpgsqlBefore10).ShouldBeFalse();
        converter.Serves(ConverterTargets.MySqlConnector).ShouldBeFalse();
    }

    private static Converter ConverterOf(LibraryScope? library) =>
        new(
            "global::App.C.A",
            "App.C.A(int)",
            "int",
            true,
            "long",
            true,
            EquatableArray<string>.Empty,
            null,
            library is null ? ConverterOrigin.Project : ConverterOrigin.Library,
            null,
            library
        );

    // Drivers that allow every engine's methods, with Npgsql 10 or later when asked for, which alone decides a target.
    private static MethodDrivers DriversWith(bool npgsqlAtLeast10) => new(PerEngine.Of(_ => true), npgsqlAtLeast10);
}
