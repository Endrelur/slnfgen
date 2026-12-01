using NSubstitute;
using SlnfGen.Application.Update;
using SlnfGen.Contracts.Files;
using SlnfGen.Contracts.Install;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Releases;
using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;

namespace SlnfGen.Application.Tests.Update;

/// <summary>
/// A release with fakes for every port of the update use case. Each fake starts in the happy path: the executable is a
/// self-contained install on linux-x64, the folder is writable, the feed lists 0.2.0, and every step succeeds. A test changes
/// the step it is about.
/// </summary>
internal sealed class UpdateScenario
{
    public const string Digest = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    public const string ExecutablePath = "/opt/slnfgen/slnfgen";
    public const string ExecutableDirectory = "/opt/slnfgen";
    public const string ExtractedPath = "/opt/slnfgen/.slnfgen-new.tmp";
    public const string DownloadPath = "/tmp/slnfgen-archive.tmp";
    public const string ReleaseVersionText = "0.2.0";

    public UpdateScenario()
    {
        Inspector = Substitute.For<IInstallInspector>();
        Feed = Substitute.For<IReleaseFeed>();
        Extractor = Substitute.For<IArchiveExtractor>();
        Replacer = Substitute.For<IBinaryReplacer>();
        Probe = Substitute.For<IBinaryProbe>();
        Progress = Substitute.For<IProgressReporter>();
        Checksums = ChecksumsFor("0.2.0", "linux-x64");

        Inspector.LocateExecutable().Returns(Result.Success(new InstalledExecutable(ExecutablePath, ExecutableDirectory)));
        Inspector.CurrentPlatform().Returns(Result.Success(ResultAssertions.ValueOf(ReleasePlatform.Find("linux-x64"))));
        Inspector.CheckWritable(Arg.Any<string>()).Returns(Result.Success());
        Feed.ReadChecksums(Arg.Any<ReleaseTarget>(), Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(_ => Result.Success(Checksums));
        Feed.DownloadArchive(
                Arg.Any<ReleaseTarget>(),
                Arg.Any<string>(),
                Arg.Any<long>(),
                Arg.Any<IProgressReporter>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Result.Success(Archive()));
        Extractor.ExtractExecutable(Arg.Any<string>(), Arg.Any<ReleasePlatform>(), Arg.Any<string>(), Arg.Any<long>())
            .Returns(_ => Result.Success(ExtractedFile()));
        Probe.ReadVersionOutput(Arg.Any<string>()).Returns(_ => Result.Success(ReleaseVersionText));
        Replacer.Replace(Arg.Any<string>(), Arg.Any<string>()).Returns(Result.Success());
    }

    public IInstallInspector Inspector
    {
        get;
    }

    public IReleaseFeed Feed
    {
        get;
    }

    public IArchiveExtractor Extractor
    {
        get;
    }

    public IBinaryReplacer Replacer
    {
        get;
    }

    public IBinaryProbe Probe
    {
        get;
    }

    public IProgressReporter Progress
    {
        get;
    }

    /// <summary>
    /// Gets or sets the SHA256SUMS text that the feed returns for every call.
    /// </summary>
    public string Checksums
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the number of times the archive file that the feed handed out was removed.
    /// </summary>
    public int DownloadRemovals
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the number of times the extracted executable was removed.
    /// </summary>
    public int ExtractedRemovals
    {
        get;
        set;
    }

    /// <summary>
    /// Creates the use case over the fakes.
    /// </summary>
    /// <returns>The use case.</returns>
    public UpdateUseCase CreateUseCase()
    {
        return new UpdateUseCase(Inspector, Feed, Extractor, Probe, Replacer, Progress);
    }

    /// <summary>
    /// Builds the SHA256SUMS text for one version with one archive, the way the release lists it.
    /// </summary>
    /// <param name="version">The version of the release.</param>
    /// <param name="rid">The platform, such as <c>linux-x64</c>.</param>
    /// <returns>The checksum text.</returns>
    public static string ChecksumsFor(string version, string rid)
    {
        string extension = string.Equals(rid, "win-x64", StringComparison.Ordinal) ? "zip" : "tar.gz";
        return $"{Digest}  slnfgen-{version}-{rid}.{extension}\n";
    }

    /// <summary>
    /// Creates a download of the happy path, whose digest matches the checksum text.
    /// </summary>
    /// <returns>The downloaded archive.</returns>
    public DownloadedArchive Archive()
    {
        return ArchiveWithDigest(Digest);
    }

    /// <summary>
    /// Creates a download with the given digest, whose file removal is counted.
    /// </summary>
    /// <param name="digest">The digest the download reports.</param>
    /// <returns>The downloaded archive.</returns>
    public DownloadedArchive ArchiveWithDigest(string digest)
    {
        return new DownloadedArchive(DownloadPath, digest, () => DownloadRemovals++);
    }

    private TemporaryFile ExtractedFile()
    {
        return new TemporaryFile(ExtractedPath, () => ExtractedRemovals++);
    }
}
