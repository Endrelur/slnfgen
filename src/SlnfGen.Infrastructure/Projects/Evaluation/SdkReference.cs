namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// An SDK that an import names: the Sdk attribute of an Import or of the Project element, or an Sdk element.
/// </summary>
/// <param name="Name">The SDK's name, as written.</param>
/// <param name="Version">The exact version that the reference names, or null when it names none (global.json may pin one).</param>
internal sealed record SdkReference(string Name, string? Version)
{
    private const string MinimumVersionPrefix = "min=";

    /// <summary>
    /// Reads an SDK reference written as Name or Name/Version, with the version that a Version attribute gives when the text has none.
    /// A minimum version is not an exact version, so it counts as none.
    /// </summary>
    /// <param name="text">The reference text.</param>
    /// <param name="versionAttribute">The Version attribute, or null.</param>
    /// <returns>The reference.</returns>
    public static SdkReference Parse(string text, string? versionAttribute)
    {
        string trimmed = text.Trim();
        int slash = trimmed.IndexOf('/', StringComparison.Ordinal);
        string name = slash < 0 ? trimmed : trimmed[..slash].Trim();
        string? version = slash < 0 ? versionAttribute?.Trim() : trimmed[(slash + 1)..].Trim();
        if (string.IsNullOrEmpty(version) || version.StartsWith(MinimumVersionPrefix, StringComparison.OrdinalIgnoreCase))
        {
            version = null;
        }

        return new SdkReference(name, version);
    }
}
