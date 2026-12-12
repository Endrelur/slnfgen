using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Collects the SDKs that a solution's projects name but do not read, so that each SDK, version and reason is reported once, as
/// GEN009, with the undefined properties that the projects read after the SDK's import.
/// </summary>
internal sealed class SdkFindingAggregator
{
    private readonly Dictionary<(string Sdk, string Reason), SortedSet<string>> namesBySdk = [];
    private readonly List<UnresolvedReference> order = [];
    private readonly List<(string Sdk, string Reason)> current = [];
    private readonly Dictionary<(string Sdk, string Reason), SortedSet<string>> projectsBySdk = [];
    private ProjectPath? currentProject;

    /// <summary>
    /// Starts the findings of the next project.
    /// </summary>
    /// <param name="project">The project whose findings follow.</param>
    public void BeginProject(ProjectPath project)
    {
        current.Clear();
        currentProject = project;
    }

    /// <summary>
    /// Takes one finding of the current project, in the order the project reported it. A project reports its findings in the order of
    /// its evaluation, so an undefined property that follows an SDK's finding is read after the SDK's import.
    /// </summary>
    /// <param name="reference">The finding. Only SDKs and undefined properties are kept.</param>
    public void Add(UnresolvedReference reference)
    {
        if (reference.Kind == UnresolvedReferenceKind.SdkNotRead)
        {
            AddSdk(reference);
            return;
        }

        if (reference.Kind != UnresolvedReferenceKind.UndefinedPropertyEmpty)
        {
            return;
        }

        foreach ((string Sdk, string Reason) key in current)
        {
            namesBySdk[key].Add(reference.Include);
        }
    }

    /// <summary>
    /// Adds one GEN009 per SDK, version and reason, in the order the solution's projects first reported them.
    /// </summary>
    /// <param name="findings">The findings of the solution.</param>
    public void AddFindings(List<Finding> findings)
    {
        foreach (UnresolvedReference sdk in order)
        {
            (string Sdk, string Reason) key = (sdk.Include, sdk.Reason);
            findings.Add(SolutionFindings.SdkNotRead(sdk, [.. namesBySdk[key]], [.. projectsBySdk[key]]));
        }
    }

    private void AddSdk(UnresolvedReference reference)
    {
        (string Sdk, string Reason) key = (reference.Include, reference.Reason);
        if (!namesBySdk.ContainsKey(key))
        {
            namesBySdk.Add(key, new SortedSet<string>(StringComparer.Ordinal));
            order.Add(reference);
        }

        if (!current.Contains(key))
        {
            current.Add(key);
        }

        if (!projectsBySdk.TryGetValue(key, out SortedSet<string>? projects))
        {
            projects = new SortedSet<string>(StringComparer.Ordinal);
            projectsBySdk.Add(key, projects);
        }

        if (currentProject is { } project)
        {
            projects.Add(project.Value);
        }
    }
}
