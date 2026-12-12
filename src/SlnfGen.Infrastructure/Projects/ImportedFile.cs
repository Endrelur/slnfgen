namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// What an imported file holds, as it is read once per run: its ProjectReference items outside a Target, and the imports
/// that MSBuild performs without a condition.
/// </summary>
/// <param name="ProjectReferenceCount">The number of ProjectReference items outside a Target, with or without a condition.</param>
/// <param name="FirstReferenceLine">The line of the first such item, or 0 when there is none or the line is not known.</param>
/// <param name="Imports">The Project text of each unconditioned import, exactly as the file writes it.</param>
/// <param name="Targets">The full path of each import that can be decided, in the order of Imports. It is resolved once, when
/// the file is read, so that the walks of many projects reuse it.</param>
/// <param name="IgnoredImports">The number of Import elements after the first <see cref="ImportLimits.ImportsPerFile"/>, which
/// are not read.</param>
internal sealed record ImportedFile(
    int ProjectReferenceCount,
    int FirstReferenceLine,
    IReadOnlyList<string> Imports,
    IReadOnlyList<string> Targets,
    int IgnoredImports);
