using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Shouldly;
using SqlSource.Diagnostics;
using SqlSource.Parsing;
using SqlSource.Parsing.Markers;
using SqlSource.Repository.Tests.Documentation;
using Xunit;

namespace SqlSource.Repository.Tests.Diagnostics;

// site/diagnostics.md is the list of diagnostics a user reads, under its title and one paragraph, and the table of
// areas of site/reference/errors.md lists each by its area.  These tests keep both complete: a descriptor that is
// added, removed or renamed fails them until both say the same, and its section says what reports it.
public sealed partial class DiagnosticsDocumentTests
{
    private const string HeadingPrefix = "## ";
    private const string ReportedByTheBuild = "Reported by: the build.";
    private const string ReportedByTheTool = "Reported by: the tool.";
    private const string ReportedByBoth = "Reported by: the build and the tool.";

    // The generator's descriptors and the tool's together, in the order of their ids, which is the document's.
    private static readonly ImmutableArray<DiagnosticDescriptor> AllDescriptors =
    [
        .. SqlDiagnostics.All.Concat(ToolDiagnostics.All).OrderBy(descriptor => descriptor.Id, StringComparer.Ordinal),
    ];

    // The descriptors the documents hold: all but those of DarkEngines, which only an engine not yet released reports.
    private static readonly ImmutableArray<DiagnosticDescriptor> Descriptors =
    [
        .. AllDescriptors.Where(descriptor => !DarkEngines.HoldsDiagnostic(descriptor.Id)),
    ];

    private static readonly string[] Lines = File.ReadAllLines(RepositoryRoot.Path("site", "diagnostics.md"));

    [Fact]
    public void Document_Sections_AreTheDescriptorsInOrder() =>
        Sections().Select(section => section.Id).ShouldBe(Descriptors.Select(descriptor => descriptor.Id));

    // Every help link opens a section of this page at the site's root, and only the title and one paragraph stand above
    // the first section: an index, a range of ids or a note there fails it.
    [Fact]
    public void Document_Head_IsTheTitleAndOneParagraph()
    {
        File.Exists(RepositoryRoot.Path("site", "diagnostics.md")).ShouldBeTrue();
        var head = Lines
            .TakeWhile(line => !line.StartsWith(HeadingPrefix, StringComparison.Ordinal))
            .Where(line => line.Length > 0)
            .ToList();

        head.Count.ShouldBe(2);
        head[0].ShouldBe("# Diagnostics");
        head[1].ShouldNotMatch(@"^(#|\||[-*+] |\d+\. )");
    }

    // The help link of every diagnostic is this base and the lower-case id, which is the slug of its section's heading.
    [Fact]
    public void HelpLinkBase_OfTheDiagnostics_IsTheSitesDiagnosticsPage() =>
        SqlDiagnostics.HelpLinkBase.ShouldBe(UserDocs.SiteUrl + "diagnostics.html#");

    [Fact]
    public void Document_EachSection_StartsWithItsDescriptorsTitle()
    {
        var sections = Sections().ToDictionary(section => section.Id, section => section.Body);

        foreach (var descriptor in Descriptors)
        {
            sections[descriptor.Id].FirstOrDefault(line => line.Length > 0).ShouldBe($"**{descriptor.Title}**");
        }
    }

    // Under its title each section says what reports its error: the build reports the generator's descriptors, the
    // tool its own, and a "both" line is right for either, since the tool reports some of the generator's and the build
    // two of the tool's.  Which sections say "both" is the reviewer's to check, not this test's.
    [Fact]
    public void Document_EachSection_SaysWhoReportsIt()
    {
        var sections = Sections().ToDictionary(section => section.Id, section => section.Body);
        var tools = ToolDiagnostics.All.Select(descriptor => descriptor.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var descriptor in Descriptors)
        {
            var line = LinesAfterTitle(sections[descriptor.Id]).FirstOrDefault();
            string[] allowed = tools.Contains(descriptor.Id)
                ? [ReportedByTheTool, ReportedByBoth]
                : [ReportedByTheBuild, ReportedByBoth];

            line.ShouldBeOneOf(allowed, descriptor.Id);
        }
    }

    // The errors of describing a query against its database name the database under their "Reported by" line, and no
    // other section has such a line.  Which database each names is the reviewer's to check, against the files that make
    // the errors.
    [Fact]
    public void Document_DescribingSections_NameTheirDatabase()
    {
        string[] lines = ["Database: PostgreSQL.", "Database: SQL Server.", "Database: PostgreSQL and SQL Server."];

        foreach (var (id, body) in Sections())
        {
            var number = int.Parse(id[6..], CultureInfo.InvariantCulture);
            if (number is (>= 224 and <= 236) or (>= 262 and <= 266))
            {
                LinesAfterTitle(body).Skip(1).FirstOrDefault().ShouldBeOneOf(lines, id);
            }
            else
            {
                body.ShouldNotContain(line => line.StartsWith("Database:", StringComparison.Ordinal), id);
            }
        }
    }

    // The table of areas in site/reference/errors.md links each id from one row, as ../diagnostics.md#sqlsrcNNN, and
    // the rows of all the areas together are in id order.  Fails when a descriptor is added and no row links it, when
    // an id is linked twice or no longer exists, or when an id is linked from a row out of order: a new id above the
    // last goes in the last row, or a new row.
    [Fact]
    public void ErrorsPage_AreaTable_LinksEveryDiagnosticOnceInIdOrder() =>
        ErrorsPageLinks().ShouldBe(Descriptors.Select(descriptor => "sqlsrc" + descriptor.Id[6..]));

    // The tests above pass over a diagnostic of DarkEngines.  Fails when one of its ids is no descriptor's, so that a
    // stale id fails, or when site/diagnostics.md has a section for it or site/reference/errors.md links it, so that
    // the exemption hides no diagnostic that is documented: a held diagnostic is documented when its engine launches,
    // and leaves the list then.
    [Fact]
    public void DarkDiagnostics_OfTheList_AreDescriptorsWithNoSectionAndNoLink() =>
        HeldDiagnosticProblems(
                DarkEngines.Diagnostics,
                AllDescriptors.Select(descriptor => descriptor.Id),
                Sections().Select(section => section.Id),
                ErrorsPageLinks()
            )
            .ShouldBeEmpty();

    // Fails when HeldDiagnosticProblems misses an id that is no descriptor's, or the section and the link of an id
    // that the documents hold, or reports a held id that is neither.
    [Fact]
    public void HeldDiagnosticProblems_OfMadeUpIds_FindsEachProblem() =>
        HeldDiagnosticProblems(
                ["SQLSRC999", "SQLSRC001", "SQLSRC002"],
                ["SQLSRC001", "SQLSRC002"],
                ["SQLSRC001"],
                ["sqlsrc001"]
            )
            .ShouldBe([
                "SQLSRC999 is held by DarkEngines.Diagnostics and is no descriptor's id: remove it from the list",
                "SQLSRC001 is held by DarkEngines.Diagnostics and has a section in site/diagnostics.md: a held "
                    + "diagnostic is documented when its engine launches",
                "SQLSRC001 is held by DarkEngines.Diagnostics and is linked from site/reference/errors.md: a held "
                    + "diagnostic is documented when its engine launches",
            ]);

    // The problems of the held ids, given the ids of the descriptors, the ids of the sections of
    // site/diagnostics.md and the section links of site/reference/errors.md, in the order of the held ids.
    private static List<string> HeldDiagnosticProblems(
        IEnumerable<string> held,
        IEnumerable<string> descriptors,
        IEnumerable<string> sections,
        IEnumerable<string> links
    )
    {
        var known = descriptors.ToHashSet(StringComparer.Ordinal);
        var documented = sections.ToHashSet(StringComparer.Ordinal);
        var linked = links.ToHashSet(StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var id in held)
        {
            var prefix = $"{id} is held by {nameof(DarkEngines)}.{nameof(DarkEngines.Diagnostics)} and ";
            if (!known.Contains(id))
            {
                problems.Add(prefix + "is no descriptor's id: remove it from the list");
            }

            if (documented.Contains(id))
            {
                problems.Add(
                    prefix
                        + "has a section in site/diagnostics.md: a held diagnostic is documented when its engine "
                        + "launches"
                );
            }

            if (linked.Contains("sqlsrc" + id[6..]))
            {
                problems.Add(
                    prefix
                        + "is linked from site/reference/errors.md: a held diagnostic is documented when its "
                        + "engine launches"
                );
            }
        }

        return problems;
    }

    // The ids that the table of areas of site/reference/errors.md links, as `sqlsrcNNN`, in its order.
    private static List<string> ErrorsPageLinks()
    {
        var lines = File.ReadAllLines(RepositoryRoot.Path("site", "reference", "errors.md"));
        var start = Array.IndexOf(lines, "<a id=\"errors-by-area\"></a>");
        start.ShouldBeGreaterThanOrEqualTo(0);

        return
        [
            .. lines
                .Skip(start + 1)
                .SkipWhile(line => !line.StartsWith('#'))
                .Skip(1)
                .TakeWhile(line => !line.StartsWith('#'))
                .Where(line => line.StartsWith('|'))
                .SelectMany(line => SectionLink().Matches(line).Select(match => match.Groups[1].Value)),
        ];
    }

    // The section of SQLSRC109 tells a user what the generator parameters are.  A generator parameter that is added is
    // added to GeneratorParameterNames.All and to the section together; each name, and `default`, must be in the
    // section and known to the parser.  It also goes in site/reference/generator-parameters.md, in the table and in a
    // section of its own, which SettingsReferenceTests checks.
    [Fact]
    public void Document_UnknownGeneratorParameterSection_ListsEveryGeneratorParameter()
    {
        string[] parameters = [.. GeneratorParameterNames.All, "default"];
        var section = string.Join('\n', Sections().Single(section => section.Id == "SQLSRC109").Body);

        foreach (var parameter in parameters)
        {
            section.ShouldContain($"`{parameter}`");

            var line = "-- generator: " + parameter;
            var marker = SqlMarkerReader
                .Read(line, SqlLexer.Lex(line, SqlDialectRules.Ansi).Lexemes[0], SqlDialectRules.Ansi)
                .ShouldNotBeNull();
            var errors = new List<SqlParseError>();
            new SqlGeneratorParameterScope().Read(line, marker, errors);
            errors.ShouldNotContain(error => error.Kind == SqlParseErrorKind.UnknownGeneratorParameter, parameter);
        }
    }

    [GeneratedRegex(@"\]\(\.\./diagnostics\.md#(sqlsrc\d+)\)")]
    private static partial Regex SectionLink();

    // The lines of a section after its title that are not blank.
    private static IEnumerable<string> LinesAfterTitle(List<string> body) =>
        body.Where(line => line.Length > 0).Skip(1);

    private static IEnumerable<(string Id, List<string> Body)> Sections()
    {
        (string Id, List<string> Body)? current = null;
        foreach (var line in Lines)
        {
            if (line.StartsWith(HeadingPrefix, StringComparison.Ordinal))
            {
                if (current is { } finished)
                {
                    yield return finished;
                }

                current = (line[HeadingPrefix.Length..], []);
            }
            else
            {
                current?.Body.Add(line);
            }
        }

        if (current is { } last)
        {
            yield return last;
        }
    }
}
