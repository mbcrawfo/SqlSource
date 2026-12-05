using System.Collections.Generic;
using Shouldly;
using SqlSource.Generation.Types.Maps;
using SqlSource.Settings;
using SqlSource.Testing.Snapshot;
using Xunit;

namespace SqlSource.Tests.Generation.Types.Maps;

public sealed class MySqlTypeMapTests
{
    private const string Guid = "global::System.Guid";

    public static TheoryData<string, bool, string, bool> Rows =>
        new()
        {
            { "tinyint", false, "sbyte", true },
            { "tinyint", true, "byte", true },
            { "smallint", false, "short", true },
            { "smallint", true, "ushort", true },
            { "mediumint", false, "int", true },
            { "int", false, "int", true },
            { "mediumint", true, "uint", true },
            { "int", true, "uint", true },
            { "bigint", false, "long", true },
            { "bigint", true, "ulong", true },
            { "char", false, "string", false },
            { "varchar", false, "string", false },
            { "text", false, "string", false },
        };

    public static TheoryData<int> Engines => [(int)DatabaseEngine.MySql, (int)DatabaseEngine.MariaDb];

    [Theory]
    [MemberData(nameof(Rows))]
    public void Map_Row_GivesItsCSharpType(string dataType, bool isUnsigned, string text, bool isValueType)
    {
        var type = TestSidecars.MySql(name: dataType, unsigned: isUnsigned);

        var mySql = MySqlTypeMap.Map(type, DatabaseEngine.MySql);
        var mariaDb = MySqlTypeMap.Map(type, DatabaseEngine.MariaDb);

        mySql.Kind.ShouldBe(TypeMappingKind.Mapped);
        mySql.Text.ShouldBe(text);
        mySql.IsValueType.ShouldBe(isValueType);
        mySql.Key.ShouldBe(MySqlTypeMap.KeyOf(type));
        mariaDb.ShouldBe(mySql);
    }

    [Theory]
    [MemberData(nameof(Engines))]
    public void Map_CharOfLength36_IsAGuid(int engineValue)
    {
        var mapping = MySqlTypeMap.Map(TestSidecars.MySql(name: "char(36)", length: 36), (DatabaseEngine)engineValue);

        mapping.Kind.ShouldBe(TypeMappingKind.Mapped);
        mapping.Text.ShouldBe(Guid);
        mapping.IsValueType.ShouldBeTrue();
        mapping.Key.ShouldBe("char");
    }

    [Theory]
    [MemberData(nameof(Engines))]
    public void Map_CharOfAnotherLengthOrNone_IsAString(int engineValue)
    {
        MySqlTypeMap
            .Map(TestSidecars.MySql(name: "char(35)", length: 35), (DatabaseEngine)engineValue)
            .Text.ShouldBe("string");
        MySqlTypeMap.Map(TestSidecars.MySql(name: "char"), (DatabaseEngine)engineValue).Text.ShouldBe("string");
        MySqlTypeMap
            .Map(TestSidecars.MySql(name: "varchar(36)", length: 36), (DatabaseEngine)engineValue)
            .Text.ShouldBe("string");
    }

    [Theory]
    [InlineData(36)]
    [InlineData(35)]
    public void Map_OverrideOfChar_WinsForEveryLength(int length)
    {
        var overridden = TypeMapping.Mapped("char", "global::App.Thing", false);

        var mapping = MySqlTypeMap.Map(
            TestSidecars.MySql(name: $"char({length})", length: length),
            DatabaseEngine.MySql,
            key => key == "char" ? overridden : null
        );

        mapping.ShouldBeSameAs(overridden);
    }

    [Fact]
    public void Map_Override_IsAskedByTheKeyAndIgnoringCase()
    {
        var asked = new List<string>();

        _ = MySqlTypeMap.Map(
            TestSidecars.MySql(name: "INT unsigned", dataType: "INT", unsigned: true),
            DatabaseEngine.MariaDb,
            key =>
            {
                asked.Add(key);
                return null;
            }
        );

        asked.ShouldBe(["int unsigned"]);
    }

    [Theory]
    [MemberData(nameof(Engines))]
    public void Map_UnknownDataType_IsUnreadable(int engineValue)
    {
        var geometry = MySqlTypeMap.Map(TestSidecars.MySql(name: "geometry"), (DatabaseEngine)engineValue);
        geometry.Kind.ShouldBe(TypeMappingKind.Unreadable);
        geometry.Key.ShouldBe("geometry");

        var decimalUnsigned = MySqlTypeMap.Map(
            TestSidecars.MySql(name: "decimal(10,2) unsigned", unsigned: true, precision: 10, scale: 2),
            (DatabaseEngine)engineValue
        );
        decimalUnsigned.Kind.ShouldBe(TypeMappingKind.Unreadable);
        decimalUnsigned.Key.ShouldBe("decimal unsigned");
    }

    [Theory]
    [MemberData(nameof(Engines))]
    public void Map_EmptyDataType_IsNotWrittenByTheTool(int engineValue) =>
        MySqlTypeMap
            .Map(TestSidecars.MySql(name: string.Empty, dataType: string.Empty), (DatabaseEngine)engineValue)
            .Kind.ShouldBe(TypeMappingKind.NotWrittenByTheTool);

    [Fact]
    public void KeyOf_Type_IsItsDataTypeThenUnsigned()
    {
        MySqlTypeMap.KeyOf(TestSidecars.MySql(name: "int(10) unsigned", unsigned: true)).ShouldBe("int unsigned");
        MySqlTypeMap.KeyOf(TestSidecars.MySql(name: "int(10)")).ShouldBe("int");
        MySqlTypeMap.KeyOf(TestSidecars.MySql(name: "geometry")).ShouldBe("geometry");
    }

    [Theory]
    [InlineData(Guid, true)]
    [InlineData("ulong", true)]
    [InlineData("string", true)]
    [InlineData("global::App.Thing", false)]
    public void Gives_CSharpType_IsTrueForWhatARowGives(string text, bool expected) =>
        MySqlTypeMap.Gives(text).ShouldBe(expected);

    [Fact]
    public void Keys_OfTheMap_AreEveryRow() =>
        MySqlTypeMap.Keys.ShouldBe(
            [
                "tinyint",
                "tinyint unsigned",
                "smallint",
                "smallint unsigned",
                "mediumint",
                "int",
                "mediumint unsigned",
                "int unsigned",
                "bigint",
                "bigint unsigned",
                "char",
                "varchar",
                "text",
            ],
            ignoreOrder: true
        );
}
