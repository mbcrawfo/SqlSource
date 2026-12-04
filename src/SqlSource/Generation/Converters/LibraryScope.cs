using System;
using SqlSource.Settings;
using SqlSource.Settings.Libraries;

namespace SqlSource.Generation.Converters;

/// <summary>Which library a converter belongs to, and the engines and drivers it serves.</summary>
/// <param name="Library">The library whose types the converter converts.</param>
/// <param name="Targets">The engines and drivers the converter serves.</param>
internal sealed record LibraryScope(SqlLibrary Library, ConverterTargets Targets)
{
    /// <summary>
    /// The scope of <paramref name="library" /> that serves, for each engine, the targets <paramref name="served" />
    /// answers: <see cref="ConverterTargetsExtensions.AllOf" /> for an engine it serves whole, none for one it does
    /// not.
    /// </summary>
    public static LibraryScope Of(SqlLibrary library, Func<DatabaseEngine, ConverterTargets> served)
    {
        var targets = ConverterTargets.None;
        foreach (var engine in DatabaseEngines.All)
        {
            targets |= served(engine);
        }

        return new LibraryScope(library, targets);
    }
}
