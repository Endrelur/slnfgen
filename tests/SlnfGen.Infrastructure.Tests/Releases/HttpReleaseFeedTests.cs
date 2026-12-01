using Shouldly;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;
using SlnfGen.Infrastructure.Releases;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using System.Diagnostics;
using System.Security.Cryptography;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Releases;

/// <summary>
/// Checks the HTTP release feed against a real server on the loopback address: the paths it requests, the status codes, the
/// size limits, the redirect rules, the time limit, the cancellation, and the digest of a download.
/// </summary>
public sealed class HttpReleaseFeedTests
{
    private const string Digest = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const long OneMebibyte = 1024L * 1024L;

    [Fact]
    public void ReadChecksums_Latest_ReturnsTheTextOfTheLatestSha256Sums()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        string text = $"{Digest}  slnfgen-0.2.0-linux-x64.tar.gz\n";
        harness.Server.Serve("/latest/download/SHA256SUMS", ServedResponse.Ok(System.Text.Encoding.UTF8.GetBytes(text)));

        string read = ResultAssertions.ValueOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken));

        read.ShouldBe(text);
    }

    [Fact]
    public void ReadChecksums_Version_UsesTheVersionPath()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/download/v0.2.0/SHA256SUMS", ServedResponse.Ok(System.Text.Encoding.UTF8.GetBytes("x  y\n")));
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0")));

        ResultAssertions.ValueOf(harness.Feed.ReadChecksums(target, OneMebibyte, TestContext.Current.CancellationToken))
            .ShouldBe("x  y\n");
    }

    [Fact]
    public void ReadChecksums_MissingVersion_IsAssetMissing()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("9.9.9")));

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(target, OneMebibyte, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateAssetMissing);
        error.Message.ShouldContain("9.9.9");
    }

    [Fact]
    public void ReadChecksums_ServerError_IsFeedUnreachableWithTheStatus_AndDoesNotEchoTheBody()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/latest/download/SHA256SUMS", ServedResponse.Status(503, "<script>alert(1)</script>"));

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedUnreachable);
        error.Message.ShouldContain("503");
        error.Message.ShouldNotContain("script");
    }

    [Fact]
    public void ReadChecksums_DeclaredLengthOverTheLimit_IsRefusedBeforeTheBodyIsRead()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/latest/download/SHA256SUMS", ServedResponse.Ok(new byte[2000]));

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, maxBytes: 1000, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    [Fact]
    public void ReadChecksums_BodyOverTheLimitWithoutADeclaredLength_IsRefusedWhileReading()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/latest/download/SHA256SUMS", new ServedResponse(
            200,
            new byte[2000],
            new Dictionary<string, string>(StringComparer.Ordinal),
            SendContentLength: false));

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, maxBytes: 1000, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    // The redirect names the same server under another host name, so the target would answer if it were followed. The
    // refusal is checked by the exact message and by the request log: the moved path is never requested.
    // A body of exactly the limit is accepted, and one byte more is refused. The first pair declares the length, the second
    // pair does not, so the limit is checked both before the body is read and while it is read.
    [Fact]
    public void ReadChecksums_BodyOfExactlyTheLimit_IsAccepted()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        byte[] body = Enumerable.Repeat((byte)'a', (int)OneMebibyte).ToArray();
        harness.Server.Serve("/latest/download/SHA256SUMS", ServedResponse.Ok(body));

        string read = ResultAssertions.ValueOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken));

        read.Length.ShouldBe((int)OneMebibyte);
    }

    [Fact]
    public void ReadChecksums_DeclaredBodyOneByteOverTheLimit_IsRefused()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/latest/download/SHA256SUMS", ServedResponse.Ok(new byte[OneMebibyte + 1]));

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    [Fact]
    public void ReadChecksums_UndeclaredBodyOfExactlyTheLimit_IsAccepted()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/latest/download/SHA256SUMS", new ServedResponse(
            200,
            Enumerable.Repeat((byte)'a', 1000).ToArray(),
            new Dictionary<string, string>(StringComparer.Ordinal),
            SendContentLength: false));

        string read = ResultAssertions.ValueOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, maxBytes: 1000, TestContext.Current.CancellationToken));

        read.Length.ShouldBe(1000);
    }

    [Fact]
    public void ReadChecksums_UndeclaredBodyOneByteOverTheLimit_IsRefused()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/latest/download/SHA256SUMS", new ServedResponse(
            200,
            new byte[1001],
            new Dictionary<string, string>(StringComparer.Ordinal),
            SendContentLength: false));

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, maxBytes: 1000, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    // Five redirects are followed: the first request and five redirected requests, six requests in all. A sixth redirect
    // is refused before its target is requested.
    [Fact]
    public void ReadChecksums_FiveRedirects_IsFollowed()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        ServeRedirectChain(harness.Server, redirects: 5, finalBody: System.Text.Encoding.UTF8.GetBytes("five  hops\n"));

        ResultAssertions.ValueOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken)).ShouldBe("five  hops\n");
        harness.Server.RequestedPaths.Length.ShouldBe(6);
    }

    [Fact]
    public void ReadChecksums_SixRedirects_IsRefusedBeforeTheSixthTargetIsRequested()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        ServeRedirectChain(harness.Server, redirects: 6, finalBody: System.Text.Encoding.UTF8.GetBytes("six  hops\n"));

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedUnreachable);
        error.Message.ShouldBe("The release server sent too many redirects (more than 5).");
        harness.Server.RequestedPaths.Length.ShouldBe(6);
        harness.Server.RequestedPaths.ShouldNotContain("/hop/6", StringComparer.Ordinal);
    }

    [Fact]
    public void ReadChecksums_RedirectToAnotherHostOfTheSameServer_IsRefusedWithoutRequestingIt()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        string otherHost = $"http://localhost:{harness.Server.Port}/moved/SHA256SUMS";
        harness.Server.Serve("/latest/download/SHA256SUMS", ServedResponse.RedirectTo(otherHost));
        harness.Server.Serve("/moved/SHA256SUMS", ServedResponse.Ok(System.Text.Encoding.UTF8.GetBytes("moved  file\n")));

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedUnreachable);
        error.Message.ShouldBe("A redirect to an address that is not allowed was refused.");
        harness.Server.RequestedPaths.ShouldBe(["/latest/download/SHA256SUMS"]);
    }

    [Fact]
    public void ReadChecksums_RedirectToTheSameHost_IsFollowed()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/latest/download/SHA256SUMS", ServedResponse.RedirectTo(harness.Server.BaseUrl + "/moved/SHA256SUMS"));
        harness.Server.Serve("/moved/SHA256SUMS", ServedResponse.Ok(System.Text.Encoding.UTF8.GetBytes("moved  file\n")));

        ResultAssertions.ValueOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken)).ShouldBe("moved  file\n");
    }

    [Fact]
    public void ReadChecksums_RedirectLoop_FailsAfterTheRedirectLimit()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/latest/download/SHA256SUMS", ServedResponse.RedirectTo(harness.Server.BaseUrl + "/latest/download/SHA256SUMS"));

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedUnreachable);
        error.Message.ShouldBe("The release server sent too many redirects (more than 5).");
    }

    [Fact]
    public void ReadChecksums_StalledBody_IsStoppedByTheTimeLimit()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(1));
        harness.Server.Serve("/latest/download/SHA256SUMS", new ServedResponse(
            200,
            new byte[500],
            new Dictionary<string, string>(StringComparer.Ordinal),
            StallAfterFirstByte: TimeSpan.FromSeconds(15)));

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedUnreachable);
        error.Message.ShouldContain("timed out after 1 second");
    }

    // The body trickles one byte every 100 ms, so every read is quick, and the body takes about 30 seconds in all. The
    // deadline is the whole download, so the run stops after about one second.
    [Fact]
    public void ReadChecksums_BodyThatKeepsTrickling_IsStoppedAtTheTotalDeadline()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(1));
        harness.Server.Serve("/latest/download/SHA256SUMS", new ServedResponse(
            200,
            new byte[300],
            new Dictionary<string, string>(StringComparer.Ordinal),
            ByteInterval: TimeSpan.FromMilliseconds(100)));
        var clock = Stopwatch.StartNew();

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken));

        clock.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(10));
        error.Code.ShouldBe(ErrorCode.UpdateFeedUnreachable);
        error.Message.ShouldContain("timed out after 1 second");
    }

    [Fact]
    public void ReadChecksums_Cancelled_ReturnsCancelled()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(ReleaseTarget.Latest, OneMebibyte, cancellation.Token));

        error.Code.ShouldBe(ErrorCode.Cancelled);
    }

    [Fact]
    public void ReadChecksums_InvalidBaseUrl_IsAnInvalidArgumentThatNamesTheVariable()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30), baseUrl: "http://mirror.example.com");

        Error error = ResultAssertions.ErrorOf(harness.Feed.ReadChecksums(
            ReleaseTarget.Latest, OneMebibyte, TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.InvalidArgument);
        error.Message.ShouldContain("SLNFGEN_RELEASE_BASE_URL");
    }

    [Fact]
    public void DownloadArchive_WritesTheFileAndItsDigest_AndDisposingRemovesIt()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        byte[] body = Enumerable.Range(0, 100_000).Select(index => (byte)(index * 31)).ToArray();
        harness.Server.Serve("/download/v0.2.0/slnfgen-0.2.0-linux-x64.tar.gz", ServedResponse.Ok(body));
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0")));

        DownloadedArchive archive = ResultAssertions.ValueOf(harness.Feed.DownloadArchive(
            target,
            "slnfgen-0.2.0-linux-x64.tar.gz",
            maxBytes: 200 * OneMebibyte,
            new RecordingProgress(),
            TestContext.Current.CancellationToken));

        archive.Sha256Hex.ShouldBe(Convert.ToHexStringLower(SHA256.HashData(body)));
        File.ReadAllBytes(archive.Path).ShouldBe(body);
        archive.Dispose();
        File.Exists(archive.Path).ShouldBeFalse();
    }

    [Fact]
    public void DownloadArchive_ReportsItsProgressAsPercentSteps()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/download/v0.2.0/a.zip", ServedResponse.Ok(new byte[50_000]));
        var progress = new RecordingProgress();
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0")));

        using DownloadedArchive archive = ResultAssertions.ValueOf(harness.Feed.DownloadArchive(
            target, "a.zip", 200 * OneMebibyte, progress, TestContext.Current.CancellationToken));

        progress.Phases.ShouldBe(["Downloading"]);
        progress.Totals.ShouldBe([100]);
        progress.Advances.ShouldBe(100);
        progress.Completed.ShouldBe(1);
    }

    [Fact]
    public void DownloadArchive_OverTheLimit_RemovesThePartialFile()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/download/v0.2.0/a.zip", new ServedResponse(
            200,
            new byte[5000],
            new Dictionary<string, string>(StringComparer.Ordinal),
            SendContentLength: false));
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0")));

        Error error = ResultAssertions.ErrorOf(harness.Feed.DownloadArchive(
            target, "a.zip", maxBytes: 1000, new RecordingProgress(), TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
        Directory.GetFiles(harness.TemporaryDirectory).ShouldBeEmpty();
    }

    [Fact]
    public void DownloadArchive_BodyOfExactlyTheLimit_IsAccepted()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        byte[] body = Enumerable.Repeat((byte)7, 1000).ToArray();
        harness.Server.Serve("/download/v0.2.0/a.zip", ServedResponse.Ok(body));
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0")));

        using DownloadedArchive archive = ResultAssertions.ValueOf(harness.Feed.DownloadArchive(
            target, "a.zip", maxBytes: 1000, new RecordingProgress(), TestContext.Current.CancellationToken));

        File.ReadAllBytes(archive.Path).ShouldBe(body);
    }

    [Fact]
    public void DownloadArchive_DeclaredBodyOneByteOverTheLimit_IsRefusedBeforeItIsWritten()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        harness.Server.Serve("/download/v0.2.0/a.zip", ServedResponse.Ok(new byte[1001]));
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0")));

        Error error = ResultAssertions.ErrorOf(harness.Feed.DownloadArchive(
            target, "a.zip", maxBytes: 1000, new RecordingProgress(), TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
        Directory.GetFiles(harness.TemporaryDirectory).ShouldBeEmpty();
    }

    [Fact]
    public void DownloadArchive_UndeclaredBodyOfExactlyTheLimit_IsAccepted()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        byte[] body = Enumerable.Repeat((byte)7, 1000).ToArray();
        harness.Server.Serve("/download/v0.2.0/a.zip", new ServedResponse(
            200,
            body,
            new Dictionary<string, string>(StringComparer.Ordinal),
            SendContentLength: false));
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0")));

        using DownloadedArchive archive = ResultAssertions.ValueOf(harness.Feed.DownloadArchive(
            target, "a.zip", maxBytes: 1000, new RecordingProgress(), TestContext.Current.CancellationToken));

        File.ReadAllBytes(archive.Path).ShouldBe(body);
    }

    [Fact]
    public void DownloadArchive_Missing_IsAssetMissingNamingTheVersion()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(30));
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("0.8.0")));

        Error error = ResultAssertions.ErrorOf(harness.Feed.DownloadArchive(
            target, "slnfgen-0.8.0-linux-x64.tar.gz", 200 * OneMebibyte, new RecordingProgress(), TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateAssetMissing);
        error.Message.ShouldContain("0.8.0");
    }

    [Fact]
    public void DownloadArchive_Stalled_IsStoppedAndLeavesNoFile()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(1));
        harness.Server.Serve("/download/v0.2.0/a.zip", new ServedResponse(
            200,
            new byte[5000],
            new Dictionary<string, string>(StringComparer.Ordinal),
            StallAfterFirstByte: TimeSpan.FromSeconds(15)));
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0")));

        Error error = ResultAssertions.ErrorOf(harness.Feed.DownloadArchive(
            target, "a.zip", 200 * OneMebibyte, new RecordingProgress(), TestContext.Current.CancellationToken));

        error.Code.ShouldBe(ErrorCode.UpdateFeedUnreachable);
        Directory.GetFiles(harness.TemporaryDirectory).ShouldBeEmpty();
    }

    [Fact]
    public void DownloadArchive_BodyThatKeepsTrickling_IsStoppedAtTheTotalDeadlineAndLeavesNoFile()
    {
        using var harness = new FeedHarness(TimeSpan.FromSeconds(1));
        harness.Server.Serve("/download/v0.2.0/a.zip", new ServedResponse(
            200,
            new byte[300],
            new Dictionary<string, string>(StringComparer.Ordinal),
            ByteInterval: TimeSpan.FromMilliseconds(100)));
        var target = ReleaseTarget.ForVersion(ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0")));
        var clock = Stopwatch.StartNew();

        Error error = ResultAssertions.ErrorOf(harness.Feed.DownloadArchive(
            target, "a.zip", 200 * OneMebibyte, new RecordingProgress(), TestContext.Current.CancellationToken));

        clock.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(10));
        error.Code.ShouldBe(ErrorCode.UpdateFeedUnreachable);
        error.Message.ShouldContain("timed out after 1 second");
        Directory.GetFiles(harness.TemporaryDirectory).ShouldBeEmpty();
    }

    /// <summary>
    /// Serves a chain of redirects that starts at the checksum path: each hop redirects to the next, and the last path
    /// answers with the body.
    /// </summary>
    private static void ServeRedirectChain(ReleaseTestServer server, int redirects, byte[] finalBody)
    {
        string current = "/latest/download/SHA256SUMS";
        for (int hop = 1; hop <= redirects; hop++)
        {
            string next = $"/hop/{hop}";
            server.Serve(current, ServedResponse.RedirectTo(server.BaseUrl + next));
            current = next;
        }

        server.Serve(current, ServedResponse.Ok(finalBody));
    }

    /// <summary>
    /// Owns the server, the client, the feed and a folder for downloads, and releases them when the test ends.
    /// </summary>
    private sealed class FeedHarness : IDisposable
    {
        private readonly TempDirectory temporary = new();
        private readonly SocketsHttpHandler handler = new() { AllowAutoRedirect = false };
        private readonly HttpClient client;

        public FeedHarness(TimeSpan timeout, string? baseUrl = null)
        {
            Server = new ReleaseTestServer();
            client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
            string address = baseUrl ?? Server.BaseUrl;
            var variables = new FakeEnvironmentVariables(("SLNFGEN_RELEASE_BASE_URL", address));
            var deadlines = new ReleaseDeadlines(Checksums: timeout, Archive: timeout);
            Feed = new HttpReleaseFeed(() => client, variables, temporary.FullPath, "slnfgen/test", deadlines);
        }

        public ReleaseTestServer Server
        {
            get;
        }

        public HttpReleaseFeed Feed
        {
            get;
        }

        public string TemporaryDirectory => temporary.FullPath;

        public void Dispose()
        {
            Feed.Dispose();
            client.Dispose();
            handler.Dispose();
            Server.Dispose();
            temporary.Dispose();
        }
    }

    /// <summary>
    /// Records the progress calls of a download, so that a test can check the phases and the steps.
    /// </summary>
    private sealed class RecordingProgress : IProgressReporter
    {
        private readonly List<string> phases = [];
        private readonly List<int> totals = [];

        public IReadOnlyList<string> Phases => phases;

        public IReadOnlyList<int> Totals => totals;

        public int Advances
        {
            get;
            private set;
        }

        public int Completed
        {
            get;
            private set;
        }

        public void Start(string phase, int total)
        {
            phases.Add(phase);
            totals.Add(total);
        }

        public void Advance()
        {
            Advances++;
        }

        public void Complete()
        {
            Completed++;
        }
    }
}
