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
    private const string Helper = "tools/platform.sh";
    private const string PathOff = "    export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=0\n";
    private const string CertificateOff = "    export DOTNET_GENERATE_ASPNET_CERTIFICATE=0\n";
    private const string Home = "    DOTNET_CLI_HOME=\"$(native_path \"$1\")\" && export DOTNET_CLI_HOME\n";
    private const string Function = "use_dotnet_home() {\n" + PathOff + CertificateOff + Home + "}\n";

    [Theory]
    [InlineData("export DOTNET_CLI_HOME=\"$work_native/home\"")]
    [InlineData("export \"DOTNET_CLI_HOME=$home\"")]
    [InlineData("env -i USERPROFILE=\"$home\" dotnet --info")]
    [InlineData("read -r USERPROFILE <file")]
    [InlineData("echo x # then DOTNET_CLI_HOME")]
    public void Violations_ALineThatNamesAHome_IsOneAtTheLine(string line) =>
        DotnetHomes
            .Violations("tools/x.sh", "# A comment.\n    " + line + "\r\n")
            .ShouldHaveSingleItem()
            .ShouldBe($"tools/x.sh:2: a home of dotnet not set by use_dotnet_home: {line}");

    [Fact]
    public void Violations_TwoLinesThatNameAHome_AreBoth() =>
        DotnetHomes.Violations("tools/x.sh", Home + "dotnet build\n" + Home).Count.ShouldBe(2);

    [Fact]
    public void Violations_TheFunctionInAnotherScript_IsOne() =>
        DotnetHomes.Violations("tools/x.sh", Function).ShouldHaveSingleItem().ShouldContain("tools/x.sh:4:");

    [Theory]
    [InlineData("# export DOTNET_CLI_HOME=x")]
    [InlineData("    # USERPROFILE")]
    [InlineData("use_dotnet_home \"$work/home\"")]
    public void Violations_NoLineThatNamesAHome_IsNone(string line) =>
        DotnetHomes.Violations("tools/x.sh", line).ShouldBeEmpty();

    [Theory]
    [InlineData(Function)]
    [InlineData("on_windows() {\n    true\n}\n\n# Sets DOTNET_CLI_HOME.\n" + Function + "\nother() {\n    true\n}\n")]
    [InlineData("use_dotnet_home() {\n" + PathOff + "    # A comment.\n" + CertificateOff + Home + "}\n")]
    public void Violations_TheFunctionOfTheHelper_IsNone(string text)
    {
        DotnetHomes.Violations(Helper, text).ShouldBeEmpty();
        DotnetHomes.Violations(Helper, text.Replace("\n", "\r\n", StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("use_dotnet_home() {\n}\n")]
    [InlineData("use_dotnet_home() {\n" + CertificateOff + Home + "}\n")]
    [InlineData("use_dotnet_home() {\n" + PathOff + Home + "}\n")]
    [InlineData("use_dotnet_home() {\n" + PathOff + CertificateOff + "}\n")]
    [InlineData("use_dotnet_home() {\n" + CertificateOff + PathOff + Home + "}\n")]
    [InlineData("use_dotnet_home() {\n" + Home + PathOff + CertificateOff + "}\n")]
    [InlineData("use_dotnet_home() {\n" + PathOff + CertificateOff + Home + PathOff + "}\n")]
    [InlineData("use_dotnet_home() {\n    return\n" + PathOff + CertificateOff + Home + "}\n")]
    [InlineData("use_dotnet_home() {\n    export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=1\n" + CertificateOff + Home + "}\n")]
    [InlineData("use_dotnet_home() {\n" + PathOff + CertificateOff + "    export DOTNET_CLI_HOME=\"$1\"\n}\n")]
    [InlineData(
        "use_dotnet_home() {\n" + PathOff + CertificateOff + "    export DOTNET_CLI_HOME=\"$(native_path \"$1\")\"\n}\n"
    )]
    [InlineData(
        "use_dotnet_home() {\n"
            + PathOff
            + CertificateOff
            + "    DOTNET_CLI_HOME=\"$(native_path \"$HOME\")\" && export DOTNET_CLI_HOME\n}\n"
    )]
    [InlineData("if on_windows; then\n    use_dotnet_home() {\n" + PathOff + CertificateOff + Home + "}\nfi\n")]
    public void Violations_AnotherTextOfTheFunction_IsReported(string text) =>
        DotnetHomes
            .Violations(Helper, text)
            .ShouldContain(
                "tools/platform.sh: use_dotnet_home is not the function that turns off the writes of a first run"
            );

    [Theory]
    [InlineData(Function + "export DOTNET_CLI_HOME=x\n", 6)]
    [InlineData("export USERPROFILE=x\n" + Function, 1)]
    [InlineData(Function + Function, 9)]
    public void Violations_AHomeBesideTheFunction_IsOneAtTheLine(string text, int line) =>
        DotnetHomes.Violations(Helper, text).ShouldHaveSingleItem().ShouldStartWith($"tools/platform.sh:{line}: ");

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
