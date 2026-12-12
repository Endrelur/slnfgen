
using SlnfGen.Contracts.Configuration;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The values of the configuration and platform dimensions: the SDK defaults, the entries of the Configurations and Platforms
/// lists, and the global properties of each evaluation. A configured value wins over every value of a dimension.
/// </summary>
internal static class DimensionValues
{
    /// <summary>
    /// The name of the configuration property, which an evaluation sets to a dimension value.
    /// </summary>
    public const string ConfigurationProperty = "Configuration";

    /// <summary>
    /// The name of the platform property, which an evaluation sets to a dimension value.
    /// </summary>
    public const string PlatformProperty = "Platform";

    /// <summary>
    /// The name of the list of configurations.
    /// </summary>
    public const string ConfigurationsProperty = "Configurations";

    /// <summary>
    /// The name of the list of platforms.
    /// </summary>
    public const string PlatformsProperty = "Platforms";

    /// <summary>
    /// The internal global property that holds the operating system of an evaluation: windows, linux or osx. It is not written in a
    /// project file, and a configured value fixes the operating system.
    /// </summary>
    public const string OperatingSystemProperty = "SlnfGen:OperatingSystem";

    /// <summary>
    /// The configured operating systems, as SlnfGenConfig.OperatingSystemsProperty names them.
    /// </summary>
    public const string OperatingSystemsProperty = SlnfGenConfig.OperatingSystemsProperty;

    /// <summary>
    /// The configuration that the first evaluation of a project uses when the configuration does not set it.
    /// </summary>
    public const string FirstConfiguration = "Debug";

    /// <summary>
    /// The platform that the first evaluation of a project uses when the configuration does not set it.
    /// </summary>
    public const string FirstPlatform = "AnyCPU";

    /// <summary>
    /// The configurations that the SDK defines when the list is not defined: Debug and Release.
    /// </summary>
    public static readonly string[] DefaultConfigurations = [FirstConfiguration, "Release"];

    /// <summary>
    /// The platforms that the SDK defines when the list is not defined: AnyCPU.
    /// </summary>
    public static readonly string[] DefaultPlatforms = [FirstPlatform];

    /// <summary>
    /// Gets the global properties of the first evaluation of a project: the configured ones, and the first values of Configuration
    /// and Platform for the values that the configuration does not set. Directory.Build.props sees them from its first statement,
    /// as it does in a solution build.
    /// </summary>
    /// <param name="configured">The properties that the configuration sets.</param>
    /// <param name="system">The operating system of the first evaluation: the first of the configured ones, or windows.</param>
    /// <returns>The global properties.</returns>
    public static IReadOnlyDictionary<string, string> FirstEvaluation(IReadOnlyDictionary<string, string> configured, string system)
    {
        return Combination(configured, system, FirstConfiguration, FirstPlatform, framework: null);
    }

    /// <summary>
    /// Gives the operating systems that the evaluation enumerates, in the order the configuration gives them; all three when it
    /// gives none, or a list without a name. The list is the static array when nothing is configured, so no project pays for the default.
    /// </summary>
    /// <param name="configured">The configured properties.</param>
    /// <returns>The operating systems.</returns>
    public static IReadOnlyList<string> SystemsOf(IReadOnlyDictionary<string, string> configured)
    {
        if (!configured.TryGetValue(OperatingSystemsProperty, out string? text))
        {
            return OperatingSystems.All;
        }

        List<string> systems = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string part in text.Split(';'))
        {
            string name = part.Trim();
            if (name.Length > 0 && seen.Add(name))
            {
                systems.Add(name);
            }
        }

        return systems.Count > 0 ? systems : OperatingSystems.All;
    }

    /// <summary>
    /// Gets the global properties of one evaluation of a combination of dimension values.
    /// </summary>
    /// <param name="configured">The properties that the configuration sets; they keep their values.</param>
    /// <param name="system">The operating system of the evaluation, as windows, linux or osx.</param>
    /// <param name="configuration">The configuration value.</param>
    /// <param name="platform">The platform value.</param>
    /// <param name="framework">The target framework, or null for an evaluation without one.</param>
    /// <returns>The global properties.</returns>
    public static IReadOnlyDictionary<string, string> Combination(
        IReadOnlyDictionary<string, string> configured,
        string system,
        string configuration,
        string platform,
        string? framework)
    {
        Dictionary<string, string> properties = new(configured, StringComparer.OrdinalIgnoreCase);
        SetUnlessConfigured(properties, configured, OperatingSystemProperty, system);
        SetUnlessConfigured(properties, configured, ConfigurationProperty, configuration);
        SetUnlessConfigured(properties, configured, PlatformProperty, platform);
        if (framework is not null)
        {
            properties[FrameworkDimension.FrameworkProperty] = framework;
        }

        return properties;
    }

    /// <summary>
    /// Gets the values that the evaluations of an enumerated dimension take, in the order of its list. A list that is not defined
    /// gets the SDK default values; a list whose value cannot be decided gives only the value of the first evaluation, as 0.2.0
    /// does; entries whose text depends on an undefined property are left out.
    /// </summary>
    /// <param name="properties">The properties of the first evaluation.</param>
    /// <param name="listProperty">The name of the list property, Configurations or Platforms.</param>
    /// <param name="sdkDefaults">The values that the SDK gives when the list is not defined or empty.</param>
    /// <param name="firstValue">The value of the first evaluation, which stands alone when the list cannot be decided.</param>
    /// <returns>The values, in the order of the list, each once.</returns>
    public static IReadOnlyList<string> ValuesOf(
        PropertyEnvironment properties,
        string listProperty,
        IReadOnlyList<string> sdkDefaults,
        string firstValue)
    {
        if (!properties.TryGet(listProperty, out ValueOutcome list))
        {
            return sdkDefaults;
        }

        if (!list.IsKnown)
        {
            return [firstValue];
        }

        if (list.Text!.Trim().Length == 0)
        {
            return sdkDefaults;
        }

        List<string> entries = EntriesOf(properties, listProperty);
        return entries.Count > 0 ? entries : [firstValue];
    }

    /// <summary>
    /// Gets the entries of a list property, in the order of the list, each once. An entry that depends on an undefined property
    /// is left out: its text is not a value that the build would use.
    /// </summary>
    /// <param name="properties">The properties of the evaluation.</param>
    /// <param name="listProperty">The name of the list property.</param>
    /// <returns>The entries, empty when the list is not known.</returns>
    public static List<string> EntriesOf(PropertyEnvironment properties, string listProperty)
    {
        List<string> entries = [];
        if (!properties.TryGet(listProperty, out ValueOutcome list) || !list.IsKnown)
        {
            return entries;
        }

        string text = properties.TryGetMarked(listProperty, out string? marked) ? marked : list.Text!;
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string part in text.Split(';'))
        {
            string entry = part.Trim();
            if (entry.Length > 0 && !entry.Contains(PropertyEnvironment.UndefinedMark, StringComparison.Ordinal) && seen.Add(entry))
            {
                entries.Add(entry);
            }
        }

        return entries;
    }

    private static void SetUnlessConfigured(
        Dictionary<string, string> properties,
        IReadOnlyDictionary<string, string> configured,
        string name,
        string value)
    {
        if (!configured.ContainsKey(name))
        {
            properties[name] = value;
        }
    }
}
