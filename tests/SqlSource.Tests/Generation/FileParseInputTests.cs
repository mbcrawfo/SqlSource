using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using SqlSource.Generation;
using SqlSource.Generation.Chains;
using SqlSource.Parsing;
using SqlSource.Settings;
using SqlSource.Testing.Generator;
using Xunit;

namespace SqlSource.Tests.Generation;

// What a file's parse depends on, stage one of the settings: the dialect and whether comments may be wanted, from the
// chain of its folder, and the project's switch for the engines not yet released.
public sealed class FileParseInputTests
{
    [Theory]
    // The chain's dialect, when it sets one.
    [InlineData("postgres", nameof(SqlDialect.PostgreSql))]
    [InlineData("MySQL", nameof(SqlDialect.MySql))]
    // Or else ANSI.
    [InlineData(null, nameof(SqlDialect.Ansi))]
    public void Resolve_Dialect_IsTheChainsOrElseAnsi(string? chain, string dialect)
    {
        var file = new InMemoryAdditionalText(GeneratorHarness.UsersPath, "SELECT 1;");

        var resolved = Resolve(file, ChainOf(chain, null));

        resolved.File.ShouldBeSameAs(file);
        resolved.NormalizedPath.ShouldBe(GeneratorHarness.UsersNormalizedPath);
        resolved.Dialect.ShouldBe(new SqlDialectChoice(Enum.Parse<SqlDialect>(dialect), SqlDialectOptions.None));
        resolved.CommentsWanted.ShouldBeFalse();
    }

    // The chain's dialect is taken with its options, whole.
    [Fact]
    public void Resolve_ChainWithAnOption_TakesTheOption() =>
        Resolve(new InMemoryAdditionalText(GeneratorHarness.UsersPath, "SELECT 1;"), ChainOf("mysql,ansi-quotes", null))
            .Dialect.ShouldBe(new SqlDialectChoice(SqlDialect.MySql, SqlDialectOptions.AnsiQuotes));

    [Theory]
    // The chain's state of keep-comments decides.
    [InlineData("keep-comments", true)]
    [InlineData("keep-comments=off", false)]
    // No word, no comments.
    [InlineData(null, false)]
    public void Resolve_CommentsWanted_IsTheChainsStateOfKeepComments(string? chainParameters, bool expected) =>
        Resolve(new InMemoryAdditionalText(GeneratorHarness.UsersPath, ""), ChainOf(null, chainParameters))
            .CommentsWanted.ShouldBe(expected);

    [Fact]
    public void Resolve_SameFileAndSettings_GivesEqualValues()
    {
        var file = new InMemoryAdditionalText(GeneratorHarness.UsersPath, "SELECT 1;");

        Resolve(file, ChainOf("mysql", "sort-input")).ShouldBe(Resolve(file, ChainOf(" MySQL ", "sort-input")));
    }

    // The project's property reaches each file's input: on for true, in any case, and off for anything else, a missing
    // property included.
    [Theory]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData("1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Run_UnreleasedEnginesProperty_ReachesTheFilesInput(string? value, bool on) =>
        StepOutputs
            .Single<FileParseInput>(RunUsers(SqlDialect.PostgreSql, value), TrackingNames.FileParseInput)
            .Unreleased.ShouldBe(new UnreleasedEngines(on));

    // No engine is held back yet, so the switch changes nothing: a file of each dialect, with a current entry, gives
    // the same sources and diagnostics with it on as without the property.  A dialect an engine describes gets its
    // method and reports nothing; any other reports SQLSRC209.
    [Theory]
    [InlineData(nameof(SqlDialect.PostgreSql), true)]
    [InlineData(nameof(SqlDialect.SqlServer), true)]
    [InlineData(nameof(SqlDialect.MySql), false)]
    [InlineData(nameof(SqlDialect.MariaDb), false)]
    [InlineData(nameof(SqlDialect.Ansi), false)]
    public void Run_UnreleasedEnginesOn_GivesWhatARunWithoutThePropertyGives(string dialect, bool described)
    {
        var read = Enum.Parse<SqlDialect>(dialect);

        var off = RunUsers(read, null);
        var on = RunUsers(read, "true");

        off.Diagnostics.Count.ShouldBe(described ? 0 : 1);
        off.Diagnostics.ShouldAllBe(diagnostic => diagnostic.StartsWith("SQLSRC209 ", StringComparison.Ordinal));

        on.Sources.OrderBy(source => source.Key, StringComparer.Ordinal)
            .ShouldBe(off.Sources.OrderBy(source => source.Key, StringComparer.Ordinal));
        on.Diagnostics.ShouldBe(off.Diagnostics);
        on.CompilationErrors.ShouldBe(off.CompilationErrors);
    }

    // Users.sql with a current entry of GetUser, read as the dialect, for Methods with both drivers, with the property
    // of this value, or without it for null.
    private static GeneratorRun RunUsers(SqlDialect dialect, string? unreleased) =>
        GeneratorHarness.Run(
            OutputKind.Methods,
            [GeneratorHarness.SampleSourceFile],
            [
                GeneratorHarness.UsersFile,
                Testing.Generator.Sidecars.Current(GeneratorHarness.UsersFile, dialect, "GetUser"),
            ],
            references: [NpgsqlReferences.Npgsql10, SqlClientReferences.SqlClient7],
            dialect: SqlDialectName.Canonical(dialect),
            properties: unreleased is null
                ? null
                : new Dictionary<string, string?> { [UnreleasedEngines.PropertyName] = unreleased }
        );

    // A chain with this dialect and this list of generator parameters, or SettingsChain.None for neither.
    private static SettingsChain ChainOf(string? dialect, string? parameters)
    {
        if (dialect is null && parameters is null)
        {
            return SettingsChain.None;
        }

        SqlDialectChoice? choice = null;
        if (dialect is not null)
        {
            SqlDialectName.TryParse(dialect, out var parsed).ShouldBeTrue();
            choice = parsed;
        }

        return new SettingsChain(
            parameters is null
                ? SettingsLevel.None
                : new SettingsLevel { Parameters = GeneratorParameterList.ReadElements(parameters.Split(' '), [], []) },
            choice
        );
    }

    private static FileParseInput Resolve(InMemoryAdditionalText file, SettingsChain chain) =>
        FileParseInput.Resolve(file, GeneratorHarness.UsersNormalizedPath, chain, UnreleasedEngines.Off);
}
