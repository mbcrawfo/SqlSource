// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Shouldly;
using SqlSource.Generation;
using SqlSource.Generation.Sidecars;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Testing.Generator;
using Xunit;
using OutputKind = SqlSource.Settings.OutputKind;

namespace SqlSource.Tests.Generator;

// The checks of each claimed file's sidecar against what the types that claim the file need: each diagnostic, where
// it is, and which entries the checks leave usable, read from what the step of the checks gave.
public sealed class SidecarTests
{
    private const string SidecarPath = GeneratorHarness.UsersPath + ".json";

    // The name of GetUser in Users.
    private const string GetUserName = $"{GeneratorHarness.UsersPath}(1,10)-(1,17)";

    // The start of the sidecar of Users.
    private const string SidecarStart = $"{GeneratorHarness.UsersPath}.json(1,1)-(1,1)";

    [Fact]
    public void Run_MalformedSidecar_IsSqlsrc237AtTheError()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Raw(
                GeneratorHarness.UsersFile, /*lang=json,strict*/
                "{\n  \"formatVersion\": \"one\"\n}\n"
            )
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC237 {GeneratorHarness.UsersPath}.json(2,20)-(2,25): The sidecar cannot be read, because "
                + "'formatVersion' has a value of the wrong type.  Run 'sqlsource describe' to write it again.",
        ]);
        run.SeverityOf("SQLSRC237").ShouldBe(DiagnosticSeverity.Error);
        UsableEntries(run).ShouldBeEmpty();
    }

    [Fact]
    public void Run_SidecarOfANewerFormat_IsSqlsrc238AtTheStart()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Of(
                GeneratorHarness.UsersFile,
                SidecarFormat.Version + 1,
                PackageVersion.Prefix,
                CurrentEntry(GeneratorHarness.UsersFile, "GetUser")
            )
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC238 {SidecarStart}: The sidecar has format {SidecarFormat.Version + 1}, and this version of "
                + $"SqlSource reads format {SidecarFormat.Version}.  Update the SqlSource package.",
        ]);
        run.SeverityOf("SQLSRC238").ShouldBe(DiagnosticSeverity.Error);
        UsableEntries(run).ShouldBeEmpty();
    }

    [Fact]
    public void Run_SidecarOfAnOlderFormat_IsSqlsrc239AtTheStart()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Of(
                GeneratorHarness.UsersFile,
                SidecarFormat.Version - 1,
                PackageVersion.Prefix,
                CurrentEntry(GeneratorHarness.UsersFile, "GetUser")
            )
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC239 {SidecarStart}: The sidecar has format {SidecarFormat.Version - 1}, and this version of "
                + $"SqlSource reads format {SidecarFormat.Version}.  Run 'sqlsource describe' to write it again.",
        ]);
        run.SeverityOf("SQLSRC239").ShouldBe(DiagnosticSeverity.Error);
        UsableEntries(run).ShouldBeEmpty();
    }

    // What a git merge can leave, or an update of the package: an entry of an earlier describer.
    [Fact]
    public void Run_EntryOfALowerRevision_IsAWarningAtItsKeyAndTheEntryIsUsed()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Of(
                GeneratorHarness.UsersFile,
                SidecarFormat.Version,
                "0.1.0",
                CurrentEntry(GeneratorHarness.UsersFile, "GetUser") with
                {
                    DescriberRevision = 0,
                    ToolVersion = "0.1.0",
                }
            )
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC240 {GeneratorHarness.UsersPath}.json(7,5)-(7,14): The entry of 'GetUser' was described by "
                + $"sqlsource 0.1.0, and SqlSource {PackageVersion.Prefix} describes postgres queries differently.  "
                + $"Run 'sqlsource describe' with sqlsource {PackageVersion.Prefix}.",
        ]);
        run.SeverityOf("SQLSRC240").ShouldBe(DiagnosticSeverity.Warning);
        UsableEntries(run).ShouldBe(["GetUser"]);
    }

    [Fact]
    public void Run_TwoEntriesOfALowerRevision_WarnOnceAtTheFirst()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Of(
                GeneratorHarness.UsersFile,
                CurrentEntry(GeneratorHarness.UsersFile, "GetUser") with
                {
                    DescriberRevision = 0,
                },
                Sidecars.Entry("Gone", "h") with
                {
                    DescriberRevision = 0,
                }
            )
        );

        run.Diagnostics.Where(static text => text.StartsWith("SQLSRC240 ", StringComparison.Ordinal))
            .ShouldHaveSingleItem()
            .ShouldStartWith($"SQLSRC240 {GeneratorHarness.UsersPath}.json(7,5)-(7,14): The entry of 'GetUser'");
    }

    // A release that describes as the last does needs no new sidecar.
    [Fact]
    public void Run_OtherToolVersionOfTheCurrentRevision_GivesNoDiagnostic()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Of(
                GeneratorHarness.UsersFile,
                SidecarFormat.Version,
                "99.0.0",
                CurrentEntry(GeneratorHarness.UsersFile, "GetUser") with
                {
                    ToolVersion = "99.0.0",
                }
            )
        );

        run.Diagnostics.ShouldBeEmpty();
        UsableEntries(run).ShouldBe(["GetUser"]);
    }

    // An entry without the key is as current as the describer of the release that wrote it: 0.2.1 is the first.
    [Theory]
    [InlineData("0.2.0", true)]
    [InlineData("0.1.0", true)]
    [InlineData("fixture", true)]
    [InlineData("0.2.1", false)]
    [InlineData("0.3.0", false)]
    public void Run_EntryWithoutTheRevisionKey_WarnsWhenItsToolPredatesTheFirstRevision(string toolVersion, bool warns)
    {
        var sidecar = Sidecars.Of(
            GeneratorHarness.UsersFile,
            CurrentEntry(GeneratorHarness.UsersFile, "GetUser") with
            {
                ToolVersion = toolVersion,
            }
        );
        var text = sidecar.Text.ShouldNotBeNull();
        var without = text.Replace("\"describerRevision\": 1,", "", StringComparison.Ordinal);
        without.ShouldNotBe(text);

        var run = Run(OutputKind.Models, GeneratorHarness.UsersFile, Sidecars.Raw(GeneratorHarness.UsersFile, without));

        if (warns)
        {
            run.Diagnostics.ShouldHaveSingleItem()
                .ShouldContain(
                    $"The entry of 'GetUser' was described by sqlsource {toolVersion}, and "
                        + $"SqlSource {PackageVersion.Prefix}"
                );
        }
        else
        {
            run.Diagnostics.ShouldBeEmpty();
        }

        UsableEntries(run).ShouldBe(["GetUser"]);
    }

    [Fact]
    public void Run_EntryOfAHigherRevision_GivesNoDiagnostic()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Of(
                GeneratorHarness.UsersFile,
                CurrentEntry(GeneratorHarness.UsersFile, "GetUser") with
                {
                    DescriberRevision = 99,
                }
            )
        );

        run.Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void Run_EntryOfAnUnknownEngine_GivesNoSqlsrc240()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Of(
                GeneratorHarness.UsersFile,
                Sidecars.Entry(
                    "GetUser",
                    Sidecars.HashOf(GeneratorHarness.UsersFile, "GetUser", SqlDialect.PostgreSql),
                    "oracle"
                ) with
                {
                    DescriberRevision = 0,
                }
            )
        );

        run.Diagnostics.ShouldNotContain(static text => text.StartsWith("SQLSRC240 ", StringComparison.Ordinal));
        run.Diagnostics.ShouldContain(static text => text.StartsWith("SQLSRC242 ", StringComparison.Ordinal));
    }

    [Fact]
    public void Run_QueryWithoutAnEntry_IsSqlsrc241AtTheQuery()
    {
        const string Expected =
            $"SQLSRC241 {GetUserName}: The query 'GetUser' has no entry in the sidecar of its file, and its output "
            + "'models' needs one.  Run 'sqlsource describe'.";

        var withoutSidecar = Run(OutputKind.Models, GeneratorHarness.UsersFile);
        var withoutEntry = Run(OutputKind.Models, GeneratorHarness.UsersFile, Sidecars.Of(GeneratorHarness.UsersFile));

        withoutSidecar.Diagnostics.ShouldBe([Expected]);
        withoutSidecar.SeverityOf("SQLSRC241").ShouldBe(DiagnosticSeverity.Error);
        UsableEntries(withoutSidecar).ShouldBeEmpty();
        withoutEntry.Diagnostics.ShouldBe([Expected]);
        UsableEntries(withoutEntry).ShouldBeEmpty();
    }

    [Fact]
    public void Run_RepositoryQueryWithoutAnEntry_ReportsSqlsrc241()
    {
        // The type has a connection and the project its driver, so that the query's entry is its one problem.
        var source = new SourceFile(
            GeneratorHarness.SourcePath,
            GeneratorHarness
                .SampleSource(null)
                .Replace("class Sample;", "class Sample(string connectionString);", StringComparison.Ordinal)
        );

        var run = GeneratorHarness.Run(
            OutputKind.Repository,
            [source],
            [GeneratorHarness.UsersFile],
            references: [NpgsqlReferences.Npgsql10],
            dialect: "postgres"
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC241 {GetUserName}: The query 'GetUser' has no entry in the sidecar of its file, and its output "
                + "'repository' needs one.  Run 'sqlsource describe'.",
        ]);
    }

    // An entry of another engine than the file's is never usable, whether SqlSource knows the engine, as mssql, or
    // not, as oracle, which is no crash either.
    [Theory]
    [InlineData("mssql")]
    [InlineData("oracle")]
    public void Run_EntryOfAnotherEngine_IsSqlsrc242(string engine)
    {
        var entry = Sidecars.Entry(
            "GetUser",
            Sidecars.HashOf(GeneratorHarness.UsersFile, "GetUser", SqlDialect.PostgreSql),
            engine
        );

        var run = Run(OutputKind.Models, GeneratorHarness.UsersFile, Sidecars.Of(GeneratorHarness.UsersFile, entry));

        run.Diagnostics.ShouldBe([
            $"SQLSRC242 {GetUserName}: The entry of the query 'GetUser' was described for '{engine}', and the dialect "
                + "of this file is 'postgres'.  Run 'sqlsource describe'.",
        ]);
        run.SeverityOf("SQLSRC242").ShouldBe(DiagnosticSeverity.Error);
        UsableEntries(run).ShouldBeEmpty();
    }

    // The file is checked as a postgres file is: an entry that is current is usable, a stale one is SQLSRC244, and a
    // query without one is SQLSRC241.
    [Fact]
    public void Run_MssqlFile_IsCheckedAgainstItsSidecar()
    {
        var users = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetUser\nSELECT 1;\n\n-- name: CountUsers\nSELECT 2;\n\n-- name: ListUsers\nSELECT 3;\n"
        );
        var current = Sidecars.Entry("GetUser", Sidecars.HashOf(users, "GetUser", SqlDialect.SqlServer), "mssql");
        var stale = Sidecars.Entry("CountUsers", "stale", "mssql");

        var run = Run(OutputKind.Models, [users, Sidecars.Of(users, current, stale)], "mssql");

        run.Diagnostics.ShouldBe([
            $"SQLSRC244 {GeneratorHarness.UsersPath}(4,10)-(4,20): The query 'CountUsers' has changed since its entry "
                + "was written.  Run 'sqlsource describe'.",
            $"SQLSRC241 {GeneratorHarness.UsersPath}(7,10)-(7,19): The query 'ListUsers' has no entry in the sidecar "
                + "of its file, and its output 'models' needs one.  Run 'sqlsource describe'.",
        ]);
        run.SeverityOf("SQLSRC244").ShouldBe(DiagnosticSeverity.Error);
        UsableEntries(run).ShouldBe(["GetUser"]);
    }

    // An entry of postgres is not one of mssql, and the sidecar's own errors and its orphans are still found.
    [Fact]
    public void Run_MssqlFileWithASidecar_IsCheckedForTheEngineAndForTheSidecarsOwnErrors()
    {
        var current = Sidecars.Entry(
            "GetUser",
            Sidecars.HashOf(GeneratorHarness.UsersFile, "GetUser", SqlDialect.SqlServer),
            "mssql"
        );
        var ofPostgres = Sidecars.Entry(
            "GetUser",
            Sidecars.HashOf(GeneratorHarness.UsersFile, "GetUser", SqlDialect.PostgreSql)
        );

        var withOrphan = Run(
            OutputKind.Models,
            [
                GeneratorHarness.UsersFile,
                Sidecars.Of(GeneratorHarness.UsersFile, current, Sidecars.Entry("Gone", "h", "mssql")),
            ],
            "mssql"
        );
        var malformed = Run(
            OutputKind.Models,
            [GeneratorHarness.UsersFile, Sidecars.Raw(GeneratorHarness.UsersFile, "")],
            "mssql"
        );
        var wrongEngine = Run(
            OutputKind.Models,
            [GeneratorHarness.UsersFile, Sidecars.Of(GeneratorHarness.UsersFile, ofPostgres)],
            "mssql"
        );

        withOrphan.Diagnostics.ShouldBe([
            $"SQLSRC245 {GeneratorHarness.UsersPath}.json(17,5)-(17,11): The entry 'Gone' names no query of the file "
                + "that needs one.  Run 'sqlsource describe', which removes it.",
        ]);
        UsableEntries(withOrphan).ShouldBe(["GetUser"]);
        malformed.Diagnostics.ShouldBe([
            $"SQLSRC237 {SidecarStart}: The sidecar cannot be read, because it is not one JSON object.  Run "
                + "'sqlsource describe' to write it again.",
        ]);
        UsableEntries(malformed).ShouldBeEmpty();
        wrongEngine.Diagnostics.ShouldBe([
            $"SQLSRC242 {GetUserName}: The entry of the query 'GetUser' was described for 'postgres', and the "
                + "dialect of this file is 'mssql'.  Run 'sqlsource describe'.",
        ]);
        UsableEntries(wrongEngine).ShouldBeEmpty();
    }

    // SQLSRC243 is kept for an engine whose describer lands before its map, and this release has none: the file of
    // each describable dialect is checked against its sidecar, which it lacks here.
    [Fact]
    public void Run_EachDescribableDialect_IsNeverSqlsrc243()
    {
        foreach (var dialect in SqlDescribableDialects.All(UnreleasedEngines.Off))
        {
            var run = Run(OutputKind.Models, [GeneratorHarness.UsersFile], SqlDialectName.Canonical(dialect));

            run.Diagnostics.ShouldBe([
                $"SQLSRC241 {GetUserName}: The query 'GetUser' has no entry in the sidecar of its file, and its output "
                    + "'models' needs one.  Run 'sqlsource describe'.",
            ]);
        }
    }

    // At the first query that needs an entry, as the tool reports it: one setting mends the file, so its queries get
    // no error of their own, and its constants are generated as before.  The entries of those queries are not used,
    // and are no orphans.
    [Fact]
    public void Run_AnsiFileAtModels_IsOneSqlsrc209AtItsFirstQueryThatNeedsAnEntry()
    {
        var users = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetUser\n-- output: sql\nSELECT 1;\n\n-- name: CountUsers\nSELECT 2;\n\n"
                + "-- name: ListUsers\nSELECT 3;\n"
        );
        const string NotDescribable =
            $"SQLSRC209 {GeneratorHarness.UsersPath}(5,10)-(5,20): The output 'models' needs each query described by "
            + "its database, and the dialect 'ansi' has no database to ask.  Set the dialect to 'postgres' or "
            + "'mssql', or the output to 'sql'.";

        var run = Run(OutputKind.Models, [users], "ansi");
        var withEntries = Run(
            OutputKind.Models,
            [users, Sidecars.Of(users, CurrentEntry(users, "CountUsers"), CurrentEntry(users, "ListUsers"))],
            "ansi"
        );

        run.Diagnostics.ShouldBe([NotDescribable]);
        run.SeverityOf("SQLSRC209").ShouldBe(DiagnosticSeverity.Error);
        UsableEntries(run).ShouldBeEmpty();
        withEntries.Diagnostics.ShouldBe([NotDescribable]);
        UsableEntries(withEntries).ShouldBeEmpty();
        var generated = run.Sources[GeneratorHarness.SampleFile];
        generated.ShouldContain("GetUser =");
        generated.ShouldContain("CountUsers =");
        generated.ShouldContain("ListUsers =");
    }

    // A query whose token has no default cannot be described, so it is not checked against the sidecar, and its
    // entry is neither used nor an orphan.  A token with a default, even an empty one, is no error.
    [Fact]
    public void Run_TokenWithoutADefault_IsSqlsrc210AtTheQueryAndItIsNotChecked()
    {
        var users = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetUser\nSELECT 1 {{where}} {{order}} {{tail:}};\n"
        );
        var withDefaults = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetUser\nSELECT 1 {{where:WHERE true}};\n"
        );
        const string NoDefault =
            $"SQLSRC210 {GetUserName}: The token '{{0}}' has no default, which a query whose output is 'models' "
            + "needs.  Give it a default, or set the output to 'sql'.";

        var withoutSidecar = Run(OutputKind.Models, users);
        var withStaleEntry = Run(OutputKind.Models, users, Sidecars.Of(users, Sidecars.Entry("GetUser", "stale")));
        var defaulted = Run(OutputKind.Models, withDefaults);
        var ansi = Run(OutputKind.Models, [users], "ansi");

        string[] noDefaults =
        [
            NoDefault.Replace("{0}", "where", StringComparison.Ordinal),
            NoDefault.Replace("{0}", "order", StringComparison.Ordinal),
        ];
        withoutSidecar.Diagnostics.ShouldBe(noDefaults);
        withoutSidecar.SeverityOf("SQLSRC210").ShouldBe(DiagnosticSeverity.Error);
        withStaleEntry.Diagnostics.ShouldBe(noDefaults);
        UsableEntries(withStaleEntry).ShouldBeEmpty();
        defaulted.Diagnostics.ShouldBe([
            $"SQLSRC241 {GetUserName}: The query 'GetUser' has no entry in the sidecar of its file, and its output "
                + "'models' needs one.  Run 'sqlsource describe'.",
        ]);
        ansi.Diagnostics.ShouldBe([
            $"SQLSRC209 {GetUserName}: The output 'models' needs each query described by its database, and the "
                + "dialect 'ansi' has no database to ask.  Set the dialect to 'postgres' or 'mssql', or the output to "
                + "'sql'.",
            .. noDefaults,
        ]);
        ansi.Sources[GeneratorHarness.SampleFile].ShouldContain("GetUser");
    }

    // The tool reports a token without a default whatever the file's sidecar and dialect, and so does the build:
    // beside an error of the sidecar itself, and under mssql, whose file is checked as a postgres file is.
    [Fact]
    public void Run_TokenWithoutADefault_IsSqlsrc210WhateverTheSidecarAndTheDialect()
    {
        var users = new SqlFile(GeneratorHarness.UsersPath, "-- name: GetUser\nSELECT 1 {{where}};\n");
        const string NoDefault =
            $"SQLSRC210 {GetUserName}: The token 'where' has no default, which a query whose output is 'models' "
            + "needs.  Give it a default, or set the output to 'sql'.";

        var malformed = Run(OutputKind.Models, users, Sidecars.Raw(users, ""));
        var mssql = Run(OutputKind.Models, [users], "mssql");

        malformed.Diagnostics.ShouldBe([
            NoDefault,
            $"SQLSRC237 {SidecarStart}: The sidecar cannot be read, because it is not one JSON object.  Run "
                + "'sqlsource describe' to write it again.",
        ]);
        UsableEntries(malformed).ShouldBeEmpty();
        mssql.Diagnostics.ShouldBe([NoDefault]);
        UsableEntries(mssql).ShouldBeEmpty();
    }

    [Fact]
    public void Run_StaleEntry_IsSqlsrc244()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Of(GeneratorHarness.UsersFile, Sidecars.Entry("GetUser", "stale"))
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC244 {GetUserName}: The query 'GetUser' has changed since its entry was written.  Run 'sqlsource "
                + "describe'.",
        ]);
        run.SeverityOf("SQLSRC244").ShouldBe(DiagnosticSeverity.Error);
        UsableEntries(run).ShouldBeEmpty();
    }

    // A -- variable: marker takes a name out of the parameters, so an entry written before it was added, or before it
    // was removed, is stale: the parameters it describes are not the query's.
    [Theory]
    [InlineData(
        "-- name: GetUser\nSELECT 1 WHERE @author = 1;\n",
        "-- name: GetUser\n-- variable: @author\nSELECT 1 WHERE @author = 1;\n"
    )]
    [InlineData(
        "-- name: GetUser\n-- variable: @author\nSELECT 1 WHERE @author = 1;\n",
        "-- name: GetUser\nSELECT 1 WHERE @author = 1;\n"
    )]
    public void Run_EntryOfTheQueryBeforeAVariableMarkerChanged_IsSqlsrc244(string described, string now)
    {
        var before = new SqlFile(GeneratorHarness.UsersPath, described);
        var after = new SqlFile(GeneratorHarness.UsersPath, now);

        var run = Run(OutputKind.Models, after, Sidecars.Of(after, CurrentEntry(before, "GetUser")));

        run.Diagnostics.ShouldBe([
            $"SQLSRC244 {GetUserName}: The query 'GetUser' has changed since its entry was written.  Run 'sqlsource "
                + "describe'.",
        ]);
    }

    [Fact]
    public void Run_OrphanEntry_IsAWarningAtItsKey()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Of(
                GeneratorHarness.UsersFile,
                CurrentEntry(GeneratorHarness.UsersFile, "GetUser"),
                Sidecars.Entry("Gone", "h")
            )
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC245 {GeneratorHarness.UsersPath}.json(17,5)-(17,11): The entry 'Gone' names no query of the file "
                + "that needs one.  Run 'sqlsource describe', which removes it.",
        ]);
        run.SeverityOf("SQLSRC245").ShouldBe(DiagnosticSeverity.Warning);
        UsableEntries(run).ShouldBe(["GetUser"]);
    }

    // A file with parse errors has no queries, so every entry would be an orphan on each keystroke that leaves a
    // typo.  Only the checks of the sidecar itself run.
    [Fact]
    public void Run_FileWithParseErrors_GetsNoOrphanAndNoQueryError()
    {
        var users = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetUser\nSELECT 1;\n\n-- name: GetUser\nSELECT 2;\n"
        );
        const string DuplicateName =
            $"SQLSRC104 {GeneratorHarness.UsersPath}(4,10)-(4,17): The query name 'GetUser' is used more than once in "
            + "this file";

        var withEntry = Run(OutputKind.Models, users, Sidecars.Of(users, Sidecars.Entry("GetUser", "h")));
        var malformed = Run(OutputKind.Models, users, Sidecars.Raw(users, ""));

        withEntry.Diagnostics.ShouldBe([DuplicateName]);
        UsableEntries(withEntry).ShouldBeEmpty();
        malformed.Diagnostics.ShouldBe(
            [
                DuplicateName,
                $"SQLSRC237 {SidecarStart}: The sidecar cannot be read, because it is not one JSON object.  Run "
                    + "'sqlsource describe' to write it again.",
            ],
            ignoreOrder: true
        );
    }

    [Fact]
    public void Run_SidecarOfAFileNoTypeClaims_IsNotRead()
    {
        var source = GeneratorHarness
            .SampleSource(null)
            .Replace(
                "[SqlSourceGenerate(Source = \".\")]",
                "[SqlSourceGenerate(Source = \"Users.sql\")]",
                StringComparison.Ordinal
            );
        var orders = new SqlFile(GeneratorHarness.PathOf("Orders.sql"), "-- name: GetOrder\nSELECT 2;\n");

        var run = GeneratorHarness.Run(
            OutputKind.Models,
            [new SourceFile(GeneratorHarness.SourcePath, source)],
            [
                GeneratorHarness.UsersFile,
                Sidecars.Current(GeneratorHarness.UsersFile, SqlDialect.PostgreSql, "GetUser"),
                orders,
                Sidecars.Raw(orders, "{"),
            ],
            dialect: "postgres"
        );

        run.Diagnostics.ShouldBeEmpty();
        StepOutputs.Of<SidecarFile>(run, TrackingNames.SidecarFile).Select(file => file.Path).ShouldBe([SidecarPath]);
    }

    [Fact]
    public void Run_SidecarWithoutItsSqlFile_IsIgnored()
    {
        var gone = new SqlFile(GeneratorHarness.PathOf("Gone.sql"), null);

        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Current(GeneratorHarness.UsersFile, SqlDialect.PostgreSql, "GetUser"),
            Sidecars.Raw(gone, "{")
        );

        run.Diagnostics.ShouldBeEmpty();
        UsableEntries(run).ShouldBe(["GetUser"]);
    }

    [Fact]
    public void Run_FileAtSqlWithoutASidecar_GetsNothing()
    {
        var run = Run(OutputKind.Sql, GeneratorHarness.UsersFile);

        run.Diagnostics.ShouldBeEmpty();
        StepOutputs
            .Of<SidecarCheckResult>(run, TrackingNames.SidecarCheck)
            .ShouldAllBe(check => check.Diagnostics.Count == 0);
        run.Sources.Keys.ShouldContain(GeneratorHarness.SampleFile);
    }

    // Every sidecar of a claimed file is read, whatever its queries need.
    [Fact]
    public void Run_MalformedSidecarOfAFileAtSql_IsSqlsrc237()
    {
        var run = Run(
            OutputKind.Sql,
            GeneratorHarness.UsersFile,
            Sidecars.Raw(
                GeneratorHarness.UsersFile, /*lang=json,strict*/
                "{\n  \"formatVersion\": \"one\"\n}\n"
            )
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC237 {GeneratorHarness.UsersPath}.json(2,20)-(2,25): The sidecar cannot be read, because "
                + "'formatVersion' has a value of the wrong type.  Run 'sqlsource describe' to write it again.",
        ]);
    }

    [Fact]
    public void Run_EmptySidecar_IsSqlsrc237AtTheStart()
    {
        var run = Run(OutputKind.Models, GeneratorHarness.UsersFile, Sidecars.Raw(GeneratorHarness.UsersFile, ""));

        run.Diagnostics.ShouldBe([
            $"SQLSRC237 {SidecarStart}: The sidecar cannot be read, because it is not one JSON object.  Run "
                + "'sqlsource describe' to write it again.",
        ]);
        UsableEntries(run).ShouldBeEmpty();
    }

    // Names are compared ordinally, as C# compares the members they become.
    [Fact]
    public void Run_EntryNamedByAnotherCase_IsMissingAndAnOrphan()
    {
        var entry = Sidecars.Entry(
            "getuser",
            Sidecars.HashOf(GeneratorHarness.UsersFile, "GetUser", SqlDialect.PostgreSql)
        );

        var run = Run(OutputKind.Models, GeneratorHarness.UsersFile, Sidecars.Of(GeneratorHarness.UsersFile, entry));

        run.Diagnostics.ShouldBe([
            $"SQLSRC241 {GetUserName}: The query 'GetUser' has no entry in the sidecar of its file, and its output "
                + "'models' needs one.  Run 'sqlsource describe'.",
            $"SQLSRC245 {GeneratorHarness.UsersPath}.json(7,5)-(7,14): The entry 'getuser' names no query of the file "
                + "that needs one.  Run 'sqlsource describe', which removes it.",
        ]);
        UsableEntries(run).ShouldBeEmpty();
    }

    [Fact]
    public void Run_QueryAtModelsAndQueryAtSql_OnlyTheFirstNeedsAnEntry()
    {
        var users = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: GetUser\nSELECT 1;\n\n-- name: CountUsers\n-- output: sql\nSELECT 2;\n"
        );

        var withoutSidecar = Run(OutputKind.Models, users);
        var run = Run(
            OutputKind.Models,
            users,
            Sidecars.Of(users, CurrentEntry(users, "GetUser"), CurrentEntry(users, "CountUsers"))
        );

        withoutSidecar.Diagnostics.ShouldBe([
            $"SQLSRC241 {GetUserName}: The query 'GetUser' has no entry in the sidecar of its file, and its output "
                + "'models' needs one.  Run 'sqlsource describe'.",
        ]);
        run.Diagnostics.ShouldBe([
            $"SQLSRC245 {GeneratorHarness.UsersPath}.json(17,5)-(17,17): The entry 'CountUsers' names no query of the "
                + "file that needs one.  Run 'sqlsource describe', which removes it.",
        ]);
        UsableEntries(run).ShouldBe(["GetUser"]);
    }

    // Two types claim one file, whose query needs an entry: the error is reported once.
    [Fact]
    public void Run_TwoTypesThatNeedOneEntry_ReportItOnce()
    {
        var run = GeneratorHarness.Run(
            OutputKind.Models,
            [
                new SourceFile(
                    GeneratorHarness.SourcePath,
                    "using SqlSource;\n\nnamespace App;\n\n[SqlSourceGenerate(Source = \".\")]\n"
                        + "public partial class First;\n\n"
                        + "[SqlSourceGenerate(Source = \".\")]\npublic partial class Second;\n"
                ),
            ],
            [GeneratorHarness.UsersFile],
            dialect: "postgres"
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC241 {GetUserName}: The query 'GetUser' has no entry in the sidecar of its file, and its output "
                + "'models' needs one.  Run 'sqlsource describe'.",
        ]);
    }

    // A type with an error of its own gets no code, but the tool describes its files all the same, so what it needs
    // counts: its entry is no orphan, and a missing one is reported.
    [Fact]
    public void Run_TypeWithAnErrorOfItsOwn_StillNeedsItsEntries()
    {
        var source = GeneratorHarness
            .SampleSource(null)
            .Replace("public partial class", "public class", StringComparison.Ordinal);
        const string NotPartial =
            "SQLSRC001 /app/Repo/Sample.cs(6,14)-(6,20): 'Sample' must be declared partial so that SqlSource can add "
            + "members to it";

        var withEntry = GeneratorHarness.Run(
            OutputKind.Models,
            [new SourceFile(GeneratorHarness.SourcePath, source)],
            [
                GeneratorHarness.UsersFile,
                Sidecars.Current(GeneratorHarness.UsersFile, SqlDialect.PostgreSql, "GetUser"),
            ],
            dialect: "postgres"
        );
        var withoutEntry = GeneratorHarness.Run(
            OutputKind.Models,
            [new SourceFile(GeneratorHarness.SourcePath, source)],
            [GeneratorHarness.UsersFile, Sidecars.Of(GeneratorHarness.UsersFile)],
            dialect: "postgres"
        );

        withEntry.Diagnostics.ShouldBe([NotPartial]);
        UsableEntries(withEntry).ShouldBe(["GetUser"]);
        withoutEntry.Diagnostics.ShouldBe(
            [
                NotPartial,
                $"SQLSRC241 {GetUserName}: The query 'GetUser' has no entry in the sidecar of its file, and its output "
                    + "'models' needs one.  Run 'sqlsource describe'.",
            ],
            ignoreOrder: true
        );
    }

    [Fact]
    public void Run_ToolVersionWithASuffix_MatchesThePrefix()
    {
        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Of(
                GeneratorHarness.UsersFile,
                SidecarFormat.Version,
                PackageVersion.Prefix + "-dev",
                CurrentEntry(GeneratorHarness.UsersFile, "GetUser")
            )
        );

        run.Diagnostics.ShouldBeEmpty();
        UsableEntries(run).ShouldBe(["GetUser"]);
    }

    // The positions are those of the file as it is, the byte order mark included.
    [Fact]
    public void Run_SidecarWithAByteOrderMark_IsRead()
    {
        var sidecar = Sidecars.Of(
            GeneratorHarness.UsersFile,
            CurrentEntry(GeneratorHarness.UsersFile, "GetUser"),
            Sidecars.Entry("Gone", "h")
        );

        var run = Run(
            OutputKind.Models,
            GeneratorHarness.UsersFile,
            Sidecars.Raw(GeneratorHarness.UsersFile, "﻿" + sidecar.Text)
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC245 {GeneratorHarness.UsersPath}.json(17,5)-(17,11): The entry 'Gone' names no query of the file "
                + "that needs one.  Run 'sqlsource describe', which removes it.",
        ]);
        UsableEntries(run).ShouldBe(["GetUser"]);
    }

    // Of two paths that differ only by case, the one spelled as the .sql file's path with .json after it is read,
    // whichever the project lists first: it is the file the tool reads and writes.
    [Fact]
    public void Run_TwoSidecarsThatDifferOnlyByCase_ReadTheOneSpelledAsItsFile()
    {
        var current = Sidecars.Current(GeneratorHarness.UsersFile, SqlDialect.PostgreSql, "GetUser");
        var other = new SqlFile(GeneratorHarness.PathOf("users.sql.json"), "{");

        var run = Run(OutputKind.Models, GeneratorHarness.UsersFile, current, other);
        var reversed = Run(OutputKind.Models, GeneratorHarness.UsersFile, other, current);

        run.Diagnostics.ShouldBeEmpty();
        UsableEntries(run).ShouldBe(["GetUser"]);
        reversed.Diagnostics.ShouldBeEmpty();
        UsableEntries(reversed).ShouldBe(["GetUser"]);
    }

    // With neither spelled as the .sql file's path, the first the project lists is read, as the first of two such
    // .sql files is.
    [Fact]
    public void Run_TwoSidecarsNeitherSpelledAsItsFile_ReadTheFirst()
    {
        var current = new SqlFile(
            GeneratorHarness.PathOf("users.sql.json"),
            Sidecars.Current(GeneratorHarness.UsersFile, SqlDialect.PostgreSql, "GetUser").Text
        );
        var other = new SqlFile(GeneratorHarness.PathOf("USERS.sql.json"), "{");

        var run = Run(OutputKind.Models, GeneratorHarness.UsersFile, current, other);
        var reversed = Run(OutputKind.Models, GeneratorHarness.UsersFile, other, current);

        run.Diagnostics.ShouldBeEmpty();
        UsableEntries(run).ShouldBe(["GetUser"]);
        reversed.Diagnostics.ShouldBe([
            "SQLSRC237 /app/Repo/USERS.sql.json(1,2)-(1,2): The sidecar cannot be read, because it is not one JSON "
                + "object.  Run 'sqlsource describe' to write it again.",
        ]);
        UsableEntries(reversed).ShouldBeEmpty();
    }

    // Whatever a sidecar holds, an entry that failed a check is never usable.
    [Fact]
    public void Run_EveryCheck_GivesNoUsableEntryThatFailedOne()
    {
        var users = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: Current\nSELECT 1;\n\n-- name: Stale\nSELECT 2;\n\n-- name: Missing\nSELECT 3;\n\n"
                + "-- name: OtherEngine\nSELECT 4;\n"
        );
        var orders = new SqlFile(GeneratorHarness.PathOf("Orders.sql"), "-- name: GetOrder\nSELECT 5;\n");
        var items = new SqlFile(GeneratorHarness.PathOf("Items.sql"), "-- name: GetItem\nSELECT 6;\n");
        var otherEngine = Sidecars.Entry(
            "OtherEngine",
            Sidecars.HashOf(users, "OtherEngine", SqlDialect.PostgreSql),
            "mssql"
        );

        var run = Run(
            OutputKind.Models,
            users,
            Sidecars.Of(users, CurrentEntry(users, "Current"), Sidecars.Entry("Stale", "stale"), otherEngine),
            orders,
            Sidecars.Raw(orders, WithHashAsANumber(Sidecars.Of(orders, CurrentEntry(orders, "GetOrder")).Text!)),
            items,
            Sidecars.Of(items, SidecarFormat.Version + 1, PackageVersion.Prefix, CurrentEntry(items, "GetItem"))
        );

        run.Diagnostics.Select(diagnostic => diagnostic[..9])
            .ShouldBe(["SQLSRC238", "SQLSRC237", "SQLSRC244", "SQLSRC241", "SQLSRC242"], ignoreOrder: true);
        UsableEntries(run).ShouldBe(["Current"]);
    }

    // A postgres file's sidecar that a person wrote with an entry named as an unreleased engine, at revision 0: the
    // entry is no engine this version knows, with the switch off or on, so it warns no SQLSRC240, and the switch
    // changes nothing.
    [Theory]
    [InlineData(SidecarValues.Engine.MySql)]
    [InlineData(SidecarValues.Engine.MariaDb)]
    public void Run_PostgresFilesEntryOfAnUnreleasedEngineAtRevision0_WarnsNoSqlsrc240EitherWay(string engine)
    {
        // Hand-edited: the entry names another engine, as a person might write it.
        var sidecar = Sidecars.HandEdited(
            GeneratorHarness.UsersFile,
            CurrentEntry(GeneratorHarness.UsersFile, "GetUser") with
            {
                Engine = engine,
                DescriberRevision = 0,
            }
        );

        var off = RunWithSwitch(OutputKind.Models, [GeneratorHarness.UsersFile, sidecar], "postgres", on: false);
        var on = RunWithSwitch(OutputKind.Models, [GeneratorHarness.UsersFile, sidecar], "postgres", on: true);

        off.Diagnostics.ShouldNotContain(static text => text.StartsWith("SQLSRC240 ", StringComparison.Ordinal));
        on.Diagnostics.ShouldBe(off.Diagnostics);
    }

    // With the switch on, a mysql file is described by its own engine: a query that needs an entry and has none is
    // SQLSRC241, where off it is SQLSRC209.
    [Theory]
    [InlineData("mysql")]
    [InlineData("mariadb")]
    public void Run_UnreleasedEnginesFileAtModelsWithTheSwitchOn_IsSqlsrc241(string dialect) =>
        RunWithSwitch(OutputKind.Models, [GeneratorHarness.UsersFile], dialect, on: true)
            .Diagnostics.ShouldBe([
                $"SQLSRC241 {GetUserName}: The query 'GetUser' has no entry in the sidecar of its file, and its output "
                    + "'models' needs one.  Run 'sqlsource describe'.",
            ]);

    // On, a mysql file's type override is read by its own engine's rules, which read no key until unit 3-1b: int4,
    // which PostgreSQL's rules read, is an error of the file.  Off, it is read by PostgreSQL's, as before.
    [Fact]
    public void Run_MySqlFilesInt4OverrideWithTheSwitchOn_IsAnErrorOfTheFile()
    {
        var users = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- output: sql\n-- type-override: int4=long\n\n-- name: GetUser\nSELECT 1;\n"
        );

        RunWithSwitch(OutputKind.Sql, [users], "mysql", on: false).Diagnostics.ShouldBeEmpty();
        RunWithSwitch(OutputKind.Sql, [users], "mysql", on: true)
            .Diagnostics.ShouldHaveSingleItem()
            .ShouldContain("int4");
    }

    // The family shares one record of a type, but an entry is usable only in a file of its own engine: a mysql entry in
    // a mariadb file is never typed, by either engine's rules.
    [Fact]
    public void Run_MariaDbFileWithAMySqlEntryWithTheSwitchOn_IsSqlsrc242()
    {
        var entry = Sidecars.Entry(
            "GetUser",
            Sidecars.HashOf(GeneratorHarness.UsersFile, "GetUser", SqlDialect.MariaDb),
            "mysql"
        );

        var run = RunWithSwitch(
            OutputKind.Models,
            [GeneratorHarness.UsersFile, Sidecars.Of(GeneratorHarness.UsersFile, entry)],
            "mariadb",
            on: true
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC242 {GetUserName}: The entry of the query 'GetUser' was described for 'mysql', and the dialect "
                + "of this file is 'mariadb'.  Run 'sqlsource describe'.",
        ]);
        UsableEntries(run).ShouldBeEmpty();
    }

    // On, an entry of the file's own engine is asked its revision, so one of revision 0 warns.
    [Theory]
    [InlineData("mysql", (int)SqlDialect.MySql)]
    [InlineData("mariadb", (int)SqlDialect.MariaDb)]
    public void Run_UnreleasedEnginesFilesOwnEntryAtRevision0WithTheSwitchOn_WarnsSqlsrc240(string name, int dialect)
    {
        var entry = Sidecars.Entry(
            "GetUser",
            Sidecars.HashOf(GeneratorHarness.UsersFile, "GetUser", (SqlDialect)dialect),
            name
        ) with
        {
            DescriberRevision = 0,
        };

        var run = RunWithSwitch(
            OutputKind.Models,
            [GeneratorHarness.UsersFile, Sidecars.Of(GeneratorHarness.UsersFile, entry)],
            name,
            on: true
        );

        run.Diagnostics.ShouldHaveSingleItem().ShouldStartWith($"SQLSRC240 {SidecarPath}(7,5)-(7,14):");
        UsableEntries(run).ShouldBe(["GetUser"]);
    }

    // The generator's half of 0-4a, which no released dialect can show: a file read under options is hashed with them,
    // so an entry hashed with the options is usable, and one hashed with the bare dialect is stale.
    [Fact]
    public void Sidecar_EntryHashedWithoutTheFilesDialectOptions_IsStale()
    {
        const string Query = "-- name: GetUser\nSELECT 1;\n";
        var users = new SqlFile(GeneratorHarness.UsersPath, "-- dialect: mysql,ansi-quotes\n\n" + Query);
        var withOptions = Sidecars.Entry("GetUser", Sidecars.HashOf(users, "GetUser", SqlDialect.MySql), "mysql");
        var bare = Sidecars.Entry(
            "GetUser",
            Sidecars.HashOf(new SqlFile(GeneratorHarness.UsersPath, Query), "GetUser", SqlDialect.MySql),
            "mysql"
        );
        withOptions.Hash.ShouldNotBe(bare.Hash);

        var usable = RunWithSwitch(OutputKind.Models, [users, Sidecars.Of(users, withOptions)], "mysql", on: true);
        var stale = RunWithSwitch(OutputKind.Models, [users, Sidecars.HandEdited(users, bare)], "mysql", on: true);

        usable.Diagnostics.ShouldBeEmpty();
        UsableEntries(usable).ShouldBe(["GetUser"]);
        stale.Diagnostics.ShouldHaveSingleItem().ShouldStartWith("SQLSRC244 ");
        UsableEntries(stale).ShouldBeEmpty();
    }

    private static GeneratorRun Run(OutputKind output, params SqlFile[] files) => Run(output, files, "postgres");

    private static GeneratorRun Run(OutputKind output, SqlFile[] files, string dialect) =>
        GeneratorHarness.RunSample(output, files, dialect: dialect);

    // A run with the switch of the unreleased engines on, or without the property.
    private static GeneratorRun RunWithSwitch(OutputKind output, SqlFile[] files, string dialect, bool on) =>
        GeneratorHarness.Run(
            output,
            [GeneratorHarness.SampleSourceFile],
            files,
            dialect: dialect,
            properties: on ? new Dictionary<string, string?> { [UnreleasedEngines.PropertyName] = "true" } : null
        );

    // The text of a sidecar whose hash is a number, which makes it malformed: every other key is as it was.
    private static string WithHashAsANumber(string text) =>
        text.Replace("\"hash\": ", "\"hash\": 1, \"was\": ", StringComparison.Ordinal);

    // A current entry of the query under postgres.
    private static SidecarEntry CurrentEntry(SqlFile file, string name) =>
        Sidecars.Entry(name, Sidecars.HashOf(file, name, SqlDialect.PostgreSql));

    // The names of the usable entries of every file, from what the step of the checks gave.
    private static string[] UsableEntries(GeneratorRun run) =>
        [
            .. StepOutputs
                .Of<SidecarCheckResult>(run, TrackingNames.SidecarCheck)
                .SelectMany(check => check.UsableEntries)
                .Select(entry => entry.Name),
        ];
}
