using System;
using Shouldly;
using SqlSource.Tool.Bundles.Renaming;
using SqlSource.Tool.Testing.Bundles;
using Xunit;

namespace SqlSource.Tool.Tests.Bundles.Renaming;

public sealed class RenamingRunTests
{
    // A catalog's name and a token's are compared as written; another name of the query file as it reads there.
    [Theory]
    [InlineData(nameof(NameClass.Schema), true)]
    [InlineData(nameof(NameClass.Table), true)]
    [InlineData(nameof(NameClass.Column), true)]
    [InlineData(nameof(NameClass.Alias), true)]
    [InlineData(nameof(NameClass.Function), true)]
    [InlineData(nameof(NameClass.Type), true)]
    [InlineData(nameof(NameClass.Index), true)]
    [InlineData(nameof(NameClass.Token), true)]
    [InlineData(nameof(NameClass.Parameter), false)]
    [InlineData(nameof(NameClass.Query), false)]
    [InlineData(nameof(NameClass.Database), false)]
    [InlineData(nameof(NameClass.Literal), false)]
    public void IsQuoted_Class_IsWhetherItIsComparedAsWritten(string cls, bool quoted) =>
        RenamingRun.IsQuoted(Enum.Parse<NameClass>(cls)).ShouldBe(quoted);

    // A name that is a mark alone has a mark to the generator, and no stem for the renaming to rename.
    [Theory]
    [InlineData("id?", "id", "?")]
    [InlineData("id!", "id", "!")]
    [InlineData("id", "id", "")]
    [InlineData("?", "?", "")]
    [InlineData("!", "!", "")]
    public void MarkOf_Name_IsItsStemAndMark(string name, string stem, string mark) =>
        RenamingRun.MarkOf(name).ShouldBe((stem, mark));

    // The query file is lexed by its own choice.  Under ansi-quotes a backslash does not escape in "...", so the
    // region ends before @p, which is a parameter; under mysql's default it escapes the quote, and @p is inside.
    [Theory]
    [InlineData("mysql,ansi-quotes", true)]
    [InlineData("mysql", false)]
    public void For_QueryFile_IsLexedByItsDialectsOptions(string dialect, bool isParameter)
    {
        var engine = new FakeEngineRenaming(Parsing.SqlDialect.MySql);
        var mapping = new NameMapping(BundleRenamings.Key(1), engine.Fold, engine.Spelled);
        var query = "-- dialect: " + dialect + "\n-- name: Q\nSELECT \"\\\", @p -- \"\n";

        var run = RenamingRun.For(engine, mapping, query, RenamingCopies.None);
        run.RegisterParameters();

        mapping.IsMapped("p", quoted: false).ShouldBe(isParameter);
    }

    // The SQL renamer is given the run's rules, so query.sql is renamed by the options it is read by: under
    // ansi-quotes @p is renamed as a parameter, and under mysql's default it is part of the quoted region.
    [Theory]
    [InlineData("mysql,ansi-quotes", true)]
    [InlineData("mysql", false)]
    public void RenameQueryFile_QueryFile_IsRenamedByItsDialectsOptions(string dialect, bool isParameter)
    {
        var engine = new FakeEngineRenaming(Parsing.SqlDialect.MySql);
        var mapping = new NameMapping(BundleRenamings.Key(1), engine.Fold, engine.Spelled);
        var query = "-- dialect: " + dialect + "\n-- name: Q\nSELECT \"\\\", @p -- \"\n";
        var run = RenamingRun.For(engine, mapping, query, RenamingCopies.None);
        run.RegisterParameters();

        var renamed = run.RenameQueryFile(query);

        renamed
            .Contains("@" + mapping.Name("p", quoted: false, NameClass.Parameter), StringComparison.Ordinal)
            .ShouldBe(isParameter);
    }
}
