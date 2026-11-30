namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The counts that scripts/oracle_closure.py computes independently of the tool, with the same names as its JSON output.
/// </summary>
/// <param name="ProjectsInSolution">The number of distinct projects the solution lists.</param>
/// <param name="NoTests">The projects that remain after the no-tests exclusions.</param>
/// <param name="WithDependencies">The size of the dependency closure of the central project.</param>
/// <param name="WithoutDependencies">The number of projects the central project matches, without its closure.</param>
/// <param name="OutsideSolutionReferences">The distinct (project, target) pairs whose target is not in the solution.</param>
/// <param name="ExcludedReferencesFromKept">The references from a project that remains to a project the exclusions removed.</param>
/// <param name="Cycles">The groups of projects that reference each other.</param>
/// <param name="UnparseableProjects">The solution projects whose file does not parse as XML.</param>
/// <param name="DuplicatedNames">The file names, without extension, that more than one project uses.</param>
/// <param name="ImportReferences">The Import elements that name a file.</param>
/// <param name="ConditionedReferences">The ProjectReference elements with an Include and a Condition.</param>
/// <param name="WildcardReferences">The ProjectReference elements whose Include has a wildcard.</param>
/// <param name="TransformReferences">The ProjectReference elements whose Include has an item transform.</param>
/// <param name="UndefinedPropertyReferences">The ProjectReference elements that use a property with no value.</param>
/// <param name="UpdateOrRemoveReferences">The ProjectReference elements with Update or Remove and no Include.</param>
/// <param name="MissingIncludeReferences">The ProjectReference elements with neither Include nor Update nor Remove.</param>
/// <param name="ReferencesWithCaseOnlyMismatch">The references that match a solution project only in letter case.</param>
internal sealed record OracleNumbers(
    int ProjectsInSolution,
    int NoTests,
    int WithDependencies,
    int WithoutDependencies,
    int OutsideSolutionReferences,
    int ExcludedReferencesFromKept,
    int Cycles,
    int UnparseableProjects,
    int DuplicatedNames,
    int ImportReferences,
    int ConditionedReferences,
    int WildcardReferences,
    int TransformReferences,
    int UndefinedPropertyReferences,
    int UpdateOrRemoveReferences,
    int MissingIncludeReferences,
    int ReferencesWithCaseOnlyMismatch);
