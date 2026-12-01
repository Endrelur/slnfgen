using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.FileSystem;
using SlnfGen.Contracts.Init;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Init;

/// <summary>
/// Creates a starter configuration file that points at one solution, so that a new user can run generate at once. It
/// never overwrites an existing file.
/// </summary>
internal sealed class InitConfigUseCase(IFileSystemProbe fileSystem, IConfigWriter configWriter) : IInitConfigUseCase
{
    private readonly InitSolutionLocator solutionLocator = new(fileSystem);

    /// <summary>
    /// Creates the starter configuration file.
    /// </summary>
    /// <param name="request">The options of the run.</param>
    /// <returns>The created paths, or a failure when the file exists, the solution is missing or ambiguous, or the
    /// write fails.</returns>
    public Result<InitResult> Execute(InitRequest request)
    {
        var workingDirectory = ProjectPath.From(request.WorkingDirectory);
        ProjectPath configPath = workingDirectory.Combine(request.ConfigPath);
        if (fileSystem.FileExists(configPath.Value))
        {
            return Result.Failure<InitResult>(InitErrors.ConfigAlreadyExists(configPath.Value));
        }

        Result<ProjectPath> solutionPath = solutionLocator.Locate(request.SolutionPath, workingDirectory);
        return solutionPath.Bind(solution => Write(configPath, solution));
    }

    private Result<InitResult> Write(ProjectPath configPath, ProjectPath solutionPath)
    {
        SlnfGenConfig config = StarterConfig.Create(configPath, solutionPath);
        Result written = configWriter.Write(configPath.Value, config, includeSchemaReference: true);
        if (written.TryGetError(out Error writeError))
        {
            return Result.Failure<InitResult>(writeError);
        }

        return Result.Success(new InitResult(ConfigPath: configPath.Value, SolutionPath: solutionPath.Value));
    }
}
