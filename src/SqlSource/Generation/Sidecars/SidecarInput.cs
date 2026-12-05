using Microsoft.CodeAnalysis;
using SqlSource.Parsing;

namespace SqlSource.Generation.Sidecars;

/// <summary>
/// A <c>.sql.json</c> file whose <c>.sql</c> file a type claims: a sidecar the generator reads.
/// </summary>
/// <param name="File">
/// The file.  Compared by reference, as <see cref="FileParseInput.File" /> is: the compiler hands out the same object
/// until the file changes.
/// </param>
/// <param name="SqlPath">
/// The normalised path of its <c>.sql</c> file, spelled as the claimed paths spell it, whatever the case of the
/// sidecar's own path.
/// </param>
/// <param name="Unreleased">
/// The switch of the unreleased engines, which says whether a MySQL or MariaDB entry's types are read as the family's
/// record or as a name alone.
/// </param>
internal sealed record SidecarInput(AdditionalText File, string SqlPath, UnreleasedEngines Unreleased)
{
    /// <summary>
    /// The input of <paramref name="file" />, or null when no type claims its <c>.sql</c> file, as for a sidecar with
    /// no <c>.sql</c> file beside it: such a sidecar is never read.
    /// </summary>
    public static SidecarInput? Create(
        AdditionalText file,
        EquatableArray<string> claimedPaths,
        UnreleasedEngines unreleased
    )
    {
        if (Paths.SqlPath.SqlPathOfSidecar(file.Path) is not { } sqlPath)
        {
            return null;
        }

        var index = Paths.SqlPath.IndexOf(claimedPaths, sqlPath, static path => path);
        return index < 0 ? null : new SidecarInput(file, claimedPaths[index], unreleased);
    }
}
