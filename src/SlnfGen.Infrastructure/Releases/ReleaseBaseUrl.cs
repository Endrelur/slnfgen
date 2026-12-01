using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Probes;

namespace SlnfGen.Infrastructure.Releases;

/// <summary>
/// Chooses the release base address: the GitHub releases of the project, or the address that the SLNFGEN_RELEASE_BASE_URL
/// variable names. The override must be https, except for the two loopback hosts that the tests use.
/// </summary>
internal static class ReleaseBaseUrl
{
    /// <summary>
    /// The environment variable that replaces the default release address.
    /// </summary>
    public const string VariableName = "SLNFGEN_RELEASE_BASE_URL";

    private const string DefaultRoot = "https://github.com/Endrelur/slnfgen/releases";
    private const string LoopbackIpv4 = "127.0.0.1";
    private const string LoopbackName = "localhost";

    /// <summary>
    /// Reads the release base address from the environment.
    /// </summary>
    /// <param name="variables">The environment variables.</param>
    /// <returns>The base address, or an <see cref="ErrorCode.InvalidArgument"/> failure that names the variable.</returns>
    public static Result<ReleaseBase> Resolve(IEnvironmentVariables variables)
    {
        string? value = variables.Get(VariableName);
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result.Success(new ReleaseBase(new Uri(DefaultRoot), IsOverridden: false));
        }

        string text = value.Trim().TrimEnd('/');
        if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? root) || !IsAllowed(root))
        {
            return Result.Failure<ReleaseBase>(new Error(
                Code: ErrorCode.InvalidArgument,
                Message: $"{VariableName} must be an https:// address. Only http://127.0.0.1 and http://localhost are allowed, "
                    + "and only for tests. The address may not contain a user name, a query or a fragment.",
                Path: null));
        }

        return Result.Success(new ReleaseBase(root, IsOverridden: true));
    }

    private static bool IsAllowed(Uri root)
    {
        if (root.UserInfo.Length > 0 || root.Query.Length > 0 || root.Fragment.Length > 0)
        {
            return false;
        }

        if (string.Equals(root.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
        {
            return true;
        }

        return string.Equals(root.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal) && IsLoopback(root.Host);
    }

    private static bool IsLoopback(string host)
    {
        return string.Equals(host, LoopbackIpv4, StringComparison.Ordinal)
            || string.Equals(host, LoopbackName, StringComparison.Ordinal);
    }
}
