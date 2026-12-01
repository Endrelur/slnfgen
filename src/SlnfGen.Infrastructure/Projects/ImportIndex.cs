using SlnfGen.Domain.Projects;
using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Holds the state of one run that finds the imported files of each project: the cache of parsed files, the nearest
/// Directory.Build.props and Directory.Build.targets of each folder, and the walks already made.
/// </summary>
internal sealed class ImportIndex
{
    private const string PropsFileName = "Directory.Build.props";
    private const string TargetsFileName = "Directory.Build.targets";

    private readonly ImportedFileCache files = new();
    private readonly DirectoryBuildFinder propsFinder = new(PropsFileName);
    private readonly DirectoryBuildFinder targetsFinder = new(TargetsFileName);
    private readonly ConcurrentDictionary<WalkKey, IReadOnlyList<UnresolvedReference>> walksByDirectoryBuildFiles = new();
    private readonly ConcurrentDictionary<string, IReadOnlyList<UnresolvedReference>> walksByPlainImports = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the number of imported files that were parsed in this run.
    /// </summary>
    public int ParsedFileCount => files.ParsedCount;

    /// <summary>
    /// Finds the references in the imported files that a project imports, and the imports that could not be read.
    /// </summary>
    /// <param name="projectFile">The full path of the project file.</param>
    /// <param name="projectFolder">The full path of the folder that holds the project file.</param>
    /// <param name="facts">The facts of the project that decide which Directory.Build files apply to it.</param>
    /// <param name="solutionDirectory">The folder of the solution, which the reported paths are relative to.</param>
    /// <returns>The findings for the imported files, in the order the walk met them.</returns>
    public IReadOnlyList<UnresolvedReference> Analyze(
        string projectFile,
        string projectFolder,
        ProjectFacts facts,
        string solutionDirectory)
    {
        string? props = null;
        if (facts.SdkStyle || facts.ImportsCommonProps)
        {
            props = propsFinder.NearestFrom(projectFolder);
        }

        string? targets = null;
        if (facts.SdkStyle || facts.ImportsCommonTargets)
        {
            targets = targetsFinder.NearestFrom(projectFolder);
        }

        // Most projects import only the Directory.Build files, so their walk is found by the pair of files, with no
        // string built for each project.
        if (facts.PlainImports.Count == 0)
        {
            var key = new WalkKey(solutionDirectory, props, targets);
            return walksByDirectoryBuildFiles.GetOrAdd(key, static (walk, index) => index.WalkOf(walk), this);
        }

        return WalkOfPlainImports(projectFile, props, targets, facts.PlainImports, solutionDirectory);
    }

    private IReadOnlyList<UnresolvedReference> WalkOf(WalkKey key)
    {
        List<string> roots = [];
        AddIfFound(roots, key.Props);
        AddIfFound(roots, key.Targets);
        return new ImportWalk(files, key.SolutionDirectory).Run(roots);
    }

    /// <summary>
    /// Walks a project whose own unconditioned imports lead the walk, in the order MSBuild imports them: the Directory.Build.props
    /// that applies, the project's own imports, then the Directory.Build.targets that applies.
    /// </summary>
    private IReadOnlyList<UnresolvedReference> WalkOfPlainImports(
        string projectFile,
        string? props,
        string? targets,
        IReadOnlyList<string> plainImports,
        string solutionDirectory)
    {
        List<string> roots = [];
        AddIfFound(roots, props);
        foreach (string import in plainImports)
        {
            AddIfFound(roots, ImportPaths.ImportedPath(projectFile, import));
        }

        AddIfFound(roots, targets);
        string key = solutionDirectory + "\n" + string.Join('\n', roots);
        return walksByPlainImports.GetOrAdd(key, _ => new ImportWalk(files, solutionDirectory).Run(roots));
    }

    private static void AddIfFound(List<string> roots, string? file)
    {
        if (file is not null)
        {
            roots.Add(file);
        }
    }

    /// <summary>
    /// The files that a walk starts from when a project imports only its Directory.Build files, and the solution folder that
    /// its paths are shown relative to.
    /// </summary>
    /// <param name="SolutionDirectory">The folder of the solution.</param>
    /// <param name="Props">The Directory.Build.props that applies to the project, or null.</param>
    /// <param name="Targets">The Directory.Build.targets that applies to the project, or null.</param>
    private sealed record WalkKey(string SolutionDirectory, string? Props, string? Targets);
}
