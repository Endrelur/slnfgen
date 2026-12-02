using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Remembers the import chain of each project folder, so that the projects of one folder look the Directory.Build files up
/// once.
/// </summary>
internal sealed class ChainKeyCache
{
    private const string DirectoryBuildPropsFile = "Directory.Build.props";
    private const string DirectoryBuildTargetsFile = "Directory.Build.targets";

    private readonly ConcurrentDictionary<(string Directory, bool Props, bool Targets), ChainKey> keys = new();

    /// <summary>
    /// Gets the chain of a project folder.
    /// </summary>
    /// <param name="directory">The full path of the project folder.</param>
    /// <param name="props">True when the project imports the common props, which import Directory.Build.props.</param>
    /// <param name="targets">True when the project imports the common targets, which import Directory.Build.targets.</param>
    /// <param name="run">The run, whose file probes find the Directory.Build files.</param>
    /// <param name="configured">The properties that the configuration sets.</param>
    /// <returns>The chain key.</returns>
    public ChainKey For(string directory, bool props, bool targets, EvaluationRun run, IReadOnlyDictionary<string, string> configured)
    {
        if (keys.TryGetValue((directory, props, targets), out ChainKey? known))
        {
            return known;
        }

        string? propsPath = props ? run.Probes.FileAbove(DirectoryBuildPropsFile, directory) : null;
        string? targetsPath = targets ? run.Probes.FileAbove(DirectoryBuildTargetsFile, directory) : null;
        return keys.GetOrAdd((directory, props, targets), new ChainKey(propsPath, targetsPath, configured));
    }
}
