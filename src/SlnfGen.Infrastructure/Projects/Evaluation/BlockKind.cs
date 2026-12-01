namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The kinds of group that hold statements of one kind.
/// </summary>
internal enum BlockKind
{
    /// <summary>
    /// A PropertyGroup, which holds property assignments.
    /// </summary>
    Properties,

    /// <summary>
    /// An ItemGroup, which holds ProjectReference items.
    /// </summary>
    Items,

    /// <summary>
    /// An ImportGroup, which holds imports.
    /// </summary>
    Imports,
}
