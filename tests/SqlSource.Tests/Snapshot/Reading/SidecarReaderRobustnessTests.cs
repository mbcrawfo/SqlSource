using System;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.Text;
using Shouldly;
using SqlSource.Snapshot;
using SqlSource.Snapshot.Reading;
using Xunit;
using static SqlSource.Testing.Snapshot.TestSidecars;

namespace SqlSource.Tests.Snapshot.Reading;

// A sidecar is a committed file that people merge, reformat and cut short.  Nothing that happens to one may make
// the reader throw: an exception in the generator costs every type its generated code.
public sealed partial class SidecarReaderRobustnessTests
{
    // The usual way a sidecar becomes unreadable.
    [Fact]
    public void Read_FileWithAMergeConflict_IsInvalidJsonAtTheMarker()
    {
        // The file's own version: each entry's has a deeper indent.
        const string Line = "\n  \"toolVersion\": \"0.4.0\",";
        var text = SidecarExamples
            .Read(SidecarExamples.Users)
            .Replace(
                Line,
                "\n<<<<<<< HEAD" + Line + "\n=======\n  \"toolVersion\": \"0.5.0\",\n>>>>>>> theirs",
                StringComparison.Ordinal
            );

        var result = SidecarReader.Read(text, unreleased: false);

        result.Error.ShouldBe(
            new SidecarError(
                SidecarErrorKind.InvalidJson,
                new TextSpan(text.IndexOf("<<<<<<<", StringComparison.Ordinal), 1),
                null
            )
        );
    }

    // The theories over the examples read with the unreleased engines on, so that the family's examples reach the
    // reader of their type; it changes nothing for the other engines' examples.
    [Theory]
    [InlineData(SidecarExamples.Users)]
    [InlineData(SidecarExamples.Orders)]
    [InlineData(SidecarExamples.Products)]
    [InlineData(SidecarExamples.Customers)]
    public void Read_FileCutShortAnywhere_IsInvalidJson(string name)
    {
        var text = SidecarExamples.Read(name).TrimEnd();

        for (var length = 0; length < text.Length; length++)
        {
            var result = SidecarReader.Read(text[..length], unreleased: true);

            result.Error.ShouldNotBeNull().Kind.ShouldBe(SidecarErrorKind.InvalidJson, $"at length {length}");
        }
    }

    [Theory]
    [InlineData(SidecarExamples.Users)]
    [InlineData(SidecarExamples.Orders)]
    [InlineData(SidecarExamples.Products)]
    [InlineData(SidecarExamples.Customers)]
    public void Read_FileDamagedAnywhere_ReturnsOneOfItsThreeStates(string name)
    {
        const string Replacements = "\"{}[]:,\\0x \n-.eu";
        var text = SidecarExamples.Read(name);

        for (var offset = 0; offset < text.Length; offset += 13)
        {
            ShouldBeOneState(SidecarReader.Read(text.Remove(offset, 1), unreleased: true));
            foreach (var replacement in Replacements)
            {
                var damaged = text[..offset] + replacement + text[(offset + 1)..];

                ShouldBeOneState(SidecarReader.Read(damaged, unreleased: true));
            }
        }
    }

    // The examples are in the tool's order, where an entry's arrays are read where they stand.  This file is in the
    // opposite order, where they are passed over and read later, a path no file of the tool takes.
    [Fact]
    public void Read_ReorderedFileCutShortOrDamagedAnywhere_ReturnsOneOfItsThreeStates()
    {
        const string Replacements = "\"{}[]:,\\0x \n-.eu";
        var text = SidecarReaderTests.Reordered;
        _ = SidecarReader.Read(text, unreleased: false).Sidecar.ShouldNotBeNull();

        for (var offset = 0; offset < text.Length; offset++)
        {
            SidecarReader
                .Read(text[..offset], unreleased: false)
                .Error.ShouldNotBeNull()
                .Kind.ShouldBe(SidecarErrorKind.InvalidJson, $"at length {offset}");
            ShouldBeOneState(SidecarReader.Read(text.Remove(offset, 1), unreleased: false));
            foreach (var replacement in Replacements)
            {
                var damaged = text[..offset] + replacement + text[(offset + 1)..];

                ShouldBeOneState(SidecarReader.Read(damaged, unreleased: false));
            }
        }
    }

    [Theory]
    [InlineData(SidecarExamples.Users)]
    [InlineData(SidecarExamples.Orders)]
    [InlineData(SidecarExamples.Products)]
    [InlineData(SidecarExamples.Customers)]
    public void Read_FileAnEditorRewrote_ReadsTheSameModel(string name)
    {
        var text = SidecarExamples.Read(name);
        var expected = WithoutSpans(SidecarReader.Read(text, unreleased: true).Sidecar.ShouldNotBeNull());

        Reread(text.Replace("\n", "\r\n", StringComparison.Ordinal)).ShouldBe(expected);
        Reread(Indentation().Replace(text, match => new string('\t', match.Length / 2))).ShouldBe(expected);
        Reread(LineBreaks().Replace(text, string.Empty)).ShouldBe(expected);
        Reread("\n\n" + text + "\n\n").ShouldBe(expected);
    }

    private static Sidecar Reread(string text) =>
        WithoutSpans(SidecarReader.Read(text, unreleased: true).Sidecar.ShouldNotBeNull());

    private static void ShouldBeOneState(SidecarReadResult result)
    {
        if (result.Error is not null)
        {
            result.Sidecar.ShouldBeNull();
            result.FormatVersion.ShouldBeNull();
            return;
        }

        _ = result.FormatVersion.ShouldNotBeNull();
        (result.Sidecar is not null).ShouldBe(result.FormatVersion == SidecarFormat.Version);
    }

    [GeneratedRegex("^ +", RegexOptions.Multiline)]
    private static partial Regex Indentation();

    [GeneratedRegex("\n *")]
    private static partial Regex LineBreaks();
}
