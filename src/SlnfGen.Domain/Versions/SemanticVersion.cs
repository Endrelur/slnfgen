using SlnfGen.Domain.Results;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace SlnfGen.Domain.Versions;

/// <summary>
/// A version of slnfgen in the semantic versioning form X.Y.Z with an optional pre-release. Build metadata is accepted and
/// ignored. Create an instance with <see cref="Parse"/>, which is the only place that checks the text.
/// </summary>
/// <param name="Major">The major number.</param>
/// <param name="Minor">The minor number.</param>
/// <param name="Patch">The patch number.</param>
/// <param name="PreRelease">The pre-release text such as <c>rc.1</c>, or null for a release.</param>
public sealed record SemanticVersion(int Major, int Minor, int Patch, string? PreRelease)
{
    private const char PreReleaseSeparator = '-';
    private const char MetadataSeparator = '+';
    private const char IdentifierSeparator = '.';
    private const char LeadingVersionMarker = 'v';
    private const char Zero = '0';

    /// <summary>
    /// Gets a value that is true when this version is a pre-release, which is installed only when a user asks for it.
    /// </summary>
    public bool IsPreRelease => PreRelease is not null;

    /// <summary>
    /// Reads a version from text. A leading <c>v</c>, as in a release tag, is accepted. Build metadata after <c>+</c> is
    /// checked and dropped.
    /// </summary>
    /// <param name="text">The text to read, such as <c>0.2.0</c> or <c>v1.0.0-rc.1</c>.</param>
    /// <returns>The version, or an <see cref="ErrorCode.InvalidArgument"/> failure that shows the expected form.</returns>
    public static Result<SemanticVersion> Parse(string text)
    {
        if (TryReadVersion(text, out SemanticVersion? version))
        {
            return Result.Success(version);
        }

        Error error = new(
            Code: ErrorCode.InvalidArgument,
            Message: $"'{text}' is not a version. Use X.Y.Z or X.Y.Z-suffix, for example 0.2.0.",
            Path: null);
        return Result.Failure<SemanticVersion>(error);
    }

    /// <summary>
    /// Compares two versions by semantic versioning precedence. Build metadata does not count.
    /// </summary>
    /// <param name="left">The first version.</param>
    /// <param name="right">The second version.</param>
    /// <returns>A negative number when <paramref name="left"/> is lower, zero when equal, and a positive number when higher.</returns>
    public static int Compare(SemanticVersion left, SemanticVersion right)
    {
        int majorOrder = left.Major.CompareTo(right.Major);
        if (majorOrder != 0)
        {
            return majorOrder;
        }

        int minorOrder = left.Minor.CompareTo(right.Minor);
        if (minorOrder != 0)
        {
            return minorOrder;
        }

        int patchOrder = left.Patch.CompareTo(right.Patch);
        if (patchOrder != 0)
        {
            return patchOrder;
        }

        return ComparePreRelease(left.PreRelease, right.PreRelease);
    }

    /// <summary>
    /// Writes the version as the text it was read from, without a leading <c>v</c> or build metadata.
    /// </summary>
    /// <returns>The version text, such as <c>0.2.0-rc.1</c>.</returns>
    public override string ToString()
    {
        string core = $"{Major}.{Minor}.{Patch}";
        return PreRelease is null ? core : $"{core}{PreReleaseSeparator}{PreRelease}";
    }

    private static bool TryReadVersion(string text, [MaybeNullWhen(false)] out SemanticVersion version)
    {
        version = null;
        string body = text.Length > 0 && text[0] == LeadingVersionMarker ? text[1..] : text;
        (string withoutMetadata, string? metadata) = SplitOnce(body, MetadataSeparator);
        if (metadata is not null && !AreIdentifiers(metadata, allowLeadingZeros: true))
        {
            return false;
        }

        (string core, string? preRelease) = SplitOnce(withoutMetadata, PreReleaseSeparator);
        if (!TryParseCore(core, out int major, out int minor, out int patch))
        {
            return false;
        }

        if (preRelease is not null && !AreIdentifiers(preRelease, allowLeadingZeros: false))
        {
            return false;
        }

        version = new SemanticVersion(major, minor, patch, preRelease);
        return true;
    }

    private static (string Before, string? After) SplitOnce(string text, char separator)
    {
        int index = text.IndexOf(separator, StringComparison.Ordinal);
        return index < 0 ? (text, null) : (text[..index], text[(index + 1)..]);
    }

    private static bool TryParseCore(string core, out int major, out int minor, out int patch)
    {
        string[] parts = core.Split(IdentifierSeparator);
        major = 0;
        minor = 0;
        patch = 0;
        if (parts.Length != 3 || !parts.All(IsNumericWithoutLeadingZero))
        {
            return false;
        }

        return int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out major)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minor)
            && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out patch);
    }

    private static bool AreIdentifiers(string text, bool allowLeadingZeros)
    {
        string[] identifiers = text.Split(IdentifierSeparator);
        return identifiers.All(identifier => IsValidIdentifier(identifier, allowLeadingZeros));
    }

    private static bool IsValidIdentifier(string identifier, bool allowLeadingZeros)
    {
        if (identifier.Length == 0 || !identifier.All(IsIdentifierCharacter))
        {
            return false;
        }

        bool isNumeric = identifier.All(char.IsAsciiDigit);
        return allowLeadingZeros || !isNumeric || IsNumericWithoutLeadingZero(identifier);
    }

    private static bool IsIdentifierCharacter(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character == PreReleaseSeparator;
    }

    private static bool IsNumericWithoutLeadingZero(string part)
    {
        if (part.Length == 0 || !part.All(char.IsAsciiDigit))
        {
            return false;
        }

        return part.Length == 1 || part[0] != Zero;
    }

    private static int ComparePreRelease(string? left, string? right)
    {
        if (left is null && right is null)
        {
            return 0;
        }

        // A release is higher than any pre-release of the same core version.
        if (left is null)
        {
            return 1;
        }

        if (right is null)
        {
            return -1;
        }

        return ComparePreReleaseIdentifiers(left.Split(IdentifierSeparator), right.Split(IdentifierSeparator));
    }

    private static int ComparePreReleaseIdentifiers(string[] left, string[] right)
    {
        int shared = Math.Min(left.Length, right.Length);
        for (int index = 0; index < shared; index++)
        {
            int order = CompareIdentifier(left[index], right[index]);
            if (order != 0)
            {
                return order;
            }
        }

        // With equal prefixes, the longer list of identifiers is higher.
        return left.Length.CompareTo(right.Length);
    }

    private static int CompareIdentifier(string left, string right)
    {
        bool leftIsNumeric = left.All(char.IsAsciiDigit);
        bool rightIsNumeric = right.All(char.IsAsciiDigit);
        if (leftIsNumeric && rightIsNumeric)
        {
            // Numbers have no leading zeros, so a longer number is a larger one.
            return left.Length != right.Length
                ? left.Length.CompareTo(right.Length)
                : string.CompareOrdinal(left, right);
        }

        // A number has lower precedence than text, and text is compared character by character.
        if (leftIsNumeric != rightIsNumeric)
        {
            return leftIsNumeric ? -1 : 1;
        }

        return string.CompareOrdinal(left, right);
    }
}
