using System;
using System.Linq;
using Shouldly;
using SqlSource.Snapshot;
using Xunit;
using static SqlSource.Testing.Snapshot.TestSidecars;

namespace SqlSource.Tests.Snapshot;

public sealed class SidecarTypeShapeTests
{
    // One instance of each record under SidecarType.
    private static readonly SidecarType[] OneOfEach =
    [
        Postgres(),
        SqlServer(),
        MySql(),
        new OtherEngineType("INTEGER"),
    ];

    // A new record fails here until it is listed above, and then until it has a shape of its own.
    [Fact]
    public void OneOfEach_Types_AreEveryRecordUnderSidecarType() =>
        OneOfEach
            .Select(static type => type.GetType())
            .ShouldBe(
                typeof(SidecarType)
                    .Assembly.GetTypes()
                    .Where(static type => type.IsSubclassOf(typeof(SidecarType)) && !type.IsAbstract),
                true
            );

    // Each record has a shape of its own, so the cast in an arm of a switch over the shape meets no other record.
    [Fact]
    public void OneOfEach_Shapes_AreEveryMemberOnce() =>
        OneOfEach.Select(static type => type.Shape).ShouldBe(Enum.GetValues<SidecarTypeShape>(), true);

    // The shape is no value of the record: it is not printed, and equality is unchanged.
    [Fact]
    public void ToString_OfARecord_DoesNotNameItsShape() =>
        Postgres().ToString().ShouldNotContain(nameof(SidecarType.Shape), Case.Sensitive);
}
