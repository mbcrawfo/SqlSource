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
    private const string BothOff = CertificateOff + PathOff;
    private const string Home = "export DOTNET_CLI_HOME=\"$work_native/home\"";

    [Theory]
    [InlineData(CertificateOff + Home, "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH")]
    [InlineData(PathOff + Home, "DOTNET_GENERATE_ASPNET_CERTIFICATE")]
    public void Violations_HomeBeforeOneVariableIsOff_IsThatOne(string script, string variable) =>
        DotnetHomes
            .Violations("tools/x.sh", script)
            .ShouldHaveSingleItem()
            .ShouldBe($"tools/x.sh:2: no 'export {variable}=0' before it: {Home}");

    // What does not turn the variable off, or turns it on again, before the home.
    [Theory]
    [InlineData("DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=0\n")]
    [InlineData("export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=1\n")]
    [InlineData("export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=00\n")]
    [InlineData("# " + PathOff)]
    [InlineData("false && " + PathOff)]
    [InlineData("false && \\\n" + PathOff)]
    [InlineData("if on_windows; then\n    " + PathOff + "fi\n")]
    [InlineData("(\n    " + PathOff + ")\n")]
    [InlineData("f() {\n    " + PathOff + "}\n")]
    [InlineData("cat >x <<EOF\n" + PathOff + "EOF\n")]
    [InlineData("cat >x <<-'EOF'\n" + PathOff + "EOF\n")]
    [InlineData(PathOff + "export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=1\n")]
    [InlineData(PathOff + "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=1\n")]
    [InlineData(PathOff + "unset DOTNET_ADD_GLOBAL_TOOLS_TO_PATH\n")]
    [InlineData(PathOff + "export -n DOTNET_ADD_GLOBAL_TOOLS_TO_PATH\n")]
    [InlineData(PathOff + "if on_windows; then\n    unset DOTNET_ADD_GLOBAL_TOOLS_TO_PATH\nfi\n")]
    public void Violations_VariableNotOffAtTheHome_IsOne(string before) =>
        DotnetHomes.Violations("tools/x.sh", CertificateOff + before + Home).ShouldHaveSingleItem();

    [Theory]
    [InlineData("DOTNET_CLI_HOME=\"$home\" dotnet --info")]
    [InlineData("    DOTNET_CLI_HOME=\"$home\" dotnet --info")]
    [InlineData("env USERPROFILE=\"$home\" dotnet --info")]
    [InlineData("declare -x DOTNET_CLI_HOME=\"$home\"")]
    [InlineData("(DOTNET_CLI_HOME=\"$home\" dotnet --info)")]
    [InlineData("x=1;DOTNET_CLI_HOME=\"$home\" dotnet --info")]
    [InlineData("true &&DOTNET_CLI_HOME=\"$home\" dotnet --info")]
    [InlineData("true |DOTNET_CLI_HOME=\"$home\" dotnet --info")]
    [InlineData("x=`DOTNET_CLI_HOME=$home dotnet --info`")]
    [InlineData("export \"DOTNET_CLI_HOME=$home\"")]
    [InlineData("env 'DOTNET_CLI_HOME=/x' dotnet --info")]
    [InlineData("DOTNET_CLI_HOME+=/x")]
    [InlineData(": \"${DOTNET_CLI_HOME:=$home}\"")]
    [InlineData(": \"${USERPROFILE=$home}\"")]
    [InlineData("printf -v DOTNET_CLI_HOME %s \"$home\"")]
    [InlineData("read -r DOTNET_CLI_HOME <file")]
    [InlineData("for DOTNET_CLI_HOME in a b; do")]
    [InlineData("env \\\n    DOTNET_CLI_HOME=\"$home\" dotnet --info")]
    [InlineData("DOTNET_CLI_\\\nHOME=\"$home\" dotnet --info")]
    [InlineData("cat >x.sh <<EOF\nDOTNET_CLI_HOME=\"$home\" dotnet --info\nEOF")]
    [InlineData("cat <<<text\nDOTNET_CLI_HOME=\"$home\" dotnet --info")]
    public void Violations_EachWayToSetAHome_IsFound(string script)
    {
        _ = DotnetHomes.Violations("tools/x.sh", CertificateOff + script).ShouldHaveSingleItem();
        DotnetHomes.Violations("tools/x.sh", BothOff + script).ShouldBeEmpty();
    }

    // The line of the home itself undoes one variable or both, which are off before it.
    [Theory]
    [InlineData("DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=1 DOTNET_CLI_HOME=\"$home\" dotnet --info", 1)]
    [InlineData("env -u DOTNET_ADD_GLOBAL_TOOLS_TO_PATH DOTNET_CLI_HOME=\"$home\" dotnet --info", 1)]
    [InlineData("env -i DOTNET_CLI_HOME=\"$home\" dotnet --info", 2)]
    [InlineData("env - DOTNET_CLI_HOME=\"$home\" dotnet --info", 2)]
    [InlineData("env -vi DOTNET_CLI_HOME=\"$home\" dotnet --info", 2)]
    [InlineData("env -u X -i DOTNET_CLI_HOME=\"$home\" dotnet --info", 2)]
    [InlineData("env --ignore-environment DOTNET_CLI_HOME=\"$home\" dotnet --info", 2)]
    [InlineData("env -i \\\n    DOTNET_CLI_HOME=\"$home\" dotnet --info", 2)]
    [InlineData("env -i \\\n    A=1 \\\n    DOTNET_CLI_HOME=\"$home\" dotnet --info", 2)]
    public void Violations_HomesLineUndoesTheVariables_IsOneForEach(string script, int count)
    {
        var text = BothOff + script;

        DotnetHomes.Violations("tools/x.sh", text).Count.ShouldBe(count);
        DotnetHomes
            .Violations("tools/x.sh", text.Replace("\n", "\r\n", StringComparison.Ordinal))
            .Count.ShouldBe(count);
    }

    [Fact]
    public void Violations_TwoHomes_IsOneForEachWithItsFirstLine()
    {
        var violations = DotnetHomes.Violations(
            "tools/x.sh",
            CertificateOff + "env \\\n    DOTNET_CLI_HOME=\"$home\" dotnet --info\n" + Home
        );

        violations.Select(violation => violation.Split(' ')[0]).ShouldBe(["tools/x.sh:2:", "tools/x.sh:4:"]);
    }

    [Theory]
    [InlineData(BothOff + Home)]
    [InlineData(
        "export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'\nexport DOTNET_GENERATE_ASPNET_CERTIFICATE=false\n" + Home
    )]
    [InlineData(
        "export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=\"0\"\nexport DOTNET_GENERATE_ASPNET_CERTIFICATE=\"0\"\n" + Home
    )]
    [InlineData("cat >x <<EOF\ntext\nEOF\n" + BothOff + Home)]
    [InlineData("cat <<<text\n" + BothOff + Home)]
    [InlineData("cat >x <<EOF\ncat <<OTHER\nEOF\n" + BothOff + Home)]
    [InlineData("export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=1\n" + BothOff + Home)]
    [InlineData(BothOff + "# unset DOTNET_ADD_GLOBAL_TOOLS_TO_PATH\n" + Home)]
    [InlineData("# a comment \\\n" + BothOff + Home)]
    [InlineData("# " + Home)]
    [InlineData("    # " + Home)]
    [InlineData("MY_USERPROFILE=x")]
    [InlineData("unset DOTNET_CLI_HOME")]
    [InlineData("echo \"$DOTNET_CLI_HOME\"")]
    [InlineData("dotnet build")]
    [InlineData("dotnet build \\")]
    public void Violations_BothOffOrNoHome_IsNone(string script)
    {
        DotnetHomes.Violations("tools/x.sh", script).ShouldBeEmpty();
        DotnetHomes.Violations("tools/x.sh", script.Replace("\n", "\r\n", StringComparison.Ordinal)).ShouldBeEmpty();
    }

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
