namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The inputs of one condition: the expander, the file that holds the condition, the folder that Exists resolves against, and
/// the line for the findings. Conditions in a PropertyGroup or an Import resolve Exists against their own file; conditions on
/// items resolve it against the project, as MSBuild does.
/// </summary>
/// <param name="Expander">Expands the operands and reads the properties.</param>
/// <param name="File">The file that holds the condition.</param>
/// <param name="ExistsDirectory">The full path of the folder that a relative Exists path starts from.</param>
/// <param name="Line">The line of the element, for the findings.</param>
internal readonly record struct ConditionScope(TemplateExpander Expander, SourceFile File, string ExistsDirectory, int Line);
