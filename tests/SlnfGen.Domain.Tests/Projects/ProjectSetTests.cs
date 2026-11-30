using Shouldly;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Domain.Tests.Projects;

public sealed class ProjectSetTests
{
    [Fact]
    public void NewSet_IsEmpty()
    {
        ProjectSet set = new(capacity: 10);

        set.IsEmpty.ShouldBeTrue();
        set.Count.ShouldBe(0);
    }

    [Fact]
    public void Add_ThenContains_ReturnsTrue()
    {
        ProjectSet set = new(capacity: 10);

        set.Add(3);

        set.Contains(3).ShouldBeTrue();
        set.IsEmpty.ShouldBeFalse();
    }

    [Fact]
    public void Contains_NotAdded_ReturnsFalse()
    {
        ProjectSet set = new(capacity: 10);

        set.Add(3);

        set.Contains(4).ShouldBeFalse();
    }

    [Fact]
    public void Contains_NegativeId_ReturnsFalse()
    {
        ProjectSet set = new(capacity: 10);

        set.Contains(-1).ShouldBeFalse();
    }

    [Fact]
    public void Contains_IdBeyondCapacity_ReturnsFalse()
    {
        ProjectSet set = new(capacity: 10);

        set.Contains(500).ShouldBeFalse();
    }

    [Fact]
    public void Count_AddingSameIdTwice_CountsOnce()
    {
        ProjectSet set = new(capacity: 10);

        set.Add(2);
        set.Add(2);

        set.Count.ShouldBe(1);
    }

    [Fact]
    public void UnionWith_ContainsIdsFromBothSets()
    {
        ProjectSet first = new(capacity: 10);
        ProjectSet second = new(capacity: 10);
        first.Add(1);
        second.Add(8);

        first.UnionWith(second);

        first.ToArray().ShouldBe([1, 8]);
    }

    [Fact]
    public void ExceptWith_RemovesIdsOfTheOtherSet()
    {
        ProjectSet set = new(capacity: 10);
        ProjectSet removed = new(capacity: 10);
        set.Add(1);
        set.Add(2);
        set.Add(3);
        removed.Add(2);

        set.ExceptWith(removed);

        set.ToArray().ShouldBe([1, 3]);
    }

    [Fact]
    public void ExceptWith_RemovingEverything_LeavesEmptySet()
    {
        ProjectSet set = new(capacity: 10);
        set.Add(5);

        set.ExceptWith(set);

        set.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public void ToArray_InsertedOutOfOrder_ReturnsAscendingIds()
    {
        ProjectSet set = new(capacity: 100);
        set.Add(40);
        set.Add(7);
        set.Add(90);
        set.Add(0);

        set.ToArray().ShouldBe([0, 7, 40, 90]);
    }

    [Fact]
    public void ToArray_EmptySet_ReturnsEmptyArray()
    {
        ProjectSet set = new(capacity: 10);

        set.ToArray().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    public void Add_HighestIdForCapacity_IsCountedAndListed(int capacity)
    {
        ProjectSet set = new(capacity: capacity);
        int highestId = capacity - 1;

        set.Add(highestId);

        set.Contains(highestId).ShouldBeTrue();
        set.Count.ShouldBe(1);
        set.ToArray().ShouldBe([highestId]);
    }

    [Fact]
    public void ToArray_IdsAcrossWordBoundary_AreAscending()
    {
        ProjectSet set = new(capacity: 65);
        set.Add(64);
        set.Add(63);
        set.Add(0);

        set.ToArray().ShouldBe([0, 63, 64]);
        set.Count.ShouldBe(3);
    }

    [Fact]
    public void UnionWith_AcrossWordBoundary_KeepsBothWords()
    {
        ProjectSet first = new(capacity: 65);
        ProjectSet second = new(capacity: 65);
        first.Add(63);
        second.Add(64);

        first.UnionWith(second);

        first.ToArray().ShouldBe([63, 64]);
    }
}
