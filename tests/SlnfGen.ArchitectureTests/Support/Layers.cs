using SlnfGen.Application.DependencyInjection;
using SlnfGen.Cli.Composition;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.DependencyInjection;
using Xunit;

namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Lists the five layers of the solution and the layers each one may depend on, as design.md defines them. Every
/// architecture rule reads this one table, so a change to the dependency rules is made in one place.
/// </summary>
internal static class Layers
{
    /// <summary>
    /// Gets every layer of the solution, from the innermost to the outermost.
    /// </summary>
    public static IReadOnlyList<LayerInfo> All
    {
        get;
    } =
    [
        new(Name: "Domain", ProjectName: "SlnfGen.Domain", Assembly: typeof(Result).Assembly),
        new(Name: "Contracts", ProjectName: "SlnfGen.Contracts", Assembly: typeof(IConfigLoader).Assembly),
        new(
            Name: "Application",
            ProjectName: "SlnfGen.Application",
            Assembly: typeof(ApplicationServiceCollectionExtensions).Assembly),
        new(
            Name: "Infrastructure",
            ProjectName: "SlnfGen.Infrastructure",
            Assembly: typeof(InfrastructureServiceCollectionExtensions).Assembly),
        new(Name: "Cli", ProjectName: "SlnfGen.Cli", Assembly: typeof(CommandAppFactory).Assembly),
    ];

    /// <summary>
    /// Gets the layers that each layer may reference, by short name. Domain references nothing; Application and
    /// Infrastructure never reference each other.
    /// </summary>
    public static IReadOnlyDictionary<string, string[]> AllowedDependencies
    {
        get;
    } =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Domain"] = [],
            ["Contracts"] = ["Domain"],
            ["Application"] = ["Contracts", "Domain"],
            ["Infrastructure"] = ["Contracts", "Domain"],
            ["Cli"] = ["Application", "Contracts", "Domain", "Infrastructure"],
        };

    /// <summary>
    /// Gets one theory case per layer: its short name and the names of the layers it may reference.
    /// </summary>
    /// <returns>The theory data.</returns>
    public static TheoryData<string, string[]> DependencyCases()
    {
        var cases = new TheoryData<string, string[]>();
        foreach (LayerInfo layer in All)
        {
            cases.Add(layer.Name, AllowedDependencies[layer.Name]);
        }

        return cases;
    }

    /// <summary>
    /// Finds a layer by its short name.
    /// </summary>
    /// <param name="name">The short name of the layer, such as Application.</param>
    /// <returns>The layer.</returns>
    public static LayerInfo Named(string name)
    {
        return All.Single(layer => string.Equals(layer.Name, name, StringComparison.Ordinal));
    }
}
