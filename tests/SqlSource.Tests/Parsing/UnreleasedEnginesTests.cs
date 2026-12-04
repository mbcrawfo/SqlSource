using Shouldly;
using SqlSource.Parsing;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Parsing;

public sealed class UnreleasedEnginesTests
{
    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    [InlineData("True")]
    public void Of_TrueInAnyCase_IsOn(string value) => UnreleasedEngines.Of(value).On.ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1")]
    [InlineData(" true")]
    [InlineData("false")]
    public void Of_AnythingElse_IsOff(string? value) => UnreleasedEngines.Of(value).On.ShouldBeFalse();

    [Fact]
    public void Off_AsWrittenAtACall_IsNotOn() => UnreleasedEngines.Off.On.ShouldBeFalse();

    [Fact]
    public void Holds_EveryEngine_IsFalseInThisRelease()
    {
        foreach (var engine in DatabaseEngines.All)
        {
            UnreleasedEngines.Holds(engine).ShouldBeFalse(engine.ToString());
        }
    }
}
