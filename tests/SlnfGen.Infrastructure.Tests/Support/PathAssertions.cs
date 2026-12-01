using Shouldly;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Compares paths by the location they name, ignoring the separator that spells them. Windows returns backslash paths from
/// the file system and the tool returns forward-slash paths for projects, so one location has two spellings there.
/// </summary>
internal static class PathAssertions
{
    /// <summary>
    /// Replaces every backslash with a forward slash, so that two spellings of one path compare equal.
    /// </summary>
    /// <param name="path">The path to normalise.</param>
    /// <returns>The path with forward slashes only.</returns>
    public static string Normalized(string path)
    {
        return path.Replace('\\', '/');
    }

    /// <summary>
    /// Asserts that the path names the same location as the expected path, whichever separator either one uses.
    /// </summary>
    /// <param name="actual">The path that the code returned.</param>
    /// <param name="expected">The path that the test expects.</param>
    public static void ShouldBeSamePathAs(this string? actual, string expected)
    {
        string? normalizedActual = actual is null ? null : Normalized(actual);
        normalizedActual.ShouldBe(Normalized(expected));
    }

    /// <summary>
    /// Asserts that the paths name the same locations in the same order, whichever separator either list uses.
    /// </summary>
    /// <param name="actual">The paths that the code returned.</param>
    /// <param name="expected">The paths that the test expects.</param>
    public static void ShouldBeSamePathsAs(this IEnumerable<string> actual, IEnumerable<string> expected)
    {
        actual.Select(Normalized).ShouldBe(expected.Select(Normalized));
    }
}
