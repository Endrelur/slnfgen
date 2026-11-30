using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using System.Text.Json;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Reads the configuration file from disk, parses it with the source generated JSON rules and validates it into the
/// typed configuration.
/// </summary>
internal sealed class JsonConfigLoader : IConfigLoader
{
    private const string ConfigDescription = "Config file";

    /// <summary>
    /// Loads the configuration file at a path.
    /// </summary>
    /// <param name="configPath">The path of the configuration file. Relative paths resolve against the working folder.</param>
    /// <returns>The validated configuration, or a failure that names the problem and its location.</returns>
    public Result<SlnfGenConfig> Load(string configPath)
    {
        BoundaryFailure pathFailure = new(ErrorCode.InvalidArgument, configPath, ConfigDescription);
        Result<string> fullPath = BoundaryGuard.Run(pathFailure, () => Path.GetFullPath(configPath));
        return fullPath.Bind(LoadFullPath);
    }

    private static Result<SlnfGenConfig> LoadFullPath(string fullPath)
    {
        if (!File.Exists(fullPath))
        {
            return Result.Failure<SlnfGenConfig>(NotFoundError(fullPath));
        }

        BoundaryFailure failure = new(ErrorCode.ConfigInvalid, fullPath, ConfigDescription);
        string configDirectory = Path.GetDirectoryName(fullPath)!;
        return ReadText(fullPath, failure)
            .Bind(json => ParseDocument(json, failure))
            .Bind(document => new ConfigModelBuilder(fullPath).Build(document, configDirectory));
    }

    private static Result<string> ReadText(string fullPath, BoundaryFailure failure)
    {
        return BoundaryGuard.Run(failure, () => File.ReadAllText(fullPath));
    }

    private static Result<ConfigDocument> ParseDocument(string json, BoundaryFailure failure)
    {
        return BoundaryGuard.Run(failure, () => JsonSerializer.Deserialize(json, ConfigJsonContext.Default.ConfigDocument));
    }

    private static Error NotFoundError(string fullPath)
    {
        return new Error(
            Code: ErrorCode.ConfigNotFound,
            Message: $"Config file '{fullPath}' does not exist. Create it with 'slnfgen init', "
                + "or pass the path of an existing configuration file.",
            Path: fullPath);
    }
}
