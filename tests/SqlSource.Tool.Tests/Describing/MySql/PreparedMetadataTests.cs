using System.Reflection;
using MySqlConnector;
using Shouldly;
using SqlSource.Tool.Describing.MySql;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The reflection over what the pinned MySqlConnector keeps of a prepare, with no server.  What it reads from a server
// is in tests/DatabaseTests/MySqlFamily/Describer.
public sealed class PreparedMetadataTests
{
    // The version the tool loads, its informational version without the commit after "+".
    private static string LoadedVersion =>
        typeof(MySqlConnection)
            .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion.Split('+')[0];

    // Fails on a move of the package until a person has read the members again: a renamed member would fail Resolve,
    // but a member that kept its name and changed what it means would not.
    [Fact]
    public void WrittenFor_OfTheDescriber_IsTheVersionOfTheToolsMySqlConnector() =>
        PreparedMetadata.WrittenFor.ShouldBe(
            LoadedVersion,
            "MySqlConnector moved: read the members PreparedMetadata reads again in the new version, run the "
                + "describer's tests of tests/DatabaseTests/MySql and tests/DatabaseTests/MariaDb, then move WrittenFor"
        );

    // Fails on a move of MySqlConnector that renames or retypes a member of the route, before any session depends on
    // it.
    [Fact]
    public void Resolve_MySqlConnectorOfTheTool_FindsEveryMember() => Should.NotThrow(PreparedMetadata.Resolve);

    // Whatever is wrong, the message says where the describer reads from and both versions.
    [Fact]
    public void MessageOf_AProblem_NamesTheRouteAndBothVersions() =>
        PreparedMetadata
            .MessageOf("MySqlConnection.Session is null")
            .ShouldBe(
                "MySqlConnection.Session is null; the describer reads the prepare's metadata from "
                    + $"MySqlConnection.Session, and MySqlConnector is {LoadedVersion}, the describer was written for "
                    + "3.0.0"
            );
}
