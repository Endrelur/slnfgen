using Shouldly;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks that property expansion stops at the length limit of a followed reference, so that a huge property value or a
/// reference with many properties cannot build an unbounded string.
/// </summary>
public sealed class MSBuildPropertyExpanderTests
{
    private const int Limit = ReferenceText.MaxFollowedLength;

    private static readonly ProjectPath ProjectDirectory = ProjectPath.From("/repo/src/App");

    [Fact]
    public void Expand_TextExactlyAtTheLimit_IsExpanded()
    {
        string text = new('a', Limit);

        ExpansionOutcome outcome = Expander().Expand(text);

        outcome.Text.ShouldBe(text);
    }

    [Fact]
    public void Expand_TextOneOverTheLimit_IsTooLong()
    {
        string text = new('a', Limit + 1);

        ExpansionOutcome outcome = Expander().Expand(text);

        outcome.Text.ShouldBeNull();
        outcome.FailureKind.ShouldBe(UnresolvedReferenceKind.TooLong);
    }

    [Fact]
    public void Expand_PropertyWithExactlyTheRemainingLength_IsExpanded()
    {
        ExpansionOutcome outcome = Expander("P", new string('p', Limit - 3)).Expand("$(P)\\x");

        outcome.Text.ShouldBe(new string('p', Limit - 3) + "\\x");
    }

    [Fact]
    public void Expand_HugePropertyValue_IsTooLongWithoutBuildingTheValue()
    {
        ExpansionOutcome outcome = Expander("P", new string('a', 1_000_000)).Expand("$(P)");

        outcome.FailureKind.ShouldBe(UnresolvedReferenceKind.TooLong);
    }

    [Fact]
    public void Expand_ManyReferencesToAHugeValue_IsTooLongAtTheFirstOverflow()
    {
        string text = string.Concat(Enumerable.Repeat("$(P)", 200));

        ExpansionOutcome outcome = Expander("P", new string('a', 100_000)).Expand(text);

        outcome.FailureKind.ShouldBe(UnresolvedReferenceKind.TooLong);
    }

    [Fact]
    public void Expand_LiteralTextOverTheLimit_IsTooLong()
    {
        string text = "lib/" + new string('x', Limit);

        ExpansionOutcome outcome = Expander().Expand(text);

        outcome.FailureKind.ShouldBe(UnresolvedReferenceKind.TooLong);
    }

    [Fact]
    public void Expand_UndefinedProperty_IsStillUndefinedProperty()
    {
        ExpansionOutcome outcome = Expander().Expand("$(Foo)\\Lib.csproj");

        outcome.FailureKind.ShouldBe(UnresolvedReferenceKind.UndefinedProperty);
        outcome.Reason.ShouldBe("property 'Foo' is not defined");
    }

    private static MSBuildPropertyExpander Expander()
    {
        Dictionary<string, string> properties = new(StringComparer.OrdinalIgnoreCase);
        return new MSBuildPropertyExpander(ProjectDirectory, properties);
    }

    private static MSBuildPropertyExpander Expander(string name, string value)
    {
        Dictionary<string, string> properties = new(StringComparer.OrdinalIgnoreCase)
        {
            [name] = value,
        };
        return new MSBuildPropertyExpander(ProjectDirectory, properties);
    }
}
