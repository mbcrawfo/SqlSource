// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using Microsoft.CodeAnalysis;
using Shouldly;
using SqlSource.Generation;
using SqlSource.Generation.Types.Drivers;
using SqlSource.Testing.Generator;
using Xunit;
using OutputKind = SqlSource.Settings.OutputKind;

namespace SqlSource.Tests.Generator;

// The probe of the MySqlConnector a project references, against the driver itself.  It reads no version, so it finds
// nothing below a floor or newer than known.  Each run is of a query at Sql, since the probe runs for the compilation
// whatever the output.
public sealed class MySqlConnectorProbeTests
{
    [Fact]
    public void Read_MySqlConnector3_IsReferencedAndFindsNothing()
    {
        var probe = ProbeOf([MySqlConnectorReferences.MySqlConnector3]);

        probe.ShouldBe(new MySqlConnectorProbe(true));
        probe.IsBelowTheFloor.ShouldBeFalse();
        probe.Findings.ShouldBeEmpty();
    }

    [Fact]
    public void Read_NoDriver_IsNotReferenced()
    {
        var probe = ProbeOf([]);

        probe.ShouldBe(new MySqlConnectorProbe(false));
        probe.IsBelowTheFloor.ShouldBeFalse();
        probe.Findings.ShouldBeEmpty();
    }

    // The drivers' record carries the probe beside the others, which the other drivers leave alone.
    [Fact]
    public void Run_MySqlConnector3_ReachesTheReferencedDrivers()
    {
        var run = GeneratorHarness.RunSample(
            OutputKind.Sql,
            [GeneratorHarness.UsersFile],
            references: [MySqlConnectorReferences.MySqlConnector3]
        );

        var drivers = StepOutputs.Single<ReferencedDrivers>(run, TrackingNames.ReferencedDrivers);
        drivers.MySqlConnector.ShouldBe(new MySqlConnectorProbe(true));
        drivers.Npgsql.Referenced.ShouldBeFalse();
        drivers.SqlClient.Referenced.ShouldBeFalse();
    }

    private static MySqlConnectorProbe ProbeOf(MetadataReference[] references)
    {
        var run = GeneratorHarness.RunSample(OutputKind.Sql, [GeneratorHarness.UsersFile], references: references);

        return StepOutputs.Single<MySqlConnectorProbe>(run, TrackingNames.MySqlConnectorProbe);
    }
}
