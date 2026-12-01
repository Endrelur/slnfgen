using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Domain.Tests.Versions;

/// <summary>
/// Checks the parsing and the precedence rules of semantic versions, which decide whether an update is newer.
/// </summary>
public sealed class SemanticVersionTests
{
    [Fact]
    public void Parse_AcceptsACoreVersion()
    {
        SemanticVersion version = Parsed("0.1.0");

        version.Major.ShouldBe(0);
        version.Minor.ShouldBe(1);
        version.Patch.ShouldBe(0);
        version.PreRelease.ShouldBeNull();
        version.IsPreRelease.ShouldBeFalse();
    }

    [Fact]
    public void Parse_KeepsThePreReleaseText()
    {
        SemanticVersion version = Parsed("1.2.3-rc.1");

        version.PreRelease.ShouldBe("rc.1");
        version.IsPreRelease.ShouldBeTrue();
        version.ToString().ShouldBe("1.2.3-rc.1");
    }

    [Fact]
    public void Parse_IgnoresBuildMetadata()
    {
        SemanticVersion version = Parsed("1.2.3+build.5");

        version.ToString().ShouldBe("1.2.3");
        SemanticVersion.Compare(version, Parsed("1.2.3+other")).ShouldBe(0);
    }

    [Fact]
    public void Parse_AcceptsALeadingVAsInTheReleaseTag()
    {
        Parsed("v0.2.0").ToString().ShouldBe("0.2.0");
    }

    // The examples of the semantic versioning specification (semver.org, version 2.0.0) that are valid.
    [Theory]
    [InlineData("1.0.0-alpha")]
    [InlineData("1.0.0-alpha.1")]
    [InlineData("1.0.0-0.3.7")]
    [InlineData("1.0.0-x.7.z.92")]
    [InlineData("1.0.0-x-y-z.--")]
    [InlineData("1.0.0-0A.is.legal")]
    [InlineData("1.0.0-rc-1")]
    [InlineData("1.0.0-rc.1+build.1")]
    [InlineData("1.0.0-beta+exp.sha.5114f85")]
    [InlineData("1.0.0+20130313144700")]
    [InlineData("1.0.0+21AF26D3----117B344092BD")]
    [InlineData("1.0.0+001")]
    [InlineData("1.0.0+0.build.1-rc.10000aaa-kk-0.1")]
    public void Parse_AcceptsTheValidExamplesOfTheSpecification(string text)
    {
        ResultAssertions.ValueOf(SemanticVersion.Parse(text)).ToString().ShouldStartWith("1.0.0");
    }

    // The invalid examples that the specification names: an empty identifier, a leading zero in a numeric pre-release, an
    // empty build identifier, and a character outside the allowed set.
    [Theory]
    [InlineData("1.0.0-alpha..1")]
    [InlineData("1.0.0-0.03.7")]
    [InlineData("1.0.0+build..1")]
    [InlineData("1.0.0+")]
    [InlineData("1.0.0-alpha_beta")]
    [InlineData("1.0.0-alpha+beta+gamma")]
    public void Parse_RejectsTheInvalidExamplesOfTheSpecification(string text)
    {
        SemanticVersion.Parse(text).IsFailure.ShouldBeTrue(customMessage: text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1.2")]
    [InlineData("1.2.3.4")]
    [InlineData("01.2.3")]
    [InlineData("1.2.x")]
    [InlineData("1.2.3-")]
    [InlineData("1.2.3-rc..1")]
    [InlineData("1.2.3-01")]
    [InlineData("1.2.3+")]
    [InlineData("-1.2.3")]
    [InlineData(" 1.2.3")]
    [InlineData("1.2.3 ")]
    [InlineData("1.2.3-rc_1")]
    [InlineData("latest")]
    public void Parse_RejectsMalformedTextWithAnInvalidArgumentFailure(string text)
    {
        Result<SemanticVersion> result = SemanticVersion.Parse(text);

        result.IsFailure.ShouldBeTrue(customMessage: text);
        result.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.InvalidArgument);
    }

    [Fact]
    public void Parse_RejectsANumberThatDoesNotFitInAnInteger()
    {
        SemanticVersion.Parse("99999999999.0.0").IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Compare_OrdersCoreNumbersAsNumbers()
    {
        SemanticVersion.Compare(Parsed("0.9.0"), Parsed("0.10.0")).ShouldBeLessThan(0);
        SemanticVersion.Compare(Parsed("1.0.0"), Parsed("0.99.99")).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Compare_ReleaseIsHigherThanItsPreRelease()
    {
        SemanticVersion.Compare(Parsed("1.0.0-rc.1"), Parsed("1.0.0")).ShouldBeLessThan(0);
        SemanticVersion.Compare(Parsed("1.0.0"), Parsed("1.0.0-rc.1")).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Compare_OfEqualVersionsIsZero()
    {
        SemanticVersion.Compare(Parsed("0.2.0"), Parsed("0.2.0")).ShouldBe(0);
    }

    [Theory]
    [InlineData("1.0.0-alpha", "1.0.0-alpha.1")]
    [InlineData("1.0.0-alpha.1", "1.0.0-alpha.beta")]
    [InlineData("1.0.0-alpha.beta", "1.0.0-beta")]
    [InlineData("1.0.0-beta", "1.0.0-beta.2")]
    [InlineData("1.0.0-beta.2", "1.0.0-beta.11")]
    [InlineData("1.0.0-beta.11", "1.0.0-rc.1")]
    [InlineData("1.0.0-rc.1", "1.0.0")]
    [InlineData("1.0.0-1", "1.0.0-alpha")]
    [InlineData("1.0.0-9", "1.0.0-10")]
    public void Compare_FollowsTheSemverPrecedenceOrder(string lower, string higher)
    {
        SemanticVersion.Compare(Parsed(lower), Parsed(higher)).ShouldBeLessThan(0);
        SemanticVersion.Compare(Parsed(higher), Parsed(lower)).ShouldBeGreaterThan(0);
    }

    private static SemanticVersion Parsed(string text)
    {
        return ResultAssertions.ValueOf(SemanticVersion.Parse(text));
    }
}
