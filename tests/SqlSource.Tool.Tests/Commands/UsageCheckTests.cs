using System.Collections.Generic;
using System.CommandLine;
using System.Linq;
using Shouldly;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Commands;

// Most tests give UsageCheck a command built here, apart from the tool's, so that a change to the tool's options
// does not move them; those that use Cli.BuildCommands run over the tool's own commands and the rules of
// DescribeCommand, ReplayCommand and DiagnoseCommand.
public sealed class UsageCheckTests
{
    private static Command Root()
    {
        var connection = new Option<string>("--connection", "-c") { Arity = ArgumentArity.ExactlyOne };
        var project = new Option<string[]>("--project") { Arity = ArgumentArity.OneOrMore };
        var force = new Option<bool>("--force") { Arity = ArgumentArity.Zero };
        var verbose = new Option<bool>("--verbose") { Arity = ArgumentArity.Zero, Recursive = true };
        var path = new Argument<string?>("path") { Arity = ArgumentArity.ZeroOrOne };
        var bundle = new Argument<string>("bundle") { Arity = ArgumentArity.ExactlyOne };
        return new Command("sqlsource")
        {
            verbose,
            new Command("describe") { connection, project, force, path },
            new Command("replay") { bundle },
        };
    }

    [Theory]
    [InlineData]
    [InlineData("describe")]
    [InlineData("describe", "App.csproj")]
    [InlineData("describe", "--connection", "billing=Host=db")]
    [InlineData("describe", "--connection=billing=Host=db")]
    [InlineData("describe", "--connection:billing=Host=db")]
    [InlineData("describe", "-c", "billing=Host=db", "App.csproj", "--force")]
    [InlineData("--verbose", "describe")]
    [InlineData("describe", "--verbose")]
    [InlineData("describe", "--project", "A.csproj")]
    [InlineData("describe", "--project=A.csproj", "App.slnx", "--project", "B.csproj")]
    public void Check_CommandLineWithNothingWrong_GivesNoLine(params string[] args) =>
        UsageCheck.Check(Root(), args).Messages.ShouldBeEmpty();

    [Fact]
    public void Check_ValueThatStartsWithAHyphen_IsTheValueOfTheOptionBeforeIt() =>
        UsageCheck.Check(Root(), ["describe", "--connection", "-" + Secrets.Word]).Messages.ShouldBeEmpty();

    [Fact]
    public void Check_OptionAtTheEndWithoutItsValue_NamesTheOption() =>
        UsageCheck
            .Check(Root(), ["describe", "--connection"])
            .Messages.ShouldBe(["sqlsource: option '--connection' needs a value"]);

    [Fact]
    public void Check_ValueForAFlag_NamesTheOptionAndNotTheValue() =>
        UsageCheck
            .Check(Root(), ["describe", "--force=" + Secrets.Word])
            .Messages.ShouldBe(["sqlsource: option '--force' takes no value"]);

    [Fact]
    public void Check_OptionOfACommandGivenBeforeTheCommand_IsUnknownThere() =>
        UsageCheck.Check(Root(), ["--force", "describe"]).Messages.ShouldBe(["sqlsource: unknown option '--force'"]);

    [Fact]
    public void Check_OptionThatIsNotRecursive_IsUnknownUnderACommand()
    {
        var root = new Command("sqlsource") { new Option<bool>("--version"), new Command("describe") };

        UsageCheck.Check(root, ["describe", "--version"]).Messages.ShouldBe(["sqlsource: unknown option '--version'"]);
    }

    [Fact]
    public void Check_SeveralMistakes_GivesALineForEach() =>
        UsageCheck
            .Check(Root(), ["describe", "--force=" + Secrets.Word, "one", Secrets.Word, "--connection"])
            .Messages.ShouldBe([
                "sqlsource: option '--force' takes no value",
                "sqlsource: unexpected argument at position 4",
                "sqlsource: option '--connection' needs a value",
            ]);

    [Fact]
    public void Check_CommandNameAfterAnArgument_IsAnArgument() =>
        UsageCheck
            .Check(Root(), ["describe", "App.csproj", "describe"])
            .Messages.ShouldBe(["sqlsource: unexpected argument at position 3"]);

    [Theory]
    [InlineData("-")]
    [InlineData("--")]
    public void Check_TokenThatStartsWithAHyphenAndIsCloseToAnOption_IsNamed(string token) =>
        UsageCheck.Check(Root(), ["describe", token]).Messages.ShouldBe([$"sqlsource: unknown option '{token}'"]);

    [Theory]
    [InlineData("-" + Secrets.Word)]
    public void Check_TokenThatStartsWithAHyphenAndIsFarFromEveryOption_IsAnOptionNamedByItsPosition(string token) =>
        UsageCheck.Check(Root(), ["describe", token]).Messages.ShouldBe(["sqlsource: unknown option at position 2"]);

    [Fact]
    public void Check_UnknownOptionFarFromEveryOption_IsNamedByItsPosition() =>
        UsageCheck
            .Check(Root(), ["describe", "App.csproj", "-pS3cret"])
            .Messages.ShouldBe(["sqlsource: unknown option at position 3"]);

    [Fact]
    public void Check_UnknownOptionCloseToAnOptionOfAnotherCommand_IsNamed() =>
        UsageCheck.Check(Root(), ["--forse", "describe"]).Messages.ShouldBe(["sqlsource: unknown option '--forse'"]);

    [Theory]
    [InlineData("--connection=", "--connection")]
    [InlineData("--connection:", "--connection")]
    [InlineData("-c=", "-c")]
    public void Check_SeparatorWithNothingAfterIt_NeedsAValue(string token, string name) =>
        // What --connection="$UNSET" gives.  System.CommandLine reads it as no value and takes the next token.
        UsageCheck
            .Check(Root(), ["describe", token, "--connection", Secrets.Word])
            .Messages.ShouldBe([$"sqlsource: option '{name}' needs a value"]);

    [Fact]
    public void Check_OptionOfTheCommandWhereAValueShouldStand_IsNotTakenForTheValue() =>
        // System.CommandLine does not take a token that names an option as a value, and neither may this.
        UsageCheck
            .Check(Root(), ["describe", "--connection", "--force=" + Secrets.Word, "--connection=x"])
            .Messages.ShouldBe([
                "sqlsource: option '--connection' needs a value",
                "sqlsource: option '--force' takes no value",
            ]);

    // System.CommandLine rejects a second value for an option that takes one, with a message that repeats it.
    [Theory]
    [InlineData("--connection", "describe", "--connection", "a=b", "--connection=" + Secrets.Word)]
    [InlineData("-c", "describe", "-c", "a=b", "App.csproj", "-c:" + Secrets.Word)]
    public void Check_OptionThatTakesOneValueGivenTwice_IsNamedAsItWasTypedAndItsValueIsNot(
        string name,
        params string[] args
    ) => UsageCheck.Check(Root(), args).Messages.ShouldBe([$"sqlsource: option '{name}' is given more than once"]);

    // An option that may be given several times takes one value each time, and the token after that is the path.
    [Fact]
    public void Check_OptionThatMayBeRepeated_TakesOneValueEachTime()
    {
        var usage = UsageCheck.Check(
            Root(),
            ["describe", "--project", "A.csproj", "App.slnx", "--project", Secrets.Word]
        );

        usage.Messages.ShouldBeEmpty();
        usage.Arguments.ShouldBe(["App.slnx"]);
    }

    [Theory]
    [InlineData("describe", "--project")]
    [InlineData("describe", "--project=")]
    [InlineData("describe", "--project", "--force")]
    public void Check_RepeatedOptionWithoutAValue_NeedsOne(params string[] args) =>
        UsageCheck.Check(Root(), args).Messages.ShouldBe(["sqlsource: option '--project' needs a value"]);

    [Fact]
    public void Check_CommandLineWithNothingWrong_GivesTheCommandAndItsArguments()
    {
        var usage = UsageCheck.Check(Root(), ["--verbose", "describe", "-c", Secrets.Word, "App.csproj", "--force"]);

        usage.Command.Name.ShouldBe("describe");
        usage.Arguments.ShouldBe(["App.csproj"]);
    }

    [Fact]
    public void IsReadTheSameBy_ParseThatBindsAnotherArgument_IsFalse()
    {
        var root = Root();
        var usage = UsageCheck.Check(root, ["describe", "App.csproj"]);

        usage.IsReadTheSameBy(root.Parse(["describe", "App.csproj"], Cli.Parser)).ShouldBeTrue();
        usage.IsReadTheSameBy(root.Parse(["describe", Secrets.Word], Cli.Parser)).ShouldBeFalse();
        usage.IsReadTheSameBy(root.Parse(["describe"], Cli.Parser)).ShouldBeFalse();
        usage.IsReadTheSameBy(root.Parse([], Cli.Parser)).ShouldBeFalse();
    }

    [Fact]
    public void ReadsValuesAs_ParseThatBindsOtherValues_IsFalse()
    {
        var root = Cli.BuildCommands();
        var usage = UsageCheck.Check(root, ["describe", "--connection", "a=" + Secrets.Word, "--connection", "b=2"]);

        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--connection", "a=" + Secrets.Word, "--connection", "b=2"]))
            .ShouldBeTrue();
        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--connection", "a=x", "--connection", "b=2"]))
            .ShouldBeFalse();
        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--connection", "b=2", "--connection", "a=" + Secrets.Word]))
            .ShouldBeFalse();
        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--connection", "a=" + Secrets.Word]))
            .ShouldBeFalse();
        DescribeCommand
            .ReadsValuesAs(
                usage,
                root.Parse([
                    "describe",
                    "--connection",
                    "a=" + Secrets.Word,
                    "--connection",
                    "b=2",
                    "--connection",
                    "c=3",
                ])
            )
            .ShouldBeFalse();
        DescribeCommand.ReadsValuesAs(UsageCheck.Check(root, ["--version"]), root.Parse(["--version"])).ShouldBeTrue();
    }

    [Fact]
    public void ReadsValuesAs_ProjectReadInAnotherOrder_IsFalse()
    {
        var root = Cli.BuildCommands();
        var usage = UsageCheck.Check(root, ["describe", "--project", "b", "--project", "a"]);

        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--project", "b", "--project", "a"]))
            .ShouldBeTrue();
        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--project", "a", "--project", "b"]))
            .ShouldBeFalse();
    }

    [Fact]
    public void ReadsValuesAs_DatabaseAndLogReadAsOtherValues_IsFalse()
    {
        var root = Cli.BuildCommands();
        var usage = UsageCheck.Check(root, ["describe", "--database", "a", "--log", "run.log"]);

        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--database", "a", "--log", "run.log"]))
            .ShouldBeTrue();
        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--database", "b", "--log", "run.log"]))
            .ShouldBeFalse();
        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--database", "a", "--log", "other.log"]))
            .ShouldBeFalse();
        DescribeCommand.ReadsValuesAs(usage, root.Parse(["describe", "--database", "a"])).ShouldBeFalse();
        DescribeCommand
            .ReadsValuesAs(UsageCheck.Check(root, ["describe"]), root.Parse(["describe", "--log", "run.log"]))
            .ShouldBeFalse();
    }

    // The two readers of a command line must agree, or a token that this one took for a value is the path of the
    // other, and a path is printed.  Every command line of up to four of these tokens that both accept is read by
    // both as one command with the same arguments.
    [Fact]
    public void Check_EveryAcceptedCommandLine_IsReadTheSameBySystemCommandLine()
    {
        string[] vocabulary =
        [
            "describe",
            "replay",
            "--connection",
            "--connection=",
            "--connection=V",
            "--connection:V",
            "-c",
            "--project",
            "--project=",
            "--project=P",
            "--force",
            "--force=V",
            "--verbose",
            "--log",
            "--log=L",
            "--env-file",
            "--env-file=none",
            "--",
            "V",
            "W",
        ];
        var root = Root();
        root.Add(new Option<string>("--log") { Arity = ArgumentArity.ExactlyOne, Recursive = true });
        root.Subcommands.Single(static command => command.Name == "describe")
            .Add(new Option<string>("--env-file") { Arity = ArgumentArity.ExactlyOne });
        var disagreements = new List<string>();

        foreach (var args in Sequences(vocabulary, 4))
        {
            var usage = UsageCheck.Check(root, args);
            var parsed = root.Parse(args, Cli.Parser);
            if (usage.Messages.Count == 0 && parsed.Errors.Count == 0 && !usage.IsReadTheSameBy(parsed))
            {
                disagreements.Add(string.Join(' ', args));
            }
        }

        disagreements.Count.ShouldBe(0, string.Join(" | ", disagreements.Take(10)));
    }

    // Every sequence of the vocabulary's tokens, from none to the maximum length.
    private static IEnumerable<string[]> Sequences(string[] vocabulary, int maximumLength)
    {
        List<string[]> ofOneLength =
        [
            [],
        ];
        for (var length = 0; length <= maximumLength; length++)
        {
            foreach (var sequence in ofOneLength)
            {
                yield return sequence;
            }

            if (length == maximumLength)
            {
                yield break;
            }

            ofOneLength =
            [
                .. ofOneLength.SelectMany(_ => vocabulary, (sequence, token) => (string[])[.. sequence, token]),
            ];
        }
    }

    [Fact]
    public void Check_UnknownOptionWithALineBreak_IsNamedOnOneLine() =>
        // A line that starts in the first column and looks like an error is read as one by a build.
        UsageCheck
            .Check(Root(), ["describe", "--forc\ne"])
            .Messages.ShouldBe(["sqlsource: unknown option '--forc e'"]);

    [Fact]
    public void Check_UnknownOptionWithALineBreakFarFromEveryOption_IsNamedByItsPosition() =>
        UsageCheck
            .Check(Root(), ["describe", "--oops\nsrc/App.cs(1,1): error CS0000: forged"])
            .Messages.ShouldBe(["sqlsource: unknown option at position 2"]);

    [Fact]
    public void Check_ValuesOfOptionsAndArguments_AreGivenWithTheirPositions()
    {
        var usage = UsageCheck.Check(
            Root(),
            ["describe", "--project", "A.csproj", "App.slnx", "--project=B.csproj", "-c:x"]
        );

        usage.Messages.ShouldBeEmpty();
        usage
            .Values.Select(value => (value.Option?.Name, value.Text, value.Position))
            .ShouldBe([
                ("--project", "A.csproj", 3),
                (null, "App.slnx", 4),
                ("--project", "B.csproj", 5),
                ("--connection", "x", 6),
            ]);
    }

    // The same as Check_EveryAcceptedCommandLine_IsReadTheSameBySystemCommandLine, for the commands of the tool
    // itself, whose "describe" takes several paths and has rules of its own.
    [Fact]
    public void Check_EveryAcceptedCommandLineOfTheTool_IsReadTheSameBySystemCommandLine()
    {
        string[] vocabulary =
        [
            "describe",
            "replay",
            "--project",
            "--project=P",
            "--database",
            "--database=D",
            "--database=",
            "--connection",
            "--connection=N=V",
            "--connection:N=V",
            "--connection=",
            "N=V",
            "--force",
            "--force=V",
            "--overwrite-newer",
            "--overwrite-newer=V",
            "--check",
            "--verbose",
            "--log",
            "--log=L",
            "--watch",
            "--help",
            "--",
            "V",
            "W",
            "Q.sql",
            "R.SQL",
            "--manifest",
            "--manifest=M",
            "--online",
            "--online=auto",
            "auto",
            "diagnose",
            "--query",
            "--query=Q.sql:N",
            "Q.sql:N",
            "--out",
            "--out=O",
            "--scrub",
            "--no-obfuscate",
            "--env-file",
            "--env-file=none",
            "--configuration",
            "--configuration=Release",
        ];
        var root = Cli.BuildCommands();
        var disagreements = new List<string>();

        foreach (var args in Sequences(vocabulary, 4))
        {
            var usage = UsageCheck.Check(root, args);
            var parsed = root.Parse(args, Cli.Parser);
            if (
                usage.Messages.Count > 0
                || DescribeCommand.CheckUsage(usage).Count > 0
                || ReplayCommand.CheckUsage(usage).Count > 0
                || DiagnoseCommand.CheckUsage(usage).Count > 0
                || parsed.Errors.Count > 0
            )
            {
                continue;
            }

            // The command reads the values of its options from what UsageCheck read, and System.CommandLine gives the
            // log's path, so the two must give --project, --database, --connection, --log, --manifest, --online,
            // --env-file, --configuration, --query, --out and --scrub the same values too.
            if (
                !usage.IsReadTheSameBy(parsed)
                || !DescribeCommand.ReadsValuesAs(usage, parsed)
                || !ReplayCommand.ReadsValuesAs(usage, parsed)
                || !DiagnoseCommand.ReadsValuesAs(usage, parsed)
            )
            {
                disagreements.Add(string.Join(' ', args));
            }
        }

        disagreements.Count.ShouldBe(0, string.Join(" | ", disagreements.Take(10)));
    }

    [Theory]
    [InlineData("describe", "App.csproj", "Q.sql", "R.sql")]
    [InlineData("describe", "Q.sql", "App.csproj", "R.SQL")]
    [InlineData("describe", "Q.sql")]
    [InlineData("describe", "--database", "billing", "--database=app-v2.main")]
    public void CheckUsage_PathsAndDatabasesOfDescribe_GiveNoLine(params string[] args) =>
        DescribeCommand.CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args)).ShouldBeEmpty();

    [Fact]
    public void CheckUsage_SecondPathThatIsNoSqlFile_IsReportedByItsPosition() =>
        DescribeCommand
            .CheckUsage(
                UsageCheck.Check(
                    Cli.BuildCommands(),
                    ["describe", "App.csproj", "Q.sql", Secrets.Word, "--project", "P"]
                )
            )
            .ShouldBe(["sqlsource: unexpected argument at position 4"]);

    [Theory]
    [InlineData(3, "describe", "--database", "not a name")]
    [InlineData(2, "describe", "--database=" + Secrets.Word + "!")]
    [InlineData(3, "describe", "--database", "")]
    public void CheckUsage_DatabaseThatIsNoName_IsReportedByItsPositionAndNotItsText(
        int position,
        params string[] args
    ) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([$"sqlsource: the value of option '--database' at position {position} is not a database name"]);

    [Theory]
    [InlineData(3, "describe", "--log", "a=" + Secrets.Word + ".log")]
    [InlineData(2, "describe", "--log=a;" + Secrets.Word + ".log")]
    public void CheckUsage_LogPathWithAnEqualsSignOrASemicolon_IsNamedByItsPosition(
        int position,
        params string[] args
    ) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([
                $"sqlsource: the value of option '--log' at position {position} holds '=' or ';', which a log's path "
                    + "may not",
            ]);

    [Theory]
    [InlineData("describe", "--watch", "--check")]
    [InlineData("describe", "--check", "--watch")]
    public void CheckUsage_WatchWithCheck_NamesBothOptions(params string[] args) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe(["sqlsource: options '--watch' and '--check' cannot be used together"]);

    [Fact]
    public void CheckUsage_WatchWithForce_IsAccepted()
    {
        var usage = UsageCheck.Check(Cli.BuildCommands(), ["describe", "--watch", "--force"]);

        usage.Messages.ShouldBeEmpty();
        DescribeCommand.CheckUsage(usage).ShouldBeEmpty();
    }

    [Fact]
    public void Check_FlagsGivenMoreThanOnce_AreGivenOnceEachInTheOrderGiven()
    {
        var usage = UsageCheck.Check(Root(), ["describe", "--verbose", "--force", "--verbose", "--force"]);

        usage.Flags.Select(static flag => flag.Name).ShouldBe(["--verbose", "--force"]);
    }

    [Fact]
    public void CheckUsage_AnotherCommand_GivesNoLine() =>
        DescribeCommand.CheckUsage(UsageCheck.Check(Cli.BuildCommands(), ["--version"])).ShouldBeEmpty();

    [Theory]
    [InlineData("describe", "--manifest", "m")]
    [InlineData("describe", "--manifest=m", "--online", "auto")]
    [InlineData("describe", "--manifest", "m", "--online=AUTO")]
    [InlineData("describe", "--manifest", "m", "--online", "True")]
    [InlineData("describe", "--manifest", "m", "--connection", "billing=Host=db", "--verbose", "--force")]
    [InlineData("describe", "--manifest", "m", "--log", "run.log", "--check")]
    [InlineData("describe", "--manifest", "a", "--manifest", "b")]
    [InlineData("describe", "--manifest=a", "--manifest", "b", "--online", "auto")]
    public void CheckUsage_ManifestRun_GivesNoLine(params string[] args) =>
        DescribeCommand.CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args)).ShouldBeEmpty();

    [Theory]
    [InlineData("path", 4, "describe", "--manifest", "m", "App.csproj")]
    [InlineData(".sql path", 4, "describe", "--manifest", "m", "Q.sql")]
    [InlineData("'--project'", 5, "describe", "--manifest", "m", "--project", "P")]
    [InlineData("'--database'", 5, "describe", "--manifest", "m", "--database", "billing")]
    [InlineData("'--configuration'", 5, "describe", "--manifest", "m", "--configuration", "Release")]
    [InlineData("path", 2, "describe", "App.csproj", "--manifest", "m")]
    public void CheckUsage_ManifestWithAnythingThatNamesWhatToRun_IsReportedByThePositionOfTheValue(
        string kind,
        int position,
        params string[] args
    ) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([$"sqlsource: option '--manifest' takes no {kind} (position {position})"]);

    [Fact]
    public void CheckUsage_ManifestWithSeveralValuesThatNameWhatToRun_GivesALineForEach() =>
        DescribeCommand
            .CheckUsage(
                UsageCheck.Check(
                    Cli.BuildCommands(),
                    ["describe", "--manifest", "m", "--project", "P", "Q.sql", "--database", "billing"]
                )
            )
            .ShouldBe([
                "sqlsource: option '--manifest' takes no '--project' (position 5)",
                "sqlsource: option '--manifest' takes no .sql path (position 6)",
                "sqlsource: option '--manifest' takes no '--database' (position 8)",
            ]);

    [Theory]
    [InlineData("describe", "--manifest", "m", "--watch")]
    [InlineData("describe", "--watch", "--manifest=m")]
    [InlineData("describe", "--manifest", "m", "--online", "auto", "--watch")]
    public void CheckUsage_ManifestWithWatch_IsReported(params string[] args) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe(["sqlsource: option '--manifest' takes no '--watch'"]);

    [Theory]
    [InlineData("describe", "--online", "auto")]
    [InlineData("describe", "--online=true")]
    public void CheckUsage_OnlineWithoutManifest_NeedsIt(params string[] args) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe(["sqlsource: option '--online' needs '--manifest'"]);

    [Theory]
    [InlineData(5, "describe", "--manifest", "m", "--online", "yes")]
    [InlineData(5, "describe", "--manifest", "m", "--online", "")]
    [InlineData(5, "describe", "--manifest", "m", "--online", "false")]
    [InlineData(4, "describe", "--manifest", "m", "--online=" + Secrets.Word)]
    public void CheckUsage_OnlineThatIsNeitherAutoNorTrue_IsReportedByItsPositionAndNotItsText(
        int position,
        params string[] args
    ) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([$"sqlsource: the value of option '--online' at position {position} is not 'auto' or 'true'"]);

    [Theory]
    [InlineData(3, "describe", "--manifest", "")]
    [InlineData(3, "describe", "--manifest", " ")]
    public void CheckUsage_ManifestThatIsNoPath_IsReportedByItsPosition(int position, params string[] args) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([$"sqlsource: the value of option '--manifest' at position {position} is not a path"]);

    [Theory]
    [InlineData(3, "describe", "--manifest", "a=" + Secrets.Word + ".txt")]
    [InlineData(2, "describe", "--manifest=a;" + Secrets.Word + ".txt")]
    public void CheckUsage_ManifestPathWithAnEqualsSignOrASemicolon_IsNamedByItsPosition(
        int position,
        params string[] args
    ) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([
                $"sqlsource: the value of option '--manifest' at position {position} holds '=' or ';', which a "
                    + "manifest's path may not",
            ]);

    // Each manifest of a project's frameworks is checked as the only one is.
    [Fact]
    public void CheckUsage_SeveralManifests_EachIsCheckedByItsPosition() =>
        DescribeCommand
            .CheckUsage(
                UsageCheck.Check(
                    Cli.BuildCommands(),
                    ["describe", "--manifest", "a", "--manifest", " ", "--manifest=b;c"]
                )
            )
            .ShouldBe([
                "sqlsource: the value of option '--manifest' at position 5 is not a path",
                "sqlsource: the value of option '--manifest' at position 6 holds '=' or ';', "
                    + "which a manifest's path may not",
            ]);

    // The build's paths may hold them, as a project's name may, and a run under --online is the build's.
    [Theory]
    [InlineData("describe", "--manifest", "obj/a;b.manifest", "--online", "auto")]
    [InlineData("describe", "--manifest=obj/x=y.manifest", "--online", "true")]
    [InlineData("describe", "--manifest", "m", "--online", "auto", "--log", "obj/a;b.log")]
    [InlineData("describe", "--online", "auto", "--log=obj/x=y.log", "--manifest", "m")]
    public void CheckUsage_OnlineManifestOrLogPathWithAnEqualsSignOrASemicolon_GivesNoLine(params string[] args) =>
        DescribeCommand.CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args)).ShouldBeEmpty();

    [Fact]
    public void CheckUsage_ManifestRunWithoutOnlineAndALogPathWithASemicolon_IsNamedByItsPosition() =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), ["describe", "--manifest", "m", "--log", "a;b.log"]))
            .ShouldBe([
                "sqlsource: the value of option '--log' at position 5 holds '=' or ';', which a log's path may not",
            ]);

    [Theory]
    [InlineData("Release", "describe", "--configuration", "Release")]
    [InlineData("Staging 2", "describe", "--configuration=Staging 2", "App.csproj", "--watch")]
    [InlineData("release", "describe", "--check", "--configuration:release")]
    public void CheckUsage_Configuration_GivesNoLineAndItsValue(string expected, params string[] args)
    {
        var usage = UsageCheck.Check(Cli.BuildCommands(), args);

        usage.Messages.ShouldBeEmpty();
        DescribeCommand.CheckUsage(usage).ShouldBeEmpty();
        SharedOptions.ValuesOf(usage, SharedOptions.Configuration).ShouldHaveSingleItem().Text.ShouldBe(expected);
    }

    [Fact]
    public void Check_ConfigurationGivenTwice_IsNamedAndItsValueIsNot() =>
        UsageCheck
            .Check(Cli.BuildCommands(), ["describe", "--configuration", "Release", "--configuration=" + Secrets.Word])
            .Messages.ShouldBe(["sqlsource: option '--configuration' is given more than once"]);

    [Fact]
    public void CheckUsage_ConfigurationOfDiagnoseWithAQuery_GivesNoLine()
    {
        var usage = UsageCheck.Check(
            Cli.BuildCommands(),
            ["diagnose", "--query", "Q.sql:N", "--out", "o.zip", "--configuration", "Release"]
        );

        usage.Messages.ShouldBeEmpty();
        DiagnoseCommand.CheckUsage(usage).ShouldBeEmpty();
        SharedOptions.ValuesOf(usage, SharedOptions.Configuration).ShouldHaveSingleItem().Text.ShouldBe("Release");
    }

    // A scrub reads no project.
    [Fact]
    public void CheckUsage_ConfigurationOfDiagnoseWithAScrub_IsReported() =>
        DiagnoseCommand
            .CheckUsage(
                UsageCheck.Check(
                    Cli.BuildCommands(),
                    ["diagnose", "--scrub", "b.zip", "--out", "o.zip", "--configuration", "Release"]
                )
            )
            .ShouldBe(["sqlsource: option '--scrub' takes no other option but '--out'"]);

    [Theory]
    [InlineData(7, "diagnose", "--query", "Q.sql:N", "--out", "o.zip", "--configuration", " ")]
    [InlineData(6, "diagnose", "--query", "Q.sql:N", "--out", "o.zip", "--configuration=a=" + Secrets.Word)]
    public void CheckUsage_ConfigurationOfDiagnoseThatIsNoName_IsReportedByItsPosition(
        int position,
        params string[] args
    ) =>
        DiagnoseCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldHaveSingleItem()
            .ShouldStartWith($"sqlsource: the value of option '--configuration' at position {position} ");

    [Theory]
    [InlineData(3, "describe", "--configuration", "")]
    [InlineData(2, "describe", "--configuration= ")]
    public void CheckUsage_ConfigurationThatIsNoName_IsReportedByItsPosition(int position, params string[] args) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([
                $"sqlsource: the value of option '--configuration' at position {position} is not a configuration's "
                    + "name",
            ]);

    // Such a value may be a connection string typed after the option, and the log holds the value as it is given.
    [Theory]
    [InlineData(3, "describe", "--configuration", "Password=" + Secrets.Word)]
    [InlineData(2, "describe", "--configuration=a;" + Secrets.Word)]
    public void CheckUsage_ConfigurationWithAnEqualsSignOrASemicolon_IsNamedByItsPosition(
        int position,
        params string[] args
    ) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([
                $"sqlsource: the value of option '--configuration' at position {position} holds '=' or ';', which a "
                    + "configuration's name may not",
            ]);

    // System.CommandLine's own message for a second value repeats it.
    [Theory]
    [InlineData("describe", "--env-file", "a.env", "--env-file=" + Secrets.Word)]
    [InlineData("diagnose", "--env-file", "a.env", "--env-file", Secrets.Word)]
    public void Check_EnvFileGivenTwice_IsNamedAndItsValueIsNot(params string[] args) =>
        UsageCheck
            .Check(Cli.BuildCommands(), args)
            .Messages.ShouldBe(["sqlsource: option '--env-file' is given more than once"]);

    [Theory]
    [InlineData(3, "describe", "--env-file", "")]
    [InlineData(2, "describe", "--env-file= ")]
    public void CheckUsage_EnvFileThatIsNoPath_IsReportedByItsPosition(int position, params string[] args) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([$"sqlsource: the value of option '--env-file' at position {position} is not a path"]);

    [Theory]
    [InlineData(3, "describe", "--env-file", "a=" + Secrets.Word + ".env")]
    [InlineData(2, "describe", "--env-file=a;" + Secrets.Word + ".env")]
    [InlineData(5, "describe", "--manifest", "m", "--env-file", "a;" + Secrets.Word + ".env")]
    public void CheckUsage_EnvFileWithAnEqualsSignOrASemicolon_IsNamedByItsPosition(
        int position,
        params string[] args
    ) =>
        DescribeCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([
                $"sqlsource: the value of option '--env-file' at position {position} holds '=' or ';', which a .env "
                    + "file's path may not",
            ]);

    // The last two are the build's, whose paths may hold "=" or ";", as a project's name may.
    [Theory]
    [InlineData("describe", "--env-file", "none")]
    [InlineData("describe", "--env-file", "./none", "--watch")]
    [InlineData("describe", "--manifest", "m", "--env-file", "/work/.env")]
    [InlineData("describe", "--manifest", "m", "--online", "auto", "--env-file", "obj/a;b/.env")]
    [InlineData("describe", "--online", "true", "--env-file=x=y/.env", "--manifest", "m")]
    public void CheckUsage_EnvFile_GivesNoLine(params string[] args)
    {
        var usage = UsageCheck.Check(Cli.BuildCommands(), args);

        usage.Messages.ShouldBeEmpty();
        DescribeCommand.CheckUsage(usage).ShouldBeEmpty();
    }

    [Fact]
    public void ReadsValuesAs_EnvFileReadAsAnotherValue_IsFalse()
    {
        var root = Cli.BuildCommands();
        var usage = UsageCheck.Check(root, ["describe", "--env-file", "a.env"]);

        DescribeCommand.ReadsValuesAs(usage, root.Parse(["describe", "--env-file", "a.env"])).ShouldBeTrue();
        DescribeCommand.ReadsValuesAs(usage, root.Parse(["describe", "--env-file", "b.env"])).ShouldBeFalse();
        DescribeCommand.ReadsValuesAs(usage, root.Parse(["describe"])).ShouldBeFalse();

        string[] args = ["diagnose", "--query", "Q.sql:N", "--out", "r.zip", "--env-file", "a.env"];
        DiagnoseCommand.ReadsValuesAs(UsageCheck.Check(root, args), root.Parse(args)).ShouldBeTrue();
        DiagnoseCommand
            .ReadsValuesAs(UsageCheck.Check(root, args), root.Parse([.. args[..^1], "b.env"]))
            .ShouldBeFalse();
    }

    [Fact]
    public void ReadsValuesAs_ManifestAndOnlineReadAsOtherValues_IsFalse()
    {
        var root = Cli.BuildCommands();
        var usage = UsageCheck.Check(root, ["describe", "--manifest", "m", "--online", "auto"]);

        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--manifest", "m", "--online", "auto"]))
            .ShouldBeTrue();
        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--manifest", "other", "--online", "auto"]))
            .ShouldBeFalse();
        DescribeCommand
            .ReadsValuesAs(usage, root.Parse(["describe", "--manifest", "m", "--online", "true"]))
            .ShouldBeFalse();
        DescribeCommand.ReadsValuesAs(usage, root.Parse(["describe", "--manifest", "m"])).ShouldBeFalse();
        DescribeCommand.ReadsValuesAs(usage, root.Parse(["describe", "--online", "auto"])).ShouldBeFalse();
    }

    [Fact]
    public void ReadsValuesAs_ReplayLogReadAsAnotherValue_IsFalse()
    {
        var root = Cli.BuildCommands();
        var usage = UsageCheck.Check(root, ["replay", "report.zip", "--log", "run.log"]);

        ReplayCommand.ReadsValuesAs(usage, root.Parse(["replay", "report.zip", "--log", "run.log"])).ShouldBeTrue();
        ReplayCommand.ReadsValuesAs(usage, root.Parse(["replay", "report.zip", "--log", "other.log"])).ShouldBeFalse();
        ReplayCommand.ReadsValuesAs(usage, root.Parse(["replay", "report.zip"])).ShouldBeFalse();
        ReplayCommand.ReadsValuesAs(UsageCheck.Check(root, ["--version"]), root.Parse(["--version"])).ShouldBeTrue();
    }

    [Fact]
    public void ReadsValuesAs_DiagnoseValuesReadAsOtherValues_IsFalse()
    {
        var root = Cli.BuildCommands();
        string[] args = ["diagnose", "--query", "Q.sql:N", "--out", "r.zip", "--project", "P", "--connection", "a=b"];
        var usage = UsageCheck.Check(root, args);

        DiagnoseCommand.ReadsValuesAs(usage, root.Parse(args)).ShouldBeTrue();
        DiagnoseCommand
            .ReadsValuesAs(usage, root.Parse(["diagnose", "--query", "Q.sql:M", "--out", "r.zip", "--project", "P"]))
            .ShouldBeFalse();
        DiagnoseCommand
            .ReadsValuesAs(usage, root.Parse([.. args[..3], "--out", "s.zip", .. args[5..]]))
            .ShouldBeFalse();
        DiagnoseCommand.ReadsValuesAs(usage, root.Parse([.. args, "--log", "run.log"])).ShouldBeFalse();
        DiagnoseCommand
            .ReadsValuesAs(
                UsageCheck.Check(root, ["diagnose", "--scrub", "a.zip"]),
                root.Parse(["diagnose", "--scrub", "b.zip"])
            )
            .ShouldBeFalse();
        DiagnoseCommand.ReadsValuesAs(UsageCheck.Check(root, ["--version"]), root.Parse(["--version"])).ShouldBeTrue();
    }

    [Theory]
    [InlineData("replay", "report.zip")]
    [InlineData("replay", "report.zip", "--verbose", "--log", "run.log")]
    [InlineData("replay", "--log=run.log", "a folder")]
    [InlineData("replay", "--help")]
    public void CheckUsage_ReplayWithABundle_GivesNoLine(params string[] args)
    {
        var usage = UsageCheck.Check(Cli.BuildCommands(), args);

        usage.Messages.ShouldBeEmpty();
        ReplayCommand.CheckUsage(usage).ShouldBeEmpty();
    }

    [Fact]
    public void CheckUsage_ReplayWithoutABundle_SaysItNeedsOne() =>
        ReplayCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), ["replay", "--verbose"]))
            .ShouldBe(["sqlsource: command 'replay' needs the path of a bundle"]);

    [Theory]
    [InlineData(4, "replay", "report.zip", "--log", "a=" + Secrets.Word + ".log")]
    [InlineData(2, "replay", "--log=a;" + Secrets.Word + ".log", "report.zip")]
    public void CheckUsage_ReplayLogPathWithAnEqualsSignOrASemicolon_IsNamedByItsPosition(
        int position,
        params string[] args
    ) =>
        ReplayCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), args))
            .ShouldBe([
                $"sqlsource: the value of option '--log' at position {position} holds '=' or ';', which a log's path "
                    + "may not",
            ]);

    [Fact]
    public void CheckUsage_ReplayLogThatIsNoPath_IsReportedByItsPosition() =>
        ReplayCommand
            .CheckUsage(UsageCheck.Check(Cli.BuildCommands(), ["replay", "report.zip", "--log", " "]))
            .ShouldBe(["sqlsource: the value of option '--log' at position 4 is not a path"]);

    [Fact]
    public void CheckUsage_ReplayOfAnotherCommand_GivesNoLine() =>
        ReplayCommand.CheckUsage(UsageCheck.Check(Cli.BuildCommands(), ["describe", "--log", "a=b"])).ShouldBeEmpty();
}
