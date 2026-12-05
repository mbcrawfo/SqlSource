using System;
using Shouldly;
using SqlSource.Settings;
using SqlSource.Tool.Bundles.Renaming;
using SqlSource.Tool.Bundles.Renaming.Postgres;
using SqlSource.Tool.Bundles.Renaming.SqlServer;
using Xunit;

namespace SqlSource.Tool.Tests.Bundles.Renaming;

public sealed class EngineRenamingsTests
{
    [Fact]
    public void For_PostgreSql_IsPostgresRenaming() =>
        EngineRenamings.For(DatabaseEngine.PostgreSql).ShouldBeSameAs(PostgresRenaming.Instance);

    [Fact]
    public void For_SqlServer_IsSqlServersPart() =>
        EngineRenamings.For(DatabaseEngine.SqlServer).ShouldBeOfType<SqlServerRenaming>();

    // Unit 4-2 renames the bundles of MySQL and MariaDB.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void For_StubbedEngine_ThrowsNamingUnit4To2(int engine) =>
        Should
            .Throw<NotSupportedException>(() => EngineRenamings.For((DatabaseEngine)engine))
            .Message.ShouldContain("unit 4-2 ");

    [Fact]
    public void For_NoEngine_Throws() =>
        Should.Throw<UnexpectedEnumValueException>(() => EngineRenamings.For((DatabaseEngine)99));
}
