using Shouldly;
using SlnfGen.Infrastructure.Projects.Evaluation;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the three-valued logic of the conditions: a False operand decides an And even when the other operand is Unknown, and
/// a True operand decides an Or whichever side it is on. An Unknown that is not decided by the other side stays Unknown.
/// </summary>
public sealed class VerdictTests
{
    private static readonly Verdict Yes = Verdict.True;
    private static readonly Verdict No = Verdict.False;
    private static readonly Verdict Maybe = Verdict.Unknown("reason");

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void And_OfKnownValues_IsTheLogicalAnd(bool left, bool right, bool expected)
    {
        Verdict.And(Verdict.Of(left), Verdict.Of(right)).IsTrue.ShouldBe(expected);
    }

    [Fact]
    public void And_UnknownWithFalse_IsFalse()
    {
        Verdict.And(Maybe, No).IsFalse.ShouldBeTrue();
    }

    [Fact]
    public void And_FalseWithUnknown_IsFalse()
    {
        Verdict.And(No, Maybe).IsFalse.ShouldBeTrue();
    }

    [Fact]
    public void And_UnknownWithTrue_IsUnknown()
    {
        Verdict.And(Maybe, Yes).IsUnknown.ShouldBeTrue();
    }

    [Fact]
    public void And_TrueWithUnknown_IsUnknown()
    {
        Verdict.And(Yes, Maybe).IsUnknown.ShouldBeTrue();
    }

    [Fact]
    public void Or_UnknownWithTrue_IsTrue()
    {
        Verdict.Or(Maybe, Yes).IsTrue.ShouldBeTrue();
    }

    [Fact]
    public void Or_TrueWithUnknown_IsTrue()
    {
        Verdict.Or(Yes, Maybe).IsTrue.ShouldBeTrue();
    }

    [Fact]
    public void Or_UnknownWithFalse_IsUnknown()
    {
        Verdict.Or(Maybe, No).IsUnknown.ShouldBeTrue();
    }

    [Fact]
    public void Or_FalseWithUnknown_IsUnknown()
    {
        Verdict.Or(No, Maybe).IsUnknown.ShouldBeTrue();
    }

    [Fact]
    public void Or_OfFalseValues_IsFalse()
    {
        Verdict.Or(No, No).IsFalse.ShouldBeTrue();
    }
}
