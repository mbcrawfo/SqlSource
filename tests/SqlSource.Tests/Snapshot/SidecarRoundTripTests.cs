using System.Collections.Generic;
using System.Linq;
using Shouldly;
using SqlSource.Snapshot;
using SqlSource.Snapshot.Reading;
using Xunit;
using static SqlSource.Testing.Snapshot.TestSidecars;

namespace SqlSource.Tests.Snapshot;

public sealed class SidecarRoundTripTests
{
    private const int Seed = 20261009;

    private const int Count = 200;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Write_AnySidecar_ReadsBackEqualAndWritesTheSameTextAgain(bool lenient)
    {
        foreach (var sidecar in Samples(lenient))
        {
            var text = SidecarWriter.Write(sidecar);

            var result = SidecarReader.Read(text, unreleased: true);

            result.Error.ShouldBeNull(text);
            var read = result.Sidecar.ShouldNotBeNull();
            WithoutSpans(read).ShouldBe(sidecar, text);
            SidecarWriter.Write(read).ShouldBe(text);
        }
    }

    // The samples are worth what they cover: each engine and each kind.
    [Fact]
    public void Samples_AsTheToolBuildsThem_HoldEveryEngineAndEveryKind()
    {
        var samples = Samples(lenient: false);
        var types = samples.SelectMany(Types).ToList();

        samples
            .SelectMany(sidecar => sidecar.Queries)
            .Select(entry => entry.Engine)
            .Distinct()
            .Order()
            .ShouldBe([
                SidecarValues.Engine.MariaDb,
                SidecarValues.Engine.SqlServer,
                SidecarValues.Engine.MySql,
                SidecarValues.Engine.Postgres,
            ]);
        types.OfType<SqlServerType>().ShouldNotBeEmpty();
        types.OfType<MySqlType>().ShouldContain(type => type.Labels != null);
        types.OfType<MySqlType>().ShouldContain(type => type.FractionalSeconds != null);
        types
            .OfType<PostgresType>()
            .Select(type => type.Kind)
            .Distinct()
            .Order()
            .ShouldBe(["array", "base", "composite", "domain", "enum", "multirange", "range"]);
        types.OfType<OtherEngineType>().ShouldBeEmpty();
    }

    // A bind name is read only on a parameter's own type, so the round trip is worth what the samples hold of it.
    [Fact]
    public void Samples_AsTheToolBuildsThem_HoldABindNameOnParameterTypesAndOnNoOtherType()
    {
        var samples = Samples(lenient: false);
        var entries = samples.SelectMany(sidecar => sidecar.Queries).ToList();
        var parameterTypes = entries.SelectMany(entry => entry.Parameters).Select(parameter => parameter.Type).ToList();
        var columnTypes = entries
            .SelectMany(entry => entry.Columns ?? Of<SidecarColumn>())
            .Select(column => column.Type);

        foreach (
            var engine in new[]
            {
                SidecarValues.Engine.Postgres,
                SidecarValues.Engine.SqlServer,
                SidecarValues.Engine.MySql,
                SidecarValues.Engine.MariaDb,
            }
        )
        {
            entries
                .Where(entry => entry.Engine == engine)
                .SelectMany(entry => entry.Parameters)
                .ShouldContain(parameter => parameter.Type != null && parameter.Type.BindName != null);
        }

        parameterTypes.ShouldContain(type => type != null && type.BindName == null);
        columnTypes.SelectMany(Flatten).ShouldAllBe(type => type.BindName == null);
        parameterTypes.SelectMany(type => Flatten(type).Skip(1)).ShouldAllBe(type => type.BindName == null);
    }

    [Fact]
    public void Samples_AsAReaderMayFindThem_HoldWhatTheToolNeverWrites()
    {
        var samples = Samples(lenient: true);
        var entries = samples.SelectMany(sidecar => sidecar.Queries).ToList();
        var types = samples.SelectMany(Types).ToList();

        types.OfType<OtherEngineType>().ShouldNotBeEmpty();
        types.OfType<PostgresType>().ShouldContain(type => type.Kind == SidecarFaker.UnknownKind);
        entries.ShouldContain(entry => entry.Database == null);
        entries.ShouldContain(entry => entry.Plan == "future-value");
        entries.ShouldContain(entry => entry.Columns != null && entry.Columns.Value.Count == 0);
    }

    internal static List<Sidecar> Samples(bool lenient)
    {
        var faker = new SidecarFaker(Seed, lenient);
        return [.. Enumerable.Range(0, Count).Select(_ => faker.Next())];
    }

    // Every type of a sidecar, the ones inside another included.
    private static IEnumerable<SidecarType> Types(Sidecar sidecar)
    {
        foreach (var entry in sidecar.Queries)
        {
            var types = entry
                .Parameters.Select(parameter => parameter.Type)
                .Concat((entry.Columns ?? Of<SidecarColumn>()).Select(column => (SidecarType?)column.Type));
            foreach (var type in types.SelectMany(Flatten))
            {
                yield return type;
            }
        }
    }

    private static IEnumerable<SidecarType> Flatten(SidecarType? type)
    {
        if (type is null)
        {
            yield break;
        }

        yield return type;
        if (type is PostgresType postgres)
        {
            foreach (var inner in new[] { postgres.Element, postgres.Base, postgres.Subtype }.SelectMany(Flatten))
            {
                yield return inner;
            }
        }
    }
}
