using Shouldly;
using SlnfGen.Domain.Projects;
using System.Diagnostics.CodeAnalysis;
using Xunit;

namespace SlnfGen.Domain.Tests.Projects;

/// <summary>
/// Checks that the span-based <see cref="ProjectPath.Combine"/> and <see cref="ProjectPath.Relative"/> produce the same text
/// as the list-based algorithm they replaced, for many random path pairs. The reference below is that algorithm, kept as a
/// specification so that a later change cannot alter the paths the generated filters contain.
/// </summary>
[SuppressMessage("Security", "CA5394", Justification = "The random paths are seeded test data, not a security boundary.")]
public sealed class ProjectPathReferenceEquivalenceTests
{
    private const int CaseCount = 4000;
    private const int RandomSeed = 20261201;
    private static readonly string[] Segments = ["a", "B", "..", ".", "", "src", "Lib", "..", "app.csproj"];
    private static readonly string[] Prefixes = ["", "", "/", "C:", "\\", "/x/"];

    [Fact]
    public void Combine_RandomPaths_MatchesTheListBasedReference()
    {
        var random = new Random(RandomSeed);
        for (int caseIndex = 0; caseIndex < CaseCount; caseIndex++)
        {
            var directory = ProjectPath.From(RandomText(random));
            string relative = RandomText(random);

            string actual = directory.Combine(relative).Value;

            actual.ShouldBe(ReferenceCombine(directory.Value, relative), $"combine '{directory.Value}' with '{relative}'");
        }
    }

    [Fact]
    public void Relative_RandomPaths_MatchesTheListBasedReference()
    {
        var random = new Random(RandomSeed + 1);
        for (int caseIndex = 0; caseIndex < CaseCount; caseIndex++)
        {
            var fromDirectory = ProjectPath.From(RandomText(random));
            var toPath = ProjectPath.From(RandomText(random));

            string actual = ProjectPath.Relative(fromDirectory, toPath).Value;

            actual.ShouldBe(
                ReferenceRelative(fromDirectory.Value, toPath.Value),
                $"relative from '{fromDirectory.Value}' to '{toPath.Value}'");
        }
    }

    private static string RandomText(Random random)
    {
        string prefix = Prefixes[random.Next(Prefixes.Length)];
        int count = random.Next(0, 6);
        var parts = new List<string>();
        for (int index = 0; index < count; index++)
        {
            parts.Add(Segments[random.Next(Segments.Length)]);
        }

        char separator = random.Next(4) == 0 ? '\\' : '/';
        return prefix + string.Join(separator, parts);
    }

    private static string ReferenceCombine(string directory, string relative)
    {
        string forwardSlashes = relative.Replace('\\', '/');
        if (IsAbsolute(forwardSlashes))
        {
            return ProjectPath.From(forwardSlashes).Value;
        }

        bool isRooted = directory.StartsWith('/');
        var resolved = new List<string>();
        AppendResolvingParents(resolved, isRooted, SplitSegments(directory));
        AppendResolvingParents(resolved, isRooted, SplitSegments(forwardSlashes));
        return Join(isRooted, resolved);
    }

    private static string ReferenceRelative(string fromDirectory, string toPath)
    {
        List<string> fromSegments = SplitSegments(fromDirectory);
        List<string> toSegments = SplitSegments(toPath);
        int commonCount = 0;
        while (commonCount < fromSegments.Count
            && commonCount < toSegments.Count
            && string.Equals(fromSegments[commonCount], toSegments[commonCount], StringComparison.OrdinalIgnoreCase))
        {
            commonCount++;
        }

        var relative = new List<string>();
        for (int climb = commonCount; climb < fromSegments.Count; climb++)
        {
            relative.Add("..");
        }

        relative.AddRange(toSegments.Skip(commonCount));
        return Join(isRooted: false, relative);
    }

    private static bool IsAbsolute(string forwardSlashes)
    {
        bool hasDrive = forwardSlashes.Length >= 2 && forwardSlashes[1] == ':';
        return forwardSlashes.StartsWith('/') || hasDrive;
    }

    private static List<string> SplitSegments(string forwardSlashes)
    {
        var segments = new List<string>();
        foreach (string segment in forwardSlashes.Split('/'))
        {
            if (segment.Length > 0 && !string.Equals(segment, ".", StringComparison.Ordinal))
            {
                segments.Add(segment);
            }
        }

        return segments;
    }

    private static void AppendResolvingParents(List<string> resolved, bool isRooted, List<string> segments)
    {
        foreach (string segment in segments)
        {
            if (!string.Equals(segment, "..", StringComparison.Ordinal))
            {
                resolved.Add(segment);
                continue;
            }

            bool canRemoveSegment = resolved.Count > 0 && !string.Equals(resolved[^1], "..", StringComparison.Ordinal);
            if (canRemoveSegment)
            {
                resolved.RemoveAt(resolved.Count - 1);
            }
            else if (!isRooted)
            {
                resolved.Add(segment);
            }
        }
    }

    private static string Join(bool isRooted, List<string> segments)
    {
        string joined = string.Join('/', segments);
        return isRooted ? "/" + joined : joined;
    }
}
