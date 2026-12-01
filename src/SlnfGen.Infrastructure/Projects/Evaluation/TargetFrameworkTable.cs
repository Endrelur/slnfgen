using System.Globalization;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Derives the framework identifier and version from a target framework moniker, for the TFMs that the SDK names in the form
/// netstandard, netcoreapp, net5.0 and later, and the .NET Framework names such as net48. Any other text is not in the table.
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

    /// <summary>
    /// Looks up a moniker.
    /// </summary>
    /// <param name="moniker">The target framework text, such as net10.0 or net48.</param>
    /// <param name="identifier">The identifier, such as .NETCoreApp, when the moniker is in the table.</param>
    /// <param name="version">The version with its v prefix, such as v10.0, when the moniker is in the table.</param>
    /// <returns>True when the moniker is in the table.</returns>
    public static bool TryDerive(string moniker, out string identifier, out string version)
    {
        string text = moniker.Trim();
        int platform = text.IndexOf(PlatformSeparator, StringComparison.Ordinal);
        if (platform >= 0)
        {
            text = text[..platform];
        }

        identifier = string.Empty;
        version = string.Empty;
        if (text.StartsWith(NetStandardPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return TryVersion(text[NetStandardPrefix.Length..], NetStandardIdentifier, out identifier, out version);
        }

        if (text.StartsWith(NetCoreAppPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return TryVersion(text[NetCoreAppPrefix.Length..], NetCoreAppIdentifier, out identifier, out version);
        }

        if (!text.StartsWith(NetPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string rest = text[NetPrefix.Length..];
        if (rest.Contains('.', StringComparison.Ordinal))
        {
            return TryVersion(rest, NetCoreAppIdentifier, out identifier, out version);
        }

        return TryFrameworkDigits(rest, out identifier, out version);
    }

    private static bool TryVersion(string digits, string identifierName, out string identifier, out string version)
    {
        identifier = identifierName;
        version = string.Empty;
        if (!Version.TryParse(digits, out Version? parsed))
        {
            return false;
        }

        version = "v" + parsed.ToString(2).ToString(CultureInfo.InvariantCulture);
        return true;
    }

    private static bool TryFrameworkDigits(string digits, out string identifier, out string version)
    {
        identifier = NetFrameworkIdentifier;
        version = string.Empty;
        if (digits.Length < 2 || !digits.All(char.IsAsciiDigit) || digits[0] != '4')
        {
            return false;
        }

        string dotted = digits.Length == 2 ? $"{digits[0]}.{digits[1]}" : $"{digits[0]}.{string.Join('.', digits[1..])}";
        version = "v" + dotted;
        return true;
    }
}
