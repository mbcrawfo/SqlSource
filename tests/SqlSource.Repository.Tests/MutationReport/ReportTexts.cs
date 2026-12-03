using System;

namespace SqlSource.Repository.Tests.MutationReport;

// What the tests of the mutation report's commands share about the text they print.
internal static class ReportTexts
{
    // The lines of an output, each ended by the system's line break.
    public static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines) + Environment.NewLine;
}
