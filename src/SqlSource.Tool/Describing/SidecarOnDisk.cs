using System;
using System.IO;
using System.Linq;
using SqlSource.Snapshot;
using SqlSource.Snapshot.Reading;

namespace SqlSource.Tool.Describing;

/// <summary>
/// The sidecar beside a <c>.sql</c> file as a run found it.
/// </summary>
/// <param name="Path">The full path of the sidecar.</param>
/// <param name="Exists">
/// Whether something is at the path: a file, one the system will not open included, or a directory.
/// </param>
/// <param name="Text">The text of the file, or null when there is none that can be opened.</param>
/// <param name="Sidecar">
/// The sidecar, when it was read in this version of the format, whichever version of the tool wrote it.
/// <c>--check</c> compares it; a run that writes keeps an entry of it only when the entry is current.
/// </param>
/// <param name="FormatVersion">The format version of the file, or null when it is absent or malformed.</param>
/// <param name="OpenFailure">
/// The reason the system gave, when something is at the path and it could not be opened.  Null otherwise.
/// </param>
/// <param name="Unreleased">
/// Whether the <c>.sql</c> file's engine is one the switch of the unreleased engines holds,
/// <see cref="Planning.PlannedFile.Unreleased" />, which <see cref="NewerEntry" /> asks each entry's revision with.
/// </param>
internal sealed record SidecarOnDisk(
    string Path,
    bool Exists,
    string? Text,
    Sidecar? Sidecar,
    int? FormatVersion,
    string? OpenFailure,
    bool Unreleased
)
{
    /// <summary>The format version of the file, when it is higher than the tool's.</summary>
    public int? NewerFormat => FormatVersion is { } version && version > SidecarFormat.Version ? version : null;

    /// <summary>
    /// The first entry whose revision is higher than this tool's for its engine: one that a newer tool described.
    /// Null when there is none, or the entry's engine is one this tool does not know, or one not yet released in a file
    /// of an engine the switch does not hold.
    /// </summary>
    public SidecarEntry? NewerEntry =>
        Sidecar is { } sidecar
            ? sidecar.Queries.FirstOrDefault(entry =>
                DescriberRevisions.Of(entry.Engine, Unreleased) is { } revision && entry.DescriberRevision > revision
            )
            : null;

    /// <summary>
    /// Reads the sidecar of a <c>.sql</c> file.  One that is absent, that the system will not open, that is
    /// malformed, or that has a lower format version has no <see cref="Sidecar" />, and is written again.
    /// </summary>
    /// <param name="sqlPath">The <c>.sql</c> file's full path.</param>
    /// <param name="unreleased">See <see cref="Unreleased" />.</param>
    public static SidecarOnDisk Read(string sqlPath, bool unreleased)
    {
        var path = SidecarFormat.PathFor(sqlPath);
        string text;
        try
        {
            // Without a byte order mark, as the reader asks.
            text = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // No file, a directory, or a file that is locked: writing it will say so if it cannot be mended.
            var exists = File.Exists(path) || Directory.Exists(path);
            return new SidecarOnDisk(path, exists, null, null, null, exists ? exception.Message : null, unreleased);
        }

        var read = SidecarReader.Read(text, unreleased);
        return new SidecarOnDisk(
            path,
            Exists: true,
            text,
            read.Sidecar,
            read.FormatVersion,
            OpenFailure: null,
            unreleased
        );
    }
}
