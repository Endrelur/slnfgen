namespace SlnfGen.Domain.Projects;

/// <summary>
/// Names why a project reference could not become a project path. The kind lets the application decide how serious the
/// finding is, so an imported file that is not read is information and not a warning.
/// </summary>
public enum UnresolvedReferenceKind
{
    /// <summary>
    /// The reference sits in an imported file, which the reader does not open.
    /// </summary>
    Import,

    /// <summary>
    /// The reference uses a property that has no value.
    /// </summary>
    UndefinedProperty,

    /// <summary>
    /// The reference uses an item transform, which is not evaluated.
    /// </summary>
    ItemTransform,

    /// <summary>
    /// The reference uses a wildcard, which is not expanded.
    /// </summary>
    Wildcard,

    /// <summary>
    /// The element is an Update or Remove item, which the reader does not apply.
    /// </summary>
    UpdateOrRemove,

    /// <summary>
    /// The reference has a condition, which is not evaluated. The reference is still used.
    /// </summary>
    Condition,

    /// <summary>
    /// The reference has no usable Include, because the attribute is missing or empty.
    /// </summary>
    MissingInclude,

    /// <summary>
    /// The reference is longer than <see cref="ReferenceText.MaxFollowedLength"/> after property expansion, so it is not
    /// followed.
    /// </summary>
    TooLong,

    /// <summary>
    /// The reference sits in an imported file that is read but whose references are not followed in this version.
    /// </summary>
    UnfollowedImportReference,

    /// <summary>
    /// The imported file cannot be read: it is missing, not a regular file, too large, malformed or carries a DTD.
    /// </summary>
    ImportUnreadable,

    /// <summary>
    /// The import chain repeats a file that is already on the chain, so the repeat is not followed.
    /// </summary>
    ImportCycle,

    /// <summary>
    /// The import walk stopped at the depth limit or the count limit, so the rest of the chain is not read.
    /// </summary>
    ImportLimit,

    /// <summary>
    /// A condition could not be decided, so the element it guards is kept and the file and line are reported.
    /// </summary>
    UnknownCondition,

    /// <summary>
    /// A construct that the evaluator does not support, such as an item transform or an unsupported function. The
    /// reference is not followed, or it is kept when its condition is the only unknown part.
    /// </summary>
    UnsupportedConstruct,

    /// <summary>
    /// An import whose path could not be decided, so the imported file is not read.
    /// </summary>
    ImportUndecided,

    /// <summary>
    /// A property that is not defined anywhere the evaluator can see. It counts as empty, as it does in MSBuild.
    /// </summary>
    UndefinedPropertyEmpty,

    /// <summary>
    /// A wildcard matches no file on disk, so it adds no project.
    /// </summary>
    WildcardNoMatch,

    /// <summary>
    /// A wildcard matches more files than the limit, so none of its files is followed.
    /// </summary>
    WildcardLimit,

    /// <summary>
    /// The project needs more evaluations for its dimensions, such as its target frameworks, than the limit, so the rest are
    /// not evaluated.
    /// </summary>
    DimensionLimit,

    /// <summary>
    /// An edge that exists only under some operating systems: it is kept, and GEN010 names the systems that add it.
    /// </summary>
    OperatingSystemEdge,

    /// <summary>
    /// An SDK that global.json or the project names with a version, whose files are not read: GEN009 names the SDK, its version and
    /// why it is not read.
    /// </summary>
    SdkNotRead,
    /// <summary>
    /// A fact about a construct of another finding. It is not a finding: it is kept only as evidence, so it is never reported.
    /// </summary>
    Fact,
}
