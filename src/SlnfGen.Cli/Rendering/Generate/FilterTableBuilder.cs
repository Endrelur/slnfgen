using SlnfGen.Cli.Rendering.Text;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Generate;

/// <summary>
/// Builds the summary table of a generate run, with one row per filter and its status.
/// </summary>
internal static class FilterTableBuilder
{
    /// <summary>
    /// Builds the table.
    /// </summary>
    /// <param name="filters">The outcome of each filter, in configuration order.</param>
    /// <returns>The table.</returns>
    public static Table Build(IEnumerable<FilterOutcome> filters)
    {
        var table = new Table();
        table.AddColumns("Filter", "Projects", "Status", "Output");
        foreach (FilterOutcome filter in filters)
        {
            table.AddRow(
                TextFormatting.EscapeLine(filter.FilterName),
                FormattableString.Invariant($"{filter.ProjectCount}"),
                StatusMarkup(filter),
                TextFormatting.EscapeLine(filter.OutputPath));
        }

        return table;
    }

    private static string StatusMarkup(FilterOutcome filter)
    {
        string change = ChangeWord(filter.Diff.Kind);
        if (filter.Written == WriteOutcome.Written)
        {
            return $"[green]{change}[/], written";
        }

        if (filter.Written == WriteOutcome.Unchanged || filter.Diff.Kind == FilterChangeKind.Unchanged)
        {
            return "[dim]Unchanged[/]";
        }

        return $"[yellow]{change}[/], would write";
    }

    private static string ChangeWord(FilterChangeKind kind)
    {
        return kind switch
        {
            FilterChangeKind.New => "New",
            FilterChangeKind.Changed => "Changed",
            _ => "Unchanged",
        };
    }
}
