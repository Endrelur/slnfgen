using Shouldly;
using SlnfGen.Infrastructure.Releases;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Releases;

/// <summary>
/// Checks which hosts a release download may be redirected to. The default base allows only the GitHub hosts over https; an
/// overridden base allows only its own host.
/// </summary>
public sealed class RedirectPolicyTests
{
    private static ReleaseBase GitHub => ResultAssertions.ValueOf(ReleaseBaseUrl.Resolve(new FakeEnvironmentVariables()));

    [Theory]
    [InlineData("https://github.com/Endrelur/slnfgen/releases/download/v0.2.0/SHA256SUMS")]
    [InlineData("https://objects.githubusercontent.com/github-production-release-asset/1")]
    [InlineData("https://release-assets.githubusercontent.com/github-production-release-asset/2")]
    public void IsAllowed_AcceptsTheGitHubHostsOverHttps(string target)
    {
        RedirectPolicy.IsAllowed(new Uri(target), GitHub).ShouldBeTrue();
    }

    [Theory]
    [InlineData("http://github.com/Endrelur/slnfgen/releases/download/v0.2.0/SHA256SUMS")]
    [InlineData("https://example.com/asset")]
    [InlineData("https://evil.github.com.example.org/asset")]
    public void IsAllowed_RefusesANonHttpsOrForeignGitHubTarget(string target)
    {
        RedirectPolicy.IsAllowed(new Uri(target), GitHub).ShouldBeFalse();
    }

    [Fact]
    public void IsAllowed_WithAnOverriddenBase_AcceptsOnlyTheSameHost()
    {
        ReleaseBase mirror = ResultAssertions.ValueOf(ReleaseBaseUrl.Resolve(
            new FakeEnvironmentVariables(("SLNFGEN_RELEASE_BASE_URL", "https://mirror.example.com/releases"))));

        RedirectPolicy.IsAllowed(new Uri("https://mirror.example.com/files/SHA256SUMS"), mirror).ShouldBeTrue();
        RedirectPolicy.IsAllowed(new Uri("https://github.com/Endrelur/slnfgen/releases/x"), mirror).ShouldBeFalse();
    }

    [Fact]
    public void IsAllowed_WithALoopbackBase_RefusesAnotherLoopbackHostOverHttp()
    {
        ReleaseBase loopback = ResultAssertions.ValueOf(ReleaseBaseUrl.Resolve(
            new FakeEnvironmentVariables(("SLNFGEN_RELEASE_BASE_URL", "http://127.0.0.1:8080"))));

        RedirectPolicy.IsAllowed(new Uri("http://127.0.0.1:8080/download/v0.2.0/SHA256SUMS"), loopback).ShouldBeTrue();
        RedirectPolicy.IsAllowed(new Uri("http://localhost:8080/download/v0.2.0/SHA256SUMS"), loopback).ShouldBeFalse();
    }

    [Fact]
    public void IsAllowed_WithAnOverriddenBase_RefusesTheSameHostOnAnotherPort()
    {
        ReleaseBase loopback = ResultAssertions.ValueOf(ReleaseBaseUrl.Resolve(
            new FakeEnvironmentVariables(("SLNFGEN_RELEASE_BASE_URL", "http://127.0.0.1:8080"))));

        RedirectPolicy.IsAllowed(new Uri("http://127.0.0.1:9090/download/v0.2.0/SHA256SUMS"), loopback).ShouldBeFalse();
    }

    [Fact]
    public void IsAllowed_WithAnHttpsBase_RefusesHttpOnTheSameHostAndPort()
    {
        ReleaseBase mirror = ResultAssertions.ValueOf(ReleaseBaseUrl.Resolve(
            new FakeEnvironmentVariables(("SLNFGEN_RELEASE_BASE_URL", "https://mirror.example.com:8443/releases"))));

        RedirectPolicy.IsAllowed(new Uri("http://mirror.example.com:8443/files/SHA256SUMS"), mirror).ShouldBeFalse();
    }
}
