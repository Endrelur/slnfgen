using System.Numerics;

namespace SlnfGen.Domain.Projects;

/// <summary>
/// Holds a set of project ids as a bitset, so the closure and selection code can combine sets without allocating
/// per project.
/// </summary>
/// <remarks>
/// Ids must be in the range 0 to capacity minus one. Operations on two sets require both to have the same capacity.
/// </remarks>
public sealed class ProjectSet(int capacity)
{
    private const int BitsPerWord = 64;

    private readonly ulong[] words = new ulong[(capacity + BitsPerWord - 1) / BitsPerWord];

    /// <summary>
    /// Gets the number of ids in the set.
    /// </summary>
    public int Count
    {
        get
        {
            int count = 0;
            foreach (ulong word in words)
            {
                count += BitOperations.PopCount(word);
            }

            return count;
        }
    }

    /// <summary>
    /// Gets a value that is true when the set has no ids.
    /// </summary>
    public bool IsEmpty => words.All(word => word == 0);

    /// <summary>
    /// Adds a project id to the set.
    /// </summary>
    /// <param name="projectId">The id to add.</param>
    public void Add(int projectId)
    {
        words[projectId / BitsPerWord] |= BitMaskFor(projectId);
    }

    /// <summary>
    /// Checks whether a project id is in the set.
    /// </summary>
    /// <param name="projectId">The id to look for.</param>
    /// <returns>True when the id is in the set. Ids outside the capacity are never in the set.</returns>
    public bool Contains(int projectId)
    {
        if (projectId < 0 || projectId / BitsPerWord >= words.Length)
        {
            return false;
        }

        return (words[projectId / BitsPerWord] & BitMaskFor(projectId)) != 0;
    }

    /// <summary>
    /// Adds every id of another set to this set.
    /// </summary>
    /// <param name="other">The set whose ids are added.</param>
    public void UnionWith(ProjectSet other)
    {
        for (int wordIndex = 0; wordIndex < words.Length; wordIndex++)
        {
            words[wordIndex] |= other.words[wordIndex];
        }
    }

    /// <summary>
    /// Removes every id of another set from this set.
    /// </summary>
    /// <param name="other">The set whose ids are removed.</param>
    public void ExceptWith(ProjectSet other)
    {
        for (int wordIndex = 0; wordIndex < words.Length; wordIndex++)
        {
            words[wordIndex] &= ~other.words[wordIndex];
        }
    }

    /// <summary>
    /// Lists the ids in the set in ascending order.
    /// </summary>
    /// <returns>The ids, smallest first.</returns>
    public int[] ToArray()
    {
        int[] ids = new int[Count];
        int nextIndex = 0;
        for (int wordIndex = 0; wordIndex < words.Length; wordIndex++)
        {
            ulong remainingBits = words[wordIndex];
            while (remainingBits != 0)
            {
                int bitIndex = BitOperations.TrailingZeroCount(remainingBits);
                ids[nextIndex] = (wordIndex * BitsPerWord) + bitIndex;
                nextIndex++;
                remainingBits = WithoutLowestSetBit(remainingBits);
            }
        }

        return ids;
    }

    private static ulong BitMaskFor(int projectId)
    {
        return 1UL << (projectId % BitsPerWord);
    }

    private static ulong WithoutLowestSetBit(ulong bits)
    {
        return bits & (bits - 1);
    }
}
