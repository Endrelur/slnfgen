using SlnfGen.Domain.Filters;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Builds filter definitions for tests, with defaults that match a filter without explicit output or solution.
/// </summary>
internal sealed class FilterSpecBuilder(string name)
{
    private readonly List<SelectionRule> include = [];
    private readonly List<SelectionRule> exclude = [];
    private string? solution;
    private OutputSpec output = new(Directory: null, FileName: null);

    /// <summary>
    /// Starts a filter with the given name.
    /// </summary>
    /// <param name="name">The filter name.</param>
    /// <returns>A builder for the filter.</returns>
    public static FilterSpecBuilder Named(string name)
    {
        return new FilterSpecBuilder(name);
    }

    /// <summary>
    /// Adds an include rule.
    /// </summary>
    /// <param name="pattern">A project name, a project path, or a glob.</param>
    /// <param name="withDependencies">True to include the dependency closure of the matched projects.</param>
    /// <returns>This builder, for chaining.</returns>
    public FilterSpecBuilder Include(string pattern, bool withDependencies = false)
    {
        include.Add(new SelectionRule(Pattern: pattern, WithDependencies: withDependencies));
        return this;
    }

    /// <summary>
    /// Adds an exclude rule.
    /// </summary>
    /// <param name="pattern">A project name, a project path, or a glob.</param>
    /// <param name="withDependencies">True to remove the dependency closure of the matched projects.</param>
    /// <returns>This builder, for chaining.</returns>
    public FilterSpecBuilder Exclude(string pattern, bool withDependencies = false)
    {
        exclude.Add(new SelectionRule(Pattern: pattern, WithDependencies: withDependencies));
        return this;
    }

    /// <summary>
    /// Sets the solution this filter uses instead of the configuration default.
    /// </summary>
    /// <param name="solutionPath">The solution path, relative to the configuration directory.</param>
    /// <returns>This builder, for chaining.</returns>
    public FilterSpecBuilder ForSolution(string solutionPath)
    {
        solution = solutionPath;
        return this;
    }

    /// <summary>
    /// Sets where the filter file is written.
    /// </summary>
    /// <param name="directory">The output folder relative to the configuration directory, or null for default.</param>
    /// <param name="fileName">The file name, or null to derive it from the filter name.</param>
    /// <returns>This builder, for chaining.</returns>
    public FilterSpecBuilder WritingTo(string? directory = null, string? fileName = null)
    {
        output = new OutputSpec(Directory: directory, FileName: fileName);
        return this;
    }

    /// <summary>
    /// Produces the filter definition from the values set so far.
    /// </summary>
    /// <returns>The filter definition.</returns>
    public FilterSpec Build()
    {
        return new FilterSpec(
            Name: name,
            Solution: solution,
            Output: output,
            Include: [.. include],
            Exclude: [.. exclude]);
    }
}
