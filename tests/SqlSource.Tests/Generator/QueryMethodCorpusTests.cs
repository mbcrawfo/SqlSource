// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Shouldly;
using SqlSource.Testing.Generator.Corpus;
using Xunit;

namespace SqlSource.Tests.Generator;

// The golden corpus of query methods: each case's run, every generated file and every diagnostic, is the text of its
// golden file.  SQLSOURCE_UPDATE_GOLDEN=1 writes the files instead; see "The golden corpus of query methods" in
// tests/README.md.
public sealed class QueryMethodCorpusTests
{
    // Each case, with the trait engine, so that `--filter-trait "engine=postgres"` runs one engine's cases.
    public static IEnumerable<TheoryDataRow<string>> CaseNames =>
        QueryMethodCorpus
            .Cases.Select(@case => new TheoryDataRow<string>(@case.Name).WithTrait("engine", @case.Engine.Name))
            .Concat(
                QueryMethodCorpus.UnreleasedOff.Select(@case =>
                    new TheoryDataRow<string>(@case.Name).WithTrait("engine", "unreleased-off")
                )
            );

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void Run_Case_MatchesItsGoldenFile(string name) =>
        GoldenFiles.Check(name, GoldenFiles.Render(name, QueryMethodCorpus.RunCase(name)));

    [Fact]
    public void ListCases_ShareNamingNoSharedScenario_Throws()
    {
        var engine = CorpusEngine.MySql with { Shares = ["shapes", "nope"] };

        var exception = Should.Throw<InvalidOperationException>(() => QueryMethodCorpus.ListCases([engine]));

        exception.Message.ShouldContain("nope");
    }

    [Fact]
    public void Cases_FamilyRows_RunTheirSharesAndTheirOwn() =>
        QueryMethodCorpus
            .Cases.Where(@case => @case.Engine.Name is "mysql" or "mariadb")
            .Select(@case => @case.Name)
            .ShouldBe([
                "mysql/shapes",
                "mysql/shapes-sync",
                "mysql/char36",
                "mariadb/shapes",
                "mariadb/shapes-sync",
                "mariadb/char36",
            ]);

    // A golden file of a case that was renamed or removed fails here, and the opt-in deletes it.
    [Fact]
    public void GoldenFolder_EveryFile_IsACase()
    {
        var names = QueryMethodCorpus
            .Cases.Select(@case => @case.Name)
            .Concat(QueryMethodCorpus.UnreleasedOff.Select(@case => @case.Name))
            .ToArray();
        if (GoldenFiles.IsUpdating)
        {
            foreach (var leftover in GoldenFiles.Leftovers(names))
            {
                File.Delete(GoldenFiles.PathOf(leftover));
            }
        }

        GoldenFiles.Leftovers(names).ShouldBeEmpty();
    }
}
