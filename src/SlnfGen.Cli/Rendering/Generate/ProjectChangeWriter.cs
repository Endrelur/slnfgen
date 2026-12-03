using SlnfGen.Cli.Rendering.Text;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Generate;

/// <summary>
/// Writes, under each filter, the projects that the filter adds and removes. Added projects carry a plus sign and removed
/// projects a minus sign, so the change is clear with and without colour.
/// </summary>
internal static class ProjectChangeWriter
{
    /// <summary>
    /// Writes the changes of every filter.
    /// </summary>
    /// <param name="console">The console to write to.</param>
    /// <param name="filters">The outcome of each filter, in configuration order.</param>
    public static void Write(IAnsiConsole console, IEnumerable<FilterOutcome> filters)
    {
        foreach (FilterOutcome filter in filters)
        {
            console.MarkupLine($"[bold]{TextFormatting.EscapeLine(filter.FilterName)}[/]: {DescribeKind(filter.Diff.Kind)}");
            WriteProjects(console, filter.Diff.Added, "[green]+");
            WriteProjects(console, filter.Diff.Removed, "[red]-");
            if (filter.Diff.SolutionPathChanged)
            {
                console.MarkupLine("  [yellow]solution path changed[/]");
            }
        }
    }

    private static void WriteProjects(IAnsiConsole console, IReadOnlyList<ProjectPath> projects, string markerStyle)
    {
        foreach (ProjectPath project in projects)
        {
            console.MarkupLine($"  {markerStyle} {TextFormatting.EscapeLine(project.Value)}[/]");
        }
    }

    private static string DescribeKind(FilterChangeKind kind)
    {
        return kind switch
        {
            FilterChangeKind.New => "new file",
            FilterChangeKind.Changed => "changed",
            _ => "unchanged",
        };
    }
}
