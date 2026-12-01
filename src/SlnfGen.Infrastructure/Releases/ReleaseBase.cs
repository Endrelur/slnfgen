namespace SlnfGen.Infrastructure.Releases;

/// <summary>
/// The address under which a release publishes its static files, and whether the user replaced the GitHub default.
/// </summary>
/// <param name="Root">The address without a trailing slash, such as <c>https://github.com/Endrelur/slnfgen/releases</c>.</param>
/// <param name="IsOverridden">True when the address came from the SLNFGEN_RELEASE_BASE_URL variable.</param>
internal sealed record ReleaseBase(Uri Root, bool IsOverridden);
