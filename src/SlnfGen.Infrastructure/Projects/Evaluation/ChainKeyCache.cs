using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Remembers the import chain of each project folder, so that the projects of one folder look the Directory.Build files up
/// once.
/// </summary>
internal sealed class ChainKeyCache
{
    private const string DirectoryBuildPropsFile = "Directory.Build.props";
    private const string DirectoryBuildTargetsFile = "Directory.Build.targets";

    private readonly ConcurrentDictionary<(string Directory, bool Props, bool Targets, GlobalNames Globals), ChainKey> keys = new();
    private readonly ConditionalWeakTable<IReadOnlyDictionary<string, string>, GlobalNames> globalNames = new();

    /// <summary>
    /// Gets the names of a set of global properties, made once for each dictionary, since a run passes one dictionary of
    /// configured properties to every project.
    /// </summary>
    /// <param name="properties">The global properties.</param>
    /// <returns>The names.</returns>
    public GlobalNames NamesOf(IReadOnlyDictionary<string, string> properties)
    {
        return globalNames.GetValue(properties, GlobalNames.Of);
    }

    /// <summary>
    /// Gets the chain of a project: its folder, and whether it imports the common props and the common targets.
    /// </summary>
    /// <param name="body">The outline of the project file.</param>
    /// <param name="source">The project file.</param>
    /// <param name="run">The run, whose file probes find the Directory.Build files.</param>
    /// <param name="globals">The names of the global properties of the evaluation.</param>
    /// <returns>The chain key.</returns>
    public ChainKey For(FileOutline body, SourceFile source, EvaluationRun run, GlobalNames globals)
    {
        bool props = false;
        bool targets = false;
        foreach (OutlineSite site in body.Imports)
        {
            var import = (ImportStatement)site.Statement;
            props |= import.Kind == ImportKind.CommonProps;
            targets |= import.Kind == ImportKind.CommonTargets;
        }

        return For(source.Directory, props, targets, run, globals);
    }

    /// <summary>
    /// Gets the chain of a project folder.
    /// </summary>
    /// <param name="directory">The full path of the project folder.</param>
    /// <param name="props">True when the project imports the common props, which import Directory.Build.props.</param>
    /// <param name="targets">True when the project imports the common targets, which import Directory.Build.targets.</param>
    /// <param name="run">The run, whose file probes find the Directory.Build files.</param>
    /// <param name="globals">The names of the global properties of the evaluation.</param>
    /// <returns>The chain key.</returns>
    public ChainKey For(string directory, bool props, bool targets, EvaluationRun run, GlobalNames globals)
    {
        if (keys.TryGetValue((directory, props, targets, globals), out ChainKey? known))
        {
            return known;
        }

        string? propsPath = props ? run.Probes.FileAbove(DirectoryBuildPropsFile, directory) : null;
        string? targetsPath = targets ? run.Probes.FileAbove(DirectoryBuildTargetsFile, directory) : null;
        return keys.GetOrAdd((directory, props, targets, globals), new ChainKey(propsPath, targetsPath, globals));
    }
}
