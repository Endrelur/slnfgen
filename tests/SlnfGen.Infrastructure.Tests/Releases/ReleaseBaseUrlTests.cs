using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Releases;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Releases;

/// <summary>
/// Checks which release base URL the update uses: the GitHub default, or the environment override under the same rules as
/// the install scripts.
/// </summary>
public sealed class ReleaseBaseUrlTests
{
    private const string Variable = "SLNFGEN_RELEASE_BASE_URL";

    [Fact]
    public void Resolve_WithoutTheVariable_UsesTheGitHubReleases()
    {
        ReleaseBase releaseBase = ResultAssertions.ValueOf(ReleaseBaseUrl.Resolve(new FakeEnvironmentVariables()));

        releaseBase.Root.ToString().ShouldBe("https://github.com/Endrelur/slnfgen/releases");
        releaseBase.IsOverridden.ShouldBeFalse();
    }

    [Theory]
    [InlineData("https://mirror.example.com/slnfgen/releases", "https://mirror.example.com/slnfgen/releases")]
    [InlineData("https://mirror.example.com/releases/", "https://mirror.example.com/releases")]
    [InlineData("http://127.0.0.1:8080", "http://127.0.0.1:8080/")]
    [InlineData("http://localhost:9000/base", "http://localhost:9000/base")]
    public void Resolve_AcceptsHttpsAndTheTwoLoopbackHosts(string value, string expected)
    {
        ReleaseBase releaseBase = ResultAssertions.ValueOf(ReleaseBaseUrl.Resolve(Variables(value)));

        releaseBase.Root.ToString().TrimEnd('/').ShouldBe(expected.TrimEnd('/'));
        releaseBase.IsOverridden.ShouldBeTrue();
    }

    [Theory]
    [InlineData("http://mirror.example.com/releases")]
    [InlineData("http://10.0.0.5/releases")]
    [InlineData("ftp://example.com/releases")]
    [InlineData("https://user:secret@example.com/releases")]
    [InlineData("https://example.com/releases?token=1")]
    [InlineData("https://example.com/releases#section")]
    [InlineData("not a url")]
    public void Resolve_RejectsAValueThatIsNotAllowed_AndNamesTheVariable(string value)
    {
        Error error = ResultAssertions.ErrorOf(ReleaseBaseUrl.Resolve(Variables(value)));

        error.Code.ShouldBe(ErrorCode.InvalidArgument);
        error.Message.ShouldContain(Variable);
    }

    [Fact]
    public void Resolve_IgnoresAnEmptyValue()
    {
        ReleaseBase releaseBase = ResultAssertions.ValueOf(ReleaseBaseUrl.Resolve(Variables("   ")));

        releaseBase.IsOverridden.ShouldBeFalse();
    }

    private static FakeEnvironmentVariables Variables(string value)
    {
        return new FakeEnvironmentVariables((Variable, value));
    }
}
