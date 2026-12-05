using System;
using Shouldly;
using SqlSource.Diagnostics;
using SqlSource.Generation.Types;
using SqlSource.Generation.Types.Drivers;
using SqlSource.Generation.Types.MappedTypes;
using SqlSource.Generation.Types.Maps;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Generation.Types;

// The diagnostic of a type's failure, by its kind and the engine.  The generator's tests hold the released engines'
// texts; these hold the arms of MySQL and MariaDB.
public sealed class TypeDiagnosticsTests
{
    private static readonly LocationInfo At = new("/app/Users.sql", default, default);

    // A MySQL or MariaDB key names its type as it is, with no system schema, bare or qualified.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql, "int")]
    [InlineData((int)DatabaseEngine.MariaDb, "int")]
    [InlineData((int)DatabaseEngine.MySql, "shop.money")]
    [InlineData((int)DatabaseEngine.MariaDb, "shop.money")]
    public void Diagnose_UnreadableOnTheMySqlFamily_NamesTheKeyAsItIs(int engine, string key) =>
        Diagnose(TypeMapping.Failed(TypeMappingKind.Unreadable, key), (DatabaseEngine)engine)
            .Arguments[2]
            .ShouldBe("Map it with the type override, as " + key + "=<a C# type>");

    // Unit 3-1a words the diagnostic of a type that needs MySqlConnector.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void Diagnose_NeedsDriverOnTheMySqlFamily_ThrowsNamingUnit3To1a(int engine) =>
        Should
            .Throw<NotSupportedException>(() =>
                Diagnose(TypeMapping.Failed(TypeMappingKind.NeedsDriver, "json"), (DatabaseEngine)engine)
            )
            .Message.ShouldContain("unit 3-1a ");

    private static DiagnosticInfo Diagnose(TypeMapping failure, DatabaseEngine engine) =>
        TypeDiagnostics.Diagnose(
            failure,
            "column 'id'",
            "int",
            engine,
            At,
            new ReferencedDrivers(
                new NpgsqlProbe(false, false, false, null),
                new SqlClientProbe(false, false, false, null),
                new MySqlConnectorProbe(false)
            ),
            EquatableArray<MappedType>.Empty
        );
}
