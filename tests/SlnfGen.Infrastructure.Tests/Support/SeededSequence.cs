namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// A small seeded generator (xorshift), so that the random cases are the same on every run and every platform.
/// </summary>
/// <param name="seed">The seed.</param>
internal sealed class SeededSequence(ulong seed)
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
