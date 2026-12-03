using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The target-framework dimension: when a project reads it, and which frameworks a multi-target project is evaluated for. As
/// in MSBuild, a project with an empty TargetFramework and a list in TargetFrameworks has an outer evaluation without a
/// framework and one inner evaluation per entry of the list, with TargetFramework as a global property.
/// </summary>
internal static class FrameworkDimension
{
    /// <summary>
    /// The name of the property that an inner evaluation sets.
    /// </summary>
    public const string FrameworkProperty = "TargetFramework";

    private const string FrameworksProperty = "TargetFrameworks";
    private const string IdentifierProperty = "TargetFrameworkIdentifier";
    private const string VersionProperty = "TargetFrameworkVersion";

    /// <summary>
    /// Tells whether the slice of a project reads the framework or a name derived from it, so that the project is evaluated
    /// per framework. A framework that the configuration sets is fixed and not enumerated.
    /// </summary>
    /// <param name="names">The relevant names of the project, computed with the configured names as the only global names.</param>
    /// <param name="configured">The properties that the configuration sets.</param>
    /// <returns>True when the dimension is enumerated.</returns>
    public static bool IsRead(RelevantNames names, IReadOnlyDictionary<string, string> configured)
    {
        return !configured.ContainsKey(FrameworkProperty)
            && (names.Contains(FrameworkProperty) || names.Contains(IdentifierProperty) || names.Contains(VersionProperty));
    }

    /// <summary>
    /// Tells whether the properties are those of the outer evaluation of a multi-target project: TargetFramework is empty and
    /// TargetFrameworks holds a known, non-empty list.
    /// </summary>
    /// <param name="properties">The properties of the project.</param>
    /// <returns>True for the outer evaluation of a multi-target project.</returns>
    public static bool IsCrossTargeting(PropertyEnvironment properties)
    {
        if (properties.TryGet(FrameworkProperty, out ValueOutcome single) && (!single.IsKnown || single.Text!.Trim().Length > 0))
        {
            return false;
        }

        return properties.TryGet(FrameworksProperty, out ValueOutcome list) && list.IsKnown && list.Text!.Trim().Length > 0;
    }

    /// <summary>
    /// Gets the frameworks of a multi-target project, in the order of the list, each once. An entry whose text depends on an
    /// undefined property is left out: its text is not a framework that the build would use.
    /// </summary>
    /// <param name="properties">The final properties of the outer evaluation.</param>
    /// <returns>The frameworks, empty when the project is not multi-target.</returns>
    public static IReadOnlyList<string> EntriesOf(PropertyEnvironment properties)
    {
        if (!IsCrossTargeting(properties))
        {
            return [];
        }

        properties.TryGet(FrameworksProperty, out ValueOutcome list);
        string text = properties.TryGetMarked(FrameworksProperty, out string? marked) ? marked : list.Text!;
        List<string> entries = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string part in text.Split(';'))
        {
            string entry = part.Trim();
            if (entry.Length > 0 && !entry.Contains(PropertyEnvironment.UndefinedMark, StringComparison.Ordinal) && seen.Add(entry))
            {
                entries.Add(entry);
            }
        }

        return entries;
    }

    /// <summary>
    /// Tells whether a finding says that TargetFramework is undefined, which the outer evaluation of a multi-target project
    /// does not report: MSBuild leaves the framework empty there too.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <returns>True for the undefined-property finding of TargetFramework.</returns>
    public static bool IsUndefinedFramework(UnresolvedReference finding)
    {
        return finding.Kind == UnresolvedReferenceKind.UndefinedPropertyEmpty
            && string.Equals(finding.Include, FrameworkProperty, StringComparison.OrdinalIgnoreCase);
    }
}
