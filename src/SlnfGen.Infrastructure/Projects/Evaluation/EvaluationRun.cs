using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Projects.Sdks;
using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Holds what the evaluations of one run share: each imported file parsed once, and the answers about the disk. Projects read
/// in parallel share it, so each entry is created once, whichever thread asks first.
/// </summary>
internal sealed class EvaluationRun
{
    private readonly ConcurrentDictionary<string, Lazy<Result<ProjectDocument>>> documents = new(ImportPaths.Comparer);
    private readonly Lock solutionGate = new();
    private int parsedCount;
    private int passCount;
    private int systemViewEvaluations;
    private int treeGatherings;
    private string? solutionDirectory;
    private SdkCatalog? sdks;
    private const string GlobalJsonFile = "global.json";

    /// <summary>
    /// Gets the answers about the disk.
    /// </summary>
    public ProbeCache Probes { get; } = new();

    /// <summary>
    /// Gets the parsed values and conditions of the run, each text parsed once.
    /// </summary>
    public ExpressionCache Expressions { get; } = new();

    private readonly ConcurrentDictionary<string, SourceFile> sources = new(ImportPaths.Comparer);
    private readonly ConcurrentDictionary<string, Lazy<Result<FileOutline>>> outlines = new(ImportPaths.Comparer);
    private readonly ConcurrentDictionary<string, Lazy<TreeFacts>> facts = new(ImportPaths.Comparer);

    /// <summary>
    /// Gets the relevance of each chain of Directory.Build files of the run, and the sets of relevant names.
    /// </summary>
    public ChainCatalog Chains { get; } = new();

    /// <summary>
    /// Gets the slices of the imported files of the run, made once for each set of relevant names.
    /// </summary>
    public SliceCache Slices { get; } = new();

    /// <summary>
    /// Gets one instance of each finding of the run.
    /// </summary>
    public FindingCache Findings { get; } = new();

    /// <summary>
    /// Gets a value indicating whether the run keeps the facts that the evidence of a finding names. Only a run whose report is
    /// written as JSON keeps them; every other run stays lean.
    /// </summary>
    public bool CollectsEvidence
    {
        get;
        init;
    }

    /// <summary>
    /// Gets the facts of the sites that read an undefined property, shared by the projects of the run.
    /// </summary>
    public SiteFacts Sites { get; } = new();

    /// <summary>
    /// Gets the expansions of the wildcards of the run, each pattern walked once. A test sets a cache with small bounds.
    /// </summary>
    public WildcardCache Wildcards
    {
        get;
        init;
    } = new(WildcardExpander.DefaultMaxMatches);

    /// <summary>
    /// Gets the property names that every project of the run treats as relevant, in place of the names its chain gives. A
    /// product run never sets it. A test sets every property name, so that the slice cuts no definition, and compares the
    /// references with a run that slices.
    /// </summary>
    internal string[]? AllPropertyNames
    {
        get;
        init;
    }

    /// <summary>
    /// Gets a value indicating whether the evaluation of the first operating system answers the others when their inputs
    /// differ only where the outcome is the same. A product run always shares; a test turns it off to compare with a run that
    /// evaluates each system on its own.
    /// </summary>
    internal bool SharesSystems
    {
        get;
        init;
    } = true;

    /// <summary>
    /// Gets the probe of the NuGet package folder, which the msbuildSdks option reads. A test replaces it to see every path that the
    /// run looks at.
    /// </summary>
    internal IPackageFolderProbe PackageProbe
    {
        get;
        init;
    } = new PackageFolderProbe();

    /// <summary>
    /// Gets the SDKs that the run's imports name, each decided once: the pins of the global.json that applies to the solution, and
    /// the files of a pinned SDK in the package folder when the msbuildSdks option reads them.
    /// </summary>
    public SdkCatalog Sdks => LazyInitializer.EnsureInitialized(ref sdks, () => new SdkCatalog(PackageProbe, GlobalJsonPath));

    /// <summary>
    /// Gets the remembered evaluations of the run.
    /// </summary>
    public EvaluationMemo Memo { get; } = new();

    /// <summary>
    /// Gets the name tables the XML readers of the run borrow.
    /// </summary>
    public XmlNamePool XmlNames { get; } = new();

    /// <summary>
    /// Gets the import chain of each project folder.
    /// </summary>
    public ChainKeyCache ChainKeys { get; } = new();

    /// <summary>
    /// Gets the solution-relative form of each referenced project.
    /// </summary>
    public RelativePathCache RelativePaths { get; } = new();

    /// <summary>
    /// Gets the outline of an imported file, made on the first request.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <returns>The outline, or the failure when the file cannot be read.</returns>
    public Result<FileOutline> Outline(string fullPath)
    {
        if (!outlines.TryGetValue(fullPath, out Lazy<Result<FileOutline>>? entry))
        {
            entry = outlines.GetOrAdd(
            fullPath,
            path => new Lazy<Result<FileOutline>>(() => MakeOutline(path), LazyThreadSafetyMode.ExecutionAndPublication));
        }

        return entry.Value;
    }

    /// <summary>
    /// Gets the facts of the tree of files below an imported file, gathered on the first request.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <returns>The facts.</returns>
    public TreeFacts Facts(string fullPath)
    {
        if (!facts.TryGetValue(fullPath, out Lazy<TreeFacts>? entry))
        {
            entry = facts.GetOrAdd(
            fullPath,
            path => new Lazy<TreeFacts>(() => new TreeFactsBuilder(this).Build(path), LazyThreadSafetyMode.ExecutionAndPublication));
        }

        return entry.Value;
    }

    private Result<FileOutline> MakeOutline(string fullPath)
    {
        Result<ProjectDocument> document = Document(fullPath);
        if (!document.TryGetValue(out ProjectDocument? parsed))
        {
            document.TryGetError(out Error error);
            return Result.Failure<FileOutline>(error);
        }

        return Result.Success(FileOutline.Of(parsed.Body, SourceOf(fullPath), this));
    }

    /// <summary>
    /// Gets the source of a file, made once per run, so that the reserved properties of the file are computed once.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <returns>The source of the file.</returns>
    public SourceFile SourceOf(string fullPath)
    {
        if (sources.TryGetValue(fullPath, out SourceFile? known))
        {
            return known;
        }

        return sources.GetOrAdd(fullPath, path => SourceFile.Of(ProjectPath.From(path)));
    }

    private string? GlobalJsonPath()
    {
        // The NuGet SDK resolver reads the global.json of the solution's folder or the nearest folder above it.
        string? folder = SolutionFolder();
        return folder is null ? null : Probes.FileAbove(GlobalJsonFile, ProjectPath.From(folder).Value);
    }

    private string? SolutionFolder()
    {
        lock (solutionGate)
        {
            return solutionDirectory;
        }
    }

    /// <summary>
    /// Gets the number of files that were parsed in this run. A file that could not be read is counted too.
    /// </summary>
    public int ParsedCount => Volatile.Read(ref parsedCount);

    /// <summary>
    /// Gets the number of evaluation passes of this run: one per project, and one more each time an evaluation reaches a file
    /// that its relevant names do not account for and starts again.
    /// </summary>
    public int PassCount => Volatile.Read(ref passCount);

    /// <summary>
    /// Gets the number of conditions and values that were evaluated for an operating system other than the first, in an
    /// evaluation that the systems share, rather than taken from an earlier evaluation. It grows with the statements whose
    /// inputs differ by system, not with the projects.
    /// </summary>
    public int SystemViewEvaluations => Memo.ViewEvaluations + Volatile.Read(ref systemViewEvaluations);

    /// <summary>
    /// Counts one condition or value of a project body that was evaluated for an operating system other than the first; those
    /// of imported files are counted by the memo.
    /// </summary>
    public void CountSystemViewEvaluation()
    {
        Interlocked.Increment(ref systemViewEvaluations);
    }

    /// <summary>
    /// Gets the number of evaluations of this run for the values of each dimension.
    /// </summary>
    public DimensionCounts Dimensions { get; } = new();

    /// <summary>
    /// Gets the number of trees of files that were gathered in this run: one for each imported file that the evaluation asks
    /// about, and each is gathered once, however many projects share it. A project that gathered again would make the number
    /// grow with the projects, not with the files.
    /// </summary>
    public int TreeGatherCount => Volatile.Read(ref treeGatherings);

    /// <summary>
    /// Counts one gathering of the files below an imported file.
    /// </summary>
    public void CountTreeGathering()
    {
        Interlocked.Increment(ref treeGatherings);
    }

    /// <summary>
    /// Counts one evaluation pass.
    /// </summary>
    public void CountPass()
    {
        Interlocked.Increment(ref passCount);
    }

    /// <summary>
    /// Gets an imported file, parsing it on the first request and returning the same result afterwards.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <returns>The parsed file, or the failure that names the path and the reason it could not be read.</returns>
    public Result<ProjectDocument> Document(string fullPath)
    {
        if (!documents.TryGetValue(fullPath, out Lazy<Result<ProjectDocument>>? entry))
        {
            entry = documents.GetOrAdd(
            fullPath,
            path => new Lazy<Result<ProjectDocument>>(() => Parse(path), LazyThreadSafetyMode.ExecutionAndPublication));
        }

        return entry.Value;
    }

    /// <summary>
    /// Sets the folder that holds the solution, which decides how each imported file is described in a failure. The run reads
    /// one solution, so the first folder that is set is kept.
    /// </summary>
    /// <param name="folder">The folder that holds the solution.</param>
    public void BindSolution(string folder)
    {
        lock (solutionGate)
        {
            solutionDirectory ??= folder;
        }
    }

    private Result<ProjectDocument> Parse(string fullPath)
    {
        Interlocked.Increment(ref parsedCount);
        return ImportedFileParser.Read(fullPath, SolutionFolder(), XmlNames);
    }
}
