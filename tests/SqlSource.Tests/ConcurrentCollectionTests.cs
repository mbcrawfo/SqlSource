using System.Runtime;
using Shouldly;
using Xunit;

namespace SqlSource.Tests;

public sealed class ConcurrentCollectionTests
{
    // SqlSource.Tests.csproj turns concurrent garbage collection off and says why: the allocation tests depend on it.
    [Fact]
    public void LatencyMode_OfTheTests_IsBatch() => GCSettings.LatencyMode.ShouldBe(GCLatencyMode.Batch);
}
