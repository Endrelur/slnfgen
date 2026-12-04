namespace SlnfGen.Domain.Findings;

/// <summary>
/// The kind of a construct that a finding is about, as the JSON evidence names it.
/// </summary>
public enum EvidenceKind
{
    /// <summary>
    /// A condition that could not be decided, so the items it guards are kept.
    /// </summary>
    UndecidedCondition,

    /// <summary>
    /// A function that the evaluator does not support.
    /// </summary>
    UnsupportedFunction,

    /// <summary>
    /// A construct, other than a condition or a function, that the evaluator does not support.
    /// </summary>
    UnsupportedConstruct,

    /// <summary>
    /// A property that is read and not defined in any file that is read.
    /// </summary>
    UndefinedProperty,

    /// <summary>
    /// An imported file that cannot be read, or whose path cannot be decided.
    /// </summary>
    UnreadImport,

    /// <summary>
    /// An import walk that stopped at its depth or count limit.
    /// </summary>
    ImportLimit,

    /// <summary>
    /// A wildcard import that is not expanded because it matches too many files or has too many segments.
    /// </summary>
    WildcardLimit,

    /// <summary>
    /// A project that needs more evaluations than the limit allows.
    /// </summary>
    DimensionLimit,

    /// <summary>
    /// An edge that some operating systems add and others do not.
    /// </summary>
    OperatingSystemEdge,

    /// <summary>
    /// A solution entry that is not a project file, such as a web site.
    /// </summary>
    SolutionEntry,

    /// <summary>
    /// An SDK pinned in global.json whose files are not read.
    /// </summary>
    SdkNotRead,

    /// <summary>
    /// A project file that cannot be read.
    /// </summary>
    UnreadableProject,
}
