using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Turns the property values of a configuration into the text that project references substitute. A value that names a
/// folder is resolved against the folder of the configuration file, so that the same value means the same folder wherever
/// the solution is. Every other value is used as written.
/// </summary>
internal static class PropertyValueResolver
{
    private const char UnixSeparator = '/';
    private const char WindowsSeparator = '\\';
    private const char DriveSeparator = ':';
    private static readonly char[] PathSeparators = [UnixSeparator, WindowsSeparator];

    /// <summary>
    /// Resolves every property value of a configuration.
    /// </summary>
    /// <param name="configDirectory">The folder of the configuration file, which relative paths resolve against.</param>
    /// <param name="properties">The property values as written in the configuration.</param>
    /// <returns>The values to substitute, keyed by property name without regard to case.</returns>
    public static IReadOnlyDictionary<string, string> ResolveAll(
        ProjectPath configDirectory,
        IReadOnlyDictionary<string, string> properties)
    {
        Dictionary<string, string> resolved = new(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> property in properties)
        {
            resolved.Add(property.Key, ValueOf(configDirectory, property.Value));
        }

        return resolved;
    }

    /// <summary>
    /// Gets the text that one property value stands for. A path becomes an absolute folder with a trailing separator, so
    /// that a reference written after it joins to the right file.
    /// </summary>
    /// <param name="configDirectory">The folder of the configuration file.</param>
    /// <param name="value">The value as written in the configuration.</param>
    /// <returns>The folder with a trailing separator when the value is a path, otherwise the value itself.</returns>
    public static string ValueOf(ProjectPath configDirectory, string value)
    {
        if (!IsPathLike(value))
        {
            return value;
        }

        string folder = configDirectory.Combine(value).Value;
        return EndsWithSeparator(folder) ? folder : folder + UnixSeparator;
    }

    /// <summary>
    /// Decides whether a property value is a path. The values <c>.</c> and <c>..</c>, a value that starts with a
    /// separator or a drive letter, and any value that contains a separator are paths. Anything else is text.
    /// </summary>
    /// <param name="value">The value as written in the configuration.</param>
    /// <returns>True when the value is a path.</returns>
    public static bool IsPathLike(string value)
    {
        if (value is "." or "..")
        {
            return true;
        }

        return IsRooted(value) || value.IndexOfAny(PathSeparators) >= 0;
    }

    private static bool IsRooted(string value)
    {
        bool startsWithSeparator = value.Length > 0 && value[0] is UnixSeparator or WindowsSeparator;
        bool startsWithDrive = value.Length >= 2 && char.IsAsciiLetter(value[0]) && value[1] == DriveSeparator;
        return startsWithSeparator || startsWithDrive;
    }

    private static bool EndsWithSeparator(string folder)
    {
        return folder.EndsWith(UnixSeparator);
    }
}
