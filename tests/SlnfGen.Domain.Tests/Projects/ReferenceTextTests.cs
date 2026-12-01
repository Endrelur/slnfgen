using Shouldly;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Domain.Tests.Projects;

/// <summary>
/// Checks that text shown in a message is shortened to the echo limit, with an ellipsis marker when it is cut.
/// </summary>
public sealed class ReferenceTextTests
{
    [Fact]
    public void Shorten_TextAtTheLimit_IsKeptWhole()
    {
        string text = new('a', ReferenceText.MaxEchoLength);

        ReferenceText.Shorten(text).ShouldBe(text);
    }

    [Fact]
    public void Shorten_TextOneOverTheLimit_IsCutToTheLimitWithAnEllipsisMarker()
    {
        string text = new('a', ReferenceText.MaxEchoLength + 1);

        string shown = ReferenceText.Shorten(text);

        shown.Length.ShouldBe(ReferenceText.MaxEchoLength);
        shown.ShouldEndWith("...");
        shown.ShouldStartWith("aaa");
    }

    [Fact]
    public void Shorten_HugeText_IsCutToTheLimit()
    {
        string text = new('b', 1_000_000);

        ReferenceText.Shorten(text).Length.ShouldBe(ReferenceText.MaxEchoLength);
    }
}
