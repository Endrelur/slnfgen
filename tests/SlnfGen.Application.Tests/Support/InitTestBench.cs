using NSubstitute;
using NSubstitute.Core;
using SlnfGen.Application.Init;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.FileSystem;
using SlnfGen.Contracts.Init;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Holds the file system and config writer substitutes that the init tests use, and records every configuration the
/// use case writes. A new bench describes an empty working folder with no configuration file.
/// </summary>
internal sealed class InitTestBench
{
    private readonly List<(string Path, SlnfGenConfig Config, bool IncludeSchemaReference)> writes = [];

    /// <summary>
    /// Creates a bench in which no file exists and every write succeeds.
    /// </summary>
    public InitTestBench()
    {
        FileSystem.FileExists(Arg.Any<string>()).Returns(returnThis: false);
        ConfigWriter.Write(Arg.Any<string>(), Arg.Any<SlnfGenConfig>(), Arg.Any<bool>()).Returns(Record);
    }

    /// <summary>
    /// Gets the file system substitute.
    /// </summary>
    public IFileSystemProbe FileSystem { get; } = Substitute.For<IFileSystemProbe>();

    /// <summary>
    /// Gets the config writer substitute.
    /// </summary>
    public IConfigWriter ConfigWriter { get; } = Substitute.For<IConfigWriter>();

    /// <summary>
    /// Gets every configuration the use case asked the writer to create, in call order.
    /// </summary>
    public IReadOnlyList<(string Path, SlnfGenConfig Config, bool IncludeSchemaReference)> Writes => writes;

    /// <summary>
    /// Makes a solution file exist on disk.
    /// </summary>
    /// <param name="fullPath">The full path of the solution file.</param>
    public void AddSolutionFile(string fullPath)
    {
        FileSystem.FileExists(fullPath).Returns(returnThis: true);
    }

    /// <summary>
    /// Makes a folder list the given solution files when it is searched.
    /// </summary>
    /// <param name="directory">The full path of the folder.</param>
    /// <param name="solutionFiles">The full paths of the solution files it holds.</param>
    public void SolutionFilesIn(string directory, params string[] solutionFiles)
    {
        FileSystem.FindSolutionFiles(directory).Returns(solutionFiles);
    }

    /// <summary>
    /// Makes the configuration file exist, so that the use case refuses to overwrite it.
    /// </summary>
    /// <param name="fullPath">The full path of the configuration file.</param>
    public void AddConfigFile(string fullPath)
    {
        FileSystem.FileExists(fullPath).Returns(returnThis: true);
    }

    /// <summary>
    /// Makes the config writer fail.
    /// </summary>
    /// <param name="error">The failure the writer returns.</param>
    public void FailWrite(Error error)
    {
        ConfigWriter.Write(Arg.Any<string>(), Arg.Any<SlnfGenConfig>(), Arg.Any<bool>()).Returns(Result.Failure(error));
    }

    /// <summary>
    /// Runs the use case with a request and returns its result.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The result of the use case.</returns>
    public Result<InitResult> Execute(InitRequest request)
    {
        return new InitConfigUseCase(FileSystem, ConfigWriter).Execute(request);
    }

    /// <summary>
    /// Builds a request in the default working folder, for the given configuration file name and solution.
    /// </summary>
    /// <param name="configPath">The configuration file name or path.</param>
    /// <param name="solutionPath">The solution path, or null to search the working folder.</param>
    /// <returns>The request.</returns>
    public static InitRequest Request(string configPath = "slnfgen.json", string? solutionPath = null)
    {
        return new InitRequest(ConfigPath: configPath, SolutionPath: solutionPath, WorkingDirectory: WorkingDirectory);
    }

    /// <summary>
    /// The working folder that the requests start from.
    /// </summary>
    public const string WorkingDirectory = "/repo";

    private Result Record(CallInfo call)
    {
        writes.Add((call.ArgAt<string>(0), call.ArgAt<SlnfGenConfig>(1), call.ArgAt<bool>(2)));
        return Result.Success();
    }
}
