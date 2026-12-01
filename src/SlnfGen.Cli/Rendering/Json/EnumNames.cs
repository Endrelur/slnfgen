namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// Names enum values the way the JSON output spells them: lower case, so that scripts compare plain words.
/// </summary>
internal static class EnumNames
{
    /// <summary>
    /// Gets the lower-case name of an enum value.
    /// </summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <param name="value">The value to name.</param>
    /// <returns>The name in lower case, such as <c>changed</c>.</returns>
    public static string Lower<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        return new string(value.ToString().Select(char.ToLowerInvariant).ToArray());
    }
}
