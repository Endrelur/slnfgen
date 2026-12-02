using Shouldly;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Compares the matcher of MSBuild file patterns with a plain reference matcher on random patterns and paths, and checks that
/// a pattern with tens of thousands of segments neither overflows the stack nor takes long.
/// </summary>
public sealed class GlobPatternDifferentialTests
{
    private const int Seed = 20261202;
    private const int CaseCount = 2_000;
    private const int FinishBoundSeconds = 5;
    private const int ManyDoubleStars = 50_000;
    private const int ManySegments = 20_000;

    private static readonly string[] PatternSegments =
    [
        "a", "A", "b", "B", "ab", "*", "?", "**", "**", "a*", "*b", "x?", string.Empty, ".z", "é", "É", "*a*", "??", "**a", "a**",
    ];

    private static readonly string[] PathSegments =
    [
        "a", "A", "b", "B", "ab", "AB", "aB", string.Empty, "x", "xa", "é", "É", ".z", "bb", "abc", "ba",
    ];

    [Fact]
    public void Matches_RandomPatterns_AgreeWithTheReferenceMatcher()
    {
        var random = new SeededSequence(Seed);
        List<string> disagreements = [];
        for (int index = 0; index < CaseCount; index++)
        {
            string pattern = RandomText(random, PatternSegments, maxSegments: 9);
            string path = RandomText(random, PathSegments, maxSegments: 8);
            bool expected = ReferenceMatcher.Matches(pattern, path);
            if (GlobPattern.Matches(pattern, path) != expected)
            {
                disagreements.Add($"'{pattern}' on '{path}': expected {expected}");
            }
        }

        disagreements.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("b/**/**/**/*/*", "b/a/a/b", true)]
    [InlineData("**/**", "", true)]
    [InlineData("a/**/**/b", "a/b", true)]
    [InlineData("a/**/**/b", "a/x/y/z/b", true)]
    [InlineData("a/**/**/b", "a/x/y/z/c", false)]
    public void Matches_ConsecutiveDoubleStars_MeanOneDoubleStar(string pattern, string path, bool expected)
    {
        GlobPattern.Matches(pattern, path).ShouldBe(expected);
        ReferenceMatcher.Matches(pattern, path).ShouldBe(expected);
    }

    [Fact]
    public async Task Matches_FiftyThousandDoubleStars_FinishesWithoutOverflowingTheStack()
    {
        string pattern = string.Join('/', Enumerable.Repeat("**", ManyDoubleStars)) + "/*.zzz";
        bool matched = false;

        bool finished = await WithinBound.FinishesAsync(() => matched = GlobPattern.Matches(pattern, "d0/d1/f.zzz"), FinishBoundSeconds);

        finished.ShouldBeTrue($"the match did not finish within {FinishBoundSeconds} seconds");
        matched.ShouldBeTrue();
    }

    [Fact]
    public async Task Matches_TwentyThousandSegments_FinishesWithoutOverflowingTheStack()
    {
        string pattern = string.Join('/', Enumerable.Repeat("*/**", ManySegments / 2));
        bool matched = true;

        bool finished = await WithinBound.FinishesAsync(() => matched = GlobPattern.Matches(pattern, "d0/d1/f.zzz"), FinishBoundSeconds);

        finished.ShouldBeTrue($"the match did not finish within {FinishBoundSeconds} seconds");
        matched.ShouldBeFalse();
    }

    [Fact]
    public void Compile_ConsecutiveDoubleStars_KeepsOne()
    {
        GlobPattern.Compile("a/**/**/**/b/**/**").ShouldBe(["a", "**", "b", "**"]);
    }

    private static string RandomText(SeededSequence random, string[] segments, int maxSegments)
    {
        int count = random.Next(0, maxSegments + 1);
        List<string> picked = [];
        if (random.NextDouble() < 0.3)
        {
            picked.Add(string.Empty);
        }

        for (int index = 0; index < count; index++)
        {
            picked.Add(segments[random.Next(segments.Length)]);
        }

        string text = string.Join('/', picked);
        if (random.NextDouble() < 0.15)
        {
            text += "/";
        }

        if (random.NextDouble() < 0.05)
        {
            int slash = text.IndexOf('/', StringComparison.Ordinal);
            text = slash < 0 ? text : string.Concat(text.AsSpan(0, slash), "\\", text.AsSpan(slash + 1));
        }

        return text;
    }

    /// <summary>
    /// The plain reading of an MSBuild pattern: a name segment matches one folder or file name with <c>*</c> and <c>?</c>,
    /// compared without case, and <c>**</c> matches zero or more names. It is written for clarity, not speed.
    /// </summary>
    private static class ReferenceMatcher
    {
        public static bool Matches(string pattern, string path)
        {
            string[] patternSegments = pattern.Replace('\\', '/').Split('/');
            string[] pathSegments = path.Replace('\\', '/').Split('/');
            Dictionary<(int, int), bool> known = [];
            return SegmentsMatch(patternSegments, pathSegments, 0, 0, known);
        }

        private static bool SegmentsMatch(string[] pattern, string[] path, int patternIndex, int pathIndex, Dictionary<(int, int), bool> known)
        {
            if (known.TryGetValue((patternIndex, pathIndex), out bool answer))
            {
                return answer;
            }

            bool result;
            if (patternIndex == pattern.Length)
            {
                result = pathIndex == path.Length;
            }
            else if (string.Equals(pattern[patternIndex], "**", StringComparison.Ordinal))
            {
                result = Enumerable.Range(pathIndex, path.Length - pathIndex + 1)
                    .Any(skip => SegmentsMatch(pattern, path, patternIndex + 1, skip, known));
            }
            else
            {
                result = pathIndex < path.Length
                    && NameMatches(pattern[patternIndex], path[pathIndex])
                    && SegmentsMatch(pattern, path, patternIndex + 1, pathIndex + 1, known);
            }

            known[(patternIndex, pathIndex)] = result;
            return result;
        }

        private static bool NameMatches(string pattern, string name)
        {
            bool[][] table = [.. Enumerable.Range(0, pattern.Length + 1).Select(_ => new bool[name.Length + 1])];
            table[0][0] = true;
            for (int row = 1; row <= pattern.Length; row++)
            {
                for (int column = 0; column <= name.Length; column++)
                {
                    char wanted = pattern[row - 1];
                    if (wanted == '*')
                    {
                        table[row][column] = table[row - 1][column] || (column > 0 && table[row][column - 1]);
                    }
                    else if (column > 0 && (wanted == '?' || char.ToUpperInvariant(wanted) == char.ToUpperInvariant(name[column - 1])))
                    {
                        table[row][column] = table[row - 1][column - 1];
                    }
                }
            }

            return table[pattern.Length][name.Length];
        }
    }

    /// <summary>
    /// A small seeded generator (xorshift), so that the random cases are the same on every run and every platform.
    /// </summary>
    /// <param name="seed">The seed.</param>
    private sealed class SeededSequence(ulong seed)
    {
        private ulong state = seed == 0 ? 1 : seed;

        public int Next(int minValue, int maxValueExclusive)
        {
            return minValue + (int)(NextBits() % (ulong)(maxValueExclusive - minValue));
        }

        public int Next(int maxValueExclusive)
        {
            return Next(minValue: 0, maxValueExclusive);
        }

        public double NextDouble()
        {
            return (NextBits() >> 11) * (1.0 / (1UL << 53));
        }

        private ulong NextBits()
        {
            state ^= state << 13;
            state ^= state >> 7;
            state ^= state << 17;
            return state;
        }
    }
}
