using System;
using System.IO;
using System.Linq;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests.Validation;

// A run of dotnet in a new home adds the home's tools folder to the Path of the user on Windows, where it stays after
// the folder is deleted.  The scripts are read and not run, since a run without the variables would change the Path.
public sealed class DotnetHomesTests
{
    private const string PathOff = "export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=0\n";
    private const string CertificateOff = "export DOTNET_GENERATE_ASPNET_CERTIFICATE=0\n";
    private const string Home = "export DOTNET_CLI_HOME=\"$work_native/home\"";

    [Theory]
    [InlineData(CertificateOff + Home, "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH")]
    [InlineData(PathOff + Home, "DOTNET_GENERATE_ASPNET_CERTIFICATE")]
    [InlineData(CertificateOff + "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=0\n" + Home, "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH")]
    [InlineData(
        CertificateOff + "export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=1\n" + Home,
        "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH"
    )]
    [InlineData(CertificateOff + "# " + PathOff + Home, "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH")]
    [InlineData(CertificateOff + Home + "\n" + PathOff, "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH")]
    [InlineData(CertificateOff + "DOTNET_CLI_HOME=\"$home\" dotnet --info", "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH")]
    [InlineData(CertificateOff + "env USERPROFILE=\"$home\" dotnet --info", "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH")]
    public void Violations_HomeBeforeAVariableIsOff_IsOne(string script, string variable) =>
        DotnetHomes.Violations("tools/x.sh", script).ShouldHaveSingleItem().ShouldContain($"export {variable}=0");

    [Theory]
    [InlineData(PathOff + CertificateOff + Home)]
    [InlineData(
        "export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'\nexport DOTNET_GENERATE_ASPNET_CERTIFICATE=false\n" + Home
    )]
    [InlineData("# " + Home)]
    [InlineData("dotnet build")]
    public void Violations_BothOffOrNoHome_IsNone(string script) =>
        DotnetHomes.Violations("tools/x.sh", script).ShouldBeEmpty();

    [Fact]
    public void Violations_EveryScriptOfTheRepository_IsNone()
    {
        var violations = RepositoryScripts
            .All()
            .SelectMany(path => DotnetHomes.Violations(path, File.ReadAllText(RepositoryRoot.Path(path))))
            .ToList();

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }
}
