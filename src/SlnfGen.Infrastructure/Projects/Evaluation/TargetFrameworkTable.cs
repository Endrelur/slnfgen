namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The target frameworks that the evaluator knows: the monikers of .NET Framework, .NET Standard, .NET Core and .NET, with their
/// versions and the platform after a dash. The identifier, version and platform names follow the functions of MSBuild.
/// </summary>
internal static class TargetFrameworkTable
{
    private const string NetStandardPrefix = "netstandard";
    private const string NetCoreAppPrefix = "netcoreapp";
    private const string NetPrefix = "net";
    private const string NetStandardIdentifier = ".NETStandard";
    private const string NetCoreAppIdentifier = ".NETCoreApp";
    private const string NetFrameworkIdentifier = ".NETFramework";
    private const char PlatformSeparator = '-';
    private const char DotSeparator = '.';

    // .NET Framework 4.7.2 is the first framework that implements .NET Standard 2.0; no version of it implements 2.1.
    private static readonly Version FirstStandard20Framework = new(4, 7, 2);
    private static readonly Version LastStandardFrameworkVersion = new(2, 0);
    private static readonly Version LastStandardCoreVersion = new(2, 1);

    /// <summary>
    /// Gives the identifier and the version of a moniker, as the properties TargetFrameworkIdentifier and TargetFrameworkVersion hold them.
    /// </summary>
    /// <param name="moniker">The moniker, such as net8.0.</param>
    /// <param name="identifier">The identifier, such as .NETCoreApp.</param>
    /// <param name="version">The version with its v, such as v8.0.</param>
    /// <returns>True when the moniker is in the table.</returns>
    public static bool TryDerive(string moniker, out string identifier, out string version)
    {
        if (!TryParse(moniker, out TargetFrameworkMoniker? parsed))
        {
            identifier = string.Empty;
            version = string.Empty;
            return false;
        }

        identifier = IdentifierOf(parsed.Family);
        version = "v" + parsed.Version.ToString();
        return true;
    }

    /// <summary>
    /// Parses a moniker of the table.
    /// </summary>
    /// <param name="moniker">The moniker, such as net8.0-windows.</param>
    /// <param name="parsed">The parsed moniker, when the text is in the table.</param>
    /// <returns>True when the moniker is in the table.</returns>
    public static bool TryParse(string moniker, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out TargetFrameworkMoniker? parsed)
    {
        string text = moniker.Trim();
        string platform = string.Empty;
        int dash = text.IndexOf(PlatformSeparator, StringComparison.Ordinal);
        if (dash >= 0)
        {
            platform = LettersOf(text[(dash + 1)..]);
            text = text[..dash];
        }

        parsed = null;
        Version? version;
        TargetFrameworkFamily family;
        if (text.StartsWith(NetStandardPrefix, StringComparison.OrdinalIgnoreCase))
        {
            family = TargetFrameworkFamily.NetStandard;
            version = VersionOf(text[NetStandardPrefix.Length..]);
        }
        else if (text.StartsWith(NetCoreAppPrefix, StringComparison.OrdinalIgnoreCase))
        {
            family = TargetFrameworkFamily.NetCoreApp;
            version = VersionOf(text[NetCoreAppPrefix.Length..]);
        }
        else if (text.StartsWith(NetPrefix, StringComparison.OrdinalIgnoreCase) && text.Contains(DotSeparator, StringComparison.Ordinal))
        {
            family = TargetFrameworkFamily.NetCoreApp;
            version = VersionOf(text[NetPrefix.Length..]);
        }
        else if (text.StartsWith(NetPrefix, StringComparison.OrdinalIgnoreCase))
        {
            family = TargetFrameworkFamily.NetFramework;
            version = FrameworkVersionOf(text[NetPrefix.Length..]);
        }
        else
        {
            return false;
        }

        if (version is null)
        {
            return false;
        }

        parsed = new TargetFrameworkMoniker(family, version, platform);
        return true;
    }

    /// <summary>
    /// Tells whether a target framework can use a candidate, the way MSBuild's IsTargetFrameworkCompatible does: the candidate's
    /// platform must be empty or the target's, and the family and version must fit (.NET Standard up to 2.1 for .NET Core, up to 2.0 for
    /// .NET Framework 4.7.2 and later, and the same family with a version that is not newer).
    /// </summary>
    /// <param name="target">The target framework of the project.</param>
    /// <param name="candidate">The framework of the candidate.</param>
    /// <returns>True when the target is compatible with the candidate.</returns>
    public static bool IsCompatible(TargetFrameworkMoniker target, TargetFrameworkMoniker candidate)
    {
        if (candidate.Platform.Length > 0 && !string.Equals(candidate.Platform, target.Platform, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (candidate.Family == target.Family)
        {
            return candidate.Version <= target.Version;
        }

        return target.Family switch
        {
            TargetFrameworkFamily.NetCoreApp => candidate.Family == TargetFrameworkFamily.NetStandard && candidate.Version <= LastStandardCoreVersion,
            TargetFrameworkFamily.NetFramework => candidate.Family == TargetFrameworkFamily.NetStandard
                && target.Version >= FirstStandard20Framework
                && candidate.Version <= LastStandardFrameworkVersion,
            _ => false,
        };
    }

    /// <summary>
    /// Gives the name of the identifier of a family, as MSBuild's GetTargetFrameworkIdentifier does.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <returns>The identifier.</returns>
    public static string IdentifierOf(TargetFrameworkFamily family)
    {
        return family switch
        {
            TargetFrameworkFamily.NetStandard => NetStandardIdentifier,
            TargetFrameworkFamily.NetCoreApp => NetCoreAppIdentifier,
            _ => NetFrameworkIdentifier,
        };
    }

    private static Version? VersionOf(string digits)
    {
        return Version.TryParse(digits, out Version? parsed) && parsed.Minor >= 0 ? new Version(parsed.Major, parsed.Minor) : null;
    }

    private static Version? FrameworkVersionOf(string digits)
    {
        if (digits.Length < 2 || !digits.All(char.IsAsciiDigit) || digits[0] != '4')
        {
            return null;
        }

        // Each digit is one component: 472 is 4.7.2 and 48 is 4.8.
        return Version.TryParse(string.Join('.', digits.ToCharArray()), out Version? parsed) ? parsed : null;
    }

    private static string LettersOf(string text)
    {
        int end = 0;
        while (end < text.Length && char.IsAsciiLetter(text[end]))
        {
            end++;
        }

        return text[..end];
    }
}
