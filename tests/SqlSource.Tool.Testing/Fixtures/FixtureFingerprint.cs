using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Shouldly;
using SqlSource.Snapshot;
using SqlSource.Snapshot.Reading;

namespace SqlSource.Tool.Testing.Fixtures;

// The fingerprint of a fixture case's expected.json: a hash of the entry without what a user's entry may differ in
// from one describe to the next, so a change to it is a change to what the describer writes.  The guard of
// tests/SqlSource.Tool.Tests/Describing/DescriberRevisionGuardTests.cs compares it with revision.json.
internal static class FixtureFingerprint
{
    // Lowercase hex SHA-256 of the entry, written as a sidecar of its own with the informational keys cleared: the
    // location of its name, the versions, the server's version, the plan and the table match, the provenance of each
    // type and nullability, and the identity and computed flags of a column.  The revision is cleared too, since it
    // is what a change to the entry decides.
    public static string Of(string expectedJson)
    {
        var read = SidecarReader.Read(expectedJson, unreleased: true).Sidecar.ShouldNotBeNull();
        var entry = read.Queries.ShouldHaveSingleItem();
        var cleared = entry with
        {
            NameSpan = default,
            ToolVersion = "",
            DescriberRevision = 0,
            ServerVersion = null,
            Plan = null,
            TableMatch = null,
            Parameters = new EquatableArray<SidecarParameter>([
                .. entry.Parameters.Select(static parameter => parameter with { TypeSource = null }),
            ]),
            Columns = entry.Columns is { } columns
                ? new EquatableArray<SidecarColumn>([
                    .. columns.Select(static column =>
                        column with
                        {
                            NullableSource = null,
                            Identity = null,
                            Computed = null,
                        }
                    ),
                ])
                : null,
        };

        var text = SidecarWriter.Write(new Sidecar(1, "", new EquatableArray<SidecarEntry>([cleared])));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
