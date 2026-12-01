using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Checks the property values of the configuration file: each value must be text, and names must be unique ignoring
/// case, because property names are case-insensitive.
/// </summary>
internal static class ConfigPropertiesMapper
{
    /// <summary>
    /// Checks the properties and returns them in a dictionary that ignores case.
    /// </summary>
    /// <param name="source">The properties as read from the file. Null when the file has none.</param>
    /// <param name="configPath">The configuration file, reported in failures.</param>
    /// <returns>The properties, or a <see cref="ErrorCode.ConfigInvalid"/> failure that names the property at fault.</returns>
    public static Result<Dictionary<string, string>> Map(Dictionary<string, string>? source, string configPath)
    {
        Dictionary<string, string> properties = new(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> entry in source ?? [])
        {
            if (entry.Value is null)
            {
                return ConfigErrors.Invalid<Dictionary<string, string>>(
                    $"The property '{entry.Key}' at $.properties.{entry.Key} is null. Give it a text value, or remove it.",
                    configPath);
            }

            if (!properties.TryAdd(entry.Key, entry.Value))
            {
                return ConfigErrors.Invalid<Dictionary<string, string>>(
                    $"Two properties are named '{entry.Key}'. Property names must be unique, ignoring case.",
                    configPath);
            }
        }

        return Result.Success(properties);
    }
}
