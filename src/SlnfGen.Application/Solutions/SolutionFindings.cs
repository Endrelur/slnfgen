using SlnfGen.Application.Findings;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Creates the findings that loading solutions reports, each with a stable identifier and a hint for the user.
/// </summary>
internal static class SolutionFindings
{
    /// <summary>
    /// The file that pins the SDKs of a solution, which the evidence of GEN009 names.
    /// </summary>
    private const string GlobalJsonFile = "global.json";

    /// <summary>
    /// Creates the information for a solution entry that is a web site. The entry is not a project file, so it is not read
    /// and no filter lists it; the solution still loads, and the exit code does not change. The message shows the scheme and
    /// the host of the address only, and the name of the entry only when it holds no address.
    /// </summary>
    /// <param name="site">The web site entry, with its name when the solution gives one.</param>
    /// <param name="solutionFile">The file name of the solution, which the evidence names.</param>
    /// <returns>The finding GEN008.</returns>
    public static Finding WebSiteEntry(SolutionWebSite site, string solutionFile)
    {
        string address = WebAddress.Shown(site.Address);
        string subject = WebAddress.IsShownName(site.Name)
            ? $"Solution entry '{site.Name}' is a web site ({address})"
            : $"A solution entry is a web site ({address})";
        return new Finding(
            Id: "GEN008",
            Severity: Severity.Info,
            Message: $"{subject}, not a project file; it is not read and no filter lists it.",
            Hint: "Filters list project files only. If a filter needs the project that builds this web site, "
                + "add that project to the solution.",
            Evidence: [EvidenceBuilder.Build(
                kind: EvidenceKind.SolutionEntry,
                file: solutionFile,
                line: 0,
                properties: [],
                function: null,
                dimension: null,
                sites: [],
                projects: [],
                edges: [])]);
    }

    /// <summary>
    /// Creates the warning for a project that references a project outside its solution.
    /// </summary>
    /// <param name="source">The referencing project.</param>
    /// <param name="target">The referenced project, which is not in the solution.</param>
    /// <returns>The finding GEN001.</returns>
    public static Finding ReferenceOutsideSolution(ProjectPath source, ProjectPath target)
    {
        return new Finding(
            Id: "GEN001",
            Severity: Severity.Warning,
            Message: $"Project '{ReferenceText.Shorten(source.Value)}' references '{ReferenceText.Shorten(target.Value)}', "
                + "which is not in the solution.",
            Hint: "A filter can only list projects of its solution. Add the referenced project to the solution.");
    }

    /// <summary>
    /// Creates the finding for a reference that the project reader could not turn into a project path. An imported file
    /// is information, because its contents are not read; every other kind is a warning.
    /// </summary>
    /// <param name="project">The project file that holds the reference.</param>
    /// <param name="reference">The reference and the reason it was skipped.</param>
    /// <returns>The finding GEN002.</returns>
    public static Finding UnresolvedReferenceIn(ProjectPath project, UnresolvedReference reference)
    {
        string location = reference.Line > 0 ? $" (line {reference.Line})" : string.Empty;
        string subject = $"Reference '{ReferenceText.Shorten(reference.Include)}' in "
            + $"'{ReferenceText.Shorten(project.Value)}'{location}";
        return new Finding(
            Id: "GEN002",
            Severity: SeverityOf(reference.Kind),
            Message: MessageOf(subject, reference),
            Hint: HintOf(reference.Kind),
            Evidence: [EvidenceBuilder.Build(
                kind: KindOfReference(reference.Kind),
                file: project.Value,
                line: reference.Line,
                properties: [],
                function: null,
                dimension: null,
                sites: [],
                projects: [project.Value],
                edges: [])]);
    }

    /// <summary>
    /// Creates the information for an edge that exists only under some operating systems: GEN010. The edge is kept, because the union of
    /// the operating systems has it, and the message names the systems that add it.
    /// </summary>
    /// <param name="project">The project that holds the reference.</param>
    /// <param name="reference">The edge, with the systems that add it as its reason.</param>
    /// <returns>The finding.</returns>
    /// <param name="systems">The operating systems that add the edge, sorted.</param>
    /// <returns>The finding GEN010.</returns>
    public static Finding OperatingSystemEdgeIn(ProjectPath project, UnresolvedReference reference, IReadOnlyList<string> systems)
    {
        string target = reference.Include;
        return new Finding(
            Id: "GEN010",
            Severity: Severity.Info,
            Message: $"Reference '{ReferenceText.Shorten(reference.Include)}' in '{ReferenceText.Shorten(project.Value)}' is kept: "
                + $"it {reference.Reason}, and the other operating systems do not add it.",
            Hint: "Set 'operatingSystems' in the configuration to evaluate only the operating system that the build runs on.",
            Evidence: [EvidenceBuilder.Build(
                kind: EvidenceKind.OperatingSystemEdge,
                file: project.Value,
                line: 0,
                properties: [],
                function: null,
                dimension: new EvidenceDimension(EvidenceDimension.OperatingSystem, [.. systems]),
                sites: [],
                projects: [project.Value],
                edges: [new EvidenceEdge(From: project.Value, To: target)])]);
    }

    /// <summary>
    /// Creates the warning for an SDK pinned to a version whose files are not read: GEN009. It names the SDK, its version, why it is
    /// not read, and the undefined properties that the projects read after its import, which it may define.
    /// </summary>
    /// <param name="reference">The SDK, with its name as the text and its version and reason as the reason.</param>
    /// <param name="names">The undefined properties read after the SDK's import, sorted.</param>
    /// <param name="projects">The projects that import the SDK, sorted.</param>
    /// <returns>The finding.</returns>
    public static Finding SdkNotRead(UnresolvedReference reference, IReadOnlyList<string> names, IReadOnlyList<string> projects)
    {
        string subject = $"SDK '{reference.Include}' {reference.Reason}";
        string message = names.Count == 0
            ? $"{subject}."
            : $"{subject}; the undefined properties read after its import count as empty: {NamesText(names)}.";
        return new Finding(
            Id: "GEN009",
            Severity: Severity.Warning,
            Message: message,
            Hint: "The SDK is resolved from NuGet when the repository builds. To read its Sdk.props and Sdk.targets, restore once and set "
                + "\"msbuildSdks\": { \"read\": true } in the configuration; or set the properties it defines in 'properties'.",
            Details: [.. names],
            Evidence: [EvidenceBuilder.Build(
                kind: EvidenceKind.SdkNotRead,
                file: GlobalJsonFile,
                line: 0,
                properties: names,
                function: null,
                dimension: null,
                sites: [],
                projects: projects,
                edges: [])]);
    }

    private static EvidenceKind KindOfReference(UnresolvedReferenceKind kind)
    {
        return kind switch
        {
            UnresolvedReferenceKind.Condition => EvidenceKind.UndecidedCondition,
            UnresolvedReferenceKind.Import => EvidenceKind.UnreadImport,
            _ => EvidenceKind.UnsupportedConstruct,
        };
    }

    private static string NamesText(IReadOnlyList<string> names)
    {
        const int namesInMessage = 10;
        string shown = string.Join(", ", names.Take(namesInMessage));
        return names.Count > namesInMessage ? $"{shown}, and {names.Count - namesInMessage} more" : shown;
    }

    private static string MessageOf(string subject, UnresolvedReference reference)
    {
        // A conditioned reference is kept, so the message must not say that it was not resolved.
        if (reference.Kind == UnresolvedReferenceKind.Condition)
        {
            return $"{subject} has a Condition that is not evaluated; the reference is kept.";
        }

        return $"{subject} is not resolved: {reference.Reason}";
    }

    private static Severity SeverityOf(UnresolvedReferenceKind kind)
    {
        if (kind is UnresolvedReferenceKind.Import or UnresolvedReferenceKind.WildcardNoMatch)
        {
            return Severity.Info;
        }

        return Severity.Warning;
    }

    private static string HintOf(UnresolvedReferenceKind kind)
    {
        if (kind == UnresolvedReferenceKind.Import)
        {
            return "slnfgen does not read imported files, so a project reference declared there is not in the graph. "
                + "Reference the project directly if a filter needs it.";
        }

        if (kind == UnresolvedReferenceKind.Condition)
        {
            return "Kept: the condition is not evaluated, so the reference counts even if the condition is false.";
        }

        return "Generation skipped this reference, so a filter may lack a dependency. Use a literal path.";
    }

    /// <summary>
    /// Tells whether a reference kind describes an imported file rather than a reference of the project, so that its finding
    /// is reported once per file.
    /// </summary>
    /// <param name="kind">The kind of the unresolved reference.</param>
    /// <returns>True for the kinds that GEN005, GEN006 and GEN007 report.</returns>
    public static bool IsImportWarning(UnresolvedReferenceKind kind)
    {
        return kind is UnresolvedReferenceKind.UnfollowedImportReference
            or UnresolvedReferenceKind.ImportUnreadable
            or UnresolvedReferenceKind.ImportCycle
            or UnresolvedReferenceKind.ImportLimit
            or UnresolvedReferenceKind.ImportUndecided
            or UnresolvedReferenceKind.UnknownCondition
            or UnresolvedReferenceKind.UnsupportedConstruct
            or UnresolvedReferenceKind.UndefinedPropertyEmpty
            or UnresolvedReferenceKind.WildcardLimit
            or UnresolvedReferenceKind.DimensionLimit;
    }

    /// <summary>
    /// Creates the warning for an evaluation finding: GEN005 when an imported file is read but not followed, GEN006 when an
    /// import or a construct cannot be decided, and GEN007 when a property is used but not defined.
    /// </summary>
    /// <param name="reference">The file, property or construct and the reason, as the reader reports it.</param>
    /// <returns>The finding.</returns>
    public static Finding ImportWarning(UnresolvedReference reference)
    {
        return reference.Kind switch
        {
            UnresolvedReferenceKind.UnfollowedImportReference => UnfollowedImport(reference),
            UnresolvedReferenceKind.ImportUnreadable => UnreadableImport(reference),
            UnresolvedReferenceKind.UndefinedPropertyEmpty => UndefinedProperty(reference),
            UnresolvedReferenceKind.UnknownCondition or UnresolvedReferenceKind.UnsupportedConstruct
                or UnresolvedReferenceKind.ImportUndecided or UnresolvedReferenceKind.WildcardLimit
                or UnresolvedReferenceKind.DimensionLimit => NotDecided(reference),
            _ => StoppedImport(reference),
        };
    }

    private static Finding UndefinedProperty(UnresolvedReference reference)
    {
        return new Finding(
            Id: "GEN007",
            Severity: Severity.Warning,
            Message: $"Property '{reference.Include}' is not defined, so it counts as empty ({reference.Reason}).",
            Hint: "Set the property under 'properties' in the configuration if a reference depends on its value, "
                + "as the build does with a global property. Environment variables are not read: a name such as "
                + "TF_BUILD counts as empty here, so set it under 'properties' to get the CI behaviour.");
    }

    private static Finding NotDecided(UnresolvedReference reference)
    {
        string location = reference.Line > 0 ? $" line {reference.Line}" : string.Empty;
        return new Finding(
            Id: "GEN006",
            Severity: Severity.Warning,
            Message: $"In '{ReferenceText.Shorten(reference.Include)}'{location}: {TrimPeriod(reference.Reason)}.",
            Hint: "Set the property under 'properties' in the configuration if the condition depends on it, or add the "
                + "ProjectReference to the project file.");
    }

    private static Finding UnfollowedImport(UnresolvedReference reference)
    {
        string location = reference.Line > 0 ? $", first at line {reference.Line}" : string.Empty;
        return new Finding(
            Id: "GEN005",
            Severity: Severity.Warning,
            Message: $"Imported file '{ReferenceText.Shorten(reference.Include)}' {reference.Reason}{location}. "
                + "Those references are not followed in this version, so a filter may lack a project that they name.",
            Hint: "Add a ProjectReference to the project file for each project that a filter needs.");
    }

    private static Finding UnreadableImport(UnresolvedReference reference)
    {
        return new Finding(
            Id: "GEN006",
            Severity: Severity.Warning,
            Message: $"{TrimPeriod(reference.Reason)}. The references in that file are unknown, so a filter may lack a dependency.",
            Hint: "Fix the import, or add the ProjectReference to the project file. Imports with a Condition or an SDK are not read.");
    }

    private static Finding StoppedImport(UnresolvedReference reference)
    {
        return new Finding(
            Id: "GEN006",
            Severity: Severity.Warning,
            Message: $"Imported file '{ReferenceText.Shorten(reference.Include)}' is not read in full: {reference.Reason}. "
                + "The references below it are unknown, so a filter may lack a dependency.",
            Hint: "Shorten the chain of imports, or add the ProjectReference to the project file.");
    }

    private static string TrimPeriod(string text)
    {
        return text.TrimEnd('.');
    }

    /// <summary>
    /// Creates the error for a project file that could not be read.
    /// </summary>
    /// <param name="project">The project whose file could not be read.</param>
    /// <param name="error">The failure the reader returned.</param>
    /// <returns>The finding GEN003.</returns>
    public static Finding ProjectUnreadable(ProjectPath project, Error error)
    {
        return new Finding(
            Id: "GEN003",
            Severity: Severity.Error,
            Message: $"Project '{ReferenceText.Shorten(project.Value)}' could not be read: {error.Message}",
            Hint: "Its references are unknown, so filters that depend on it may be incomplete. Fix the project file.",
            Evidence: [EvidenceBuilder.Build(
                kind: EvidenceKind.UnreadableProject,
                file: project.Value,
                line: 0,
                properties: [],
                function: null,
                dimension: null,
                sites: [],
                projects: [project.Value],
                edges: [])]);
    }
}
