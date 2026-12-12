using NSubstitute;
using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using System.Collections.Concurrent;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

/// <summary>
/// Checks how project reads overlap. With two or more workers, reads run at the same time. With one worker or none, one
/// read runs at a time, on the calling thread.
/// </summary>
public sealed class ProjectReadRunnerConcurrencyTests
{
    private const int ProjectCount = 4;

    [Fact]
    public void ReadAll_TwoWorkers_OverlapsAtLeastTwoReads()
    {
        var reader = new OverlapRecordingReader(waitForPeer: true);
        var runner = new ProjectReadRunner(reader, Substitute.For<IProgressReporter>());

        IReadOnlyList<Result<ProjectReferences>> reads = ReadAll(runner, parallelism: 2);

        reads.Count.ShouldBe(ProjectCount);
        reader.MaxConcurrentReads.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReadAll_AtMostOneWorker_ReadsOneAtATimeOnTheCallingThread(int parallelism)
    {
        var reader = new OverlapRecordingReader(waitForPeer: false);
        var runner = new ProjectReadRunner(reader, Substitute.For<IProgressReporter>());

        IReadOnlyList<Result<ProjectReferences>> reads = ReadAll(runner, parallelism);

        reads.Count.ShouldBe(ProjectCount);
        reader.MaxConcurrentReads.ShouldBe(1);
        reader.ReadingThreadIds.ShouldNotBeEmpty();
        reader.ReadingThreadIds.ShouldAllBe(threadId => threadId == Environment.CurrentManagedThreadId);
    }

    private static IReadOnlyList<Result<ProjectReferences>> ReadAll(ProjectReadRunner runner, int parallelism)
    {
        var projects = Enumerable.Range(1, ProjectCount)
            .Select(index => ProjectPath.From($"/repo/src/P{index}/P{index}.csproj"))
            .ToList();
        var solution = new SolutionModel(
            FullPath: "/repo/App.slnx",
            Directory: "/repo",
            Projects: projects,
            WebSites: []);

        Result<IReadOnlyList<Result<ProjectReferences>>> result = runner.ReadAll(
            solution: solution,
            properties: new Dictionary<string, string>(StringComparer.Ordinal),
            parallelism: parallelism,
            cancellationToken: CancellationToken.None);
        return ResultAssertions.ValueOf(result);
    }

    /// <summary>
    /// Answers each read with an empty project and records how many reads were in flight at the same time, and on which
    /// threads. When it waits for a peer, a read holds until a second read is in flight, or until the wait runs out, so an
    /// overlap is shown without a fixed delay.
    /// </summary>
    private sealed class OverlapRecordingReader(bool waitForPeer) : IProjectReferenceReader
    {
        private static readonly TimeSpan PeerWait = TimeSpan.FromSeconds(2);

        private readonly Lock gate = new();
        private readonly ConcurrentBag<int> readingThreadIds = new();
        private int inFlight;
        private int maxInFlight;

        /// <summary>
        /// Gets the largest number of reads that were in flight at the same time.
        /// </summary>
        public int MaxConcurrentReads
        {
            get
            {
                lock (gate)
                {
                    return maxInFlight;
                }
            }
        }

        /// <summary>
        /// Gets the managed thread id of each read, in the order the reads started.
        /// </summary>
        public IReadOnlyCollection<int> ReadingThreadIds => readingThreadIds.ToArray();

        /// <summary>
        /// Records the read, waits for a peer when asked to, and returns an empty project.
        /// </summary>
        /// <param name="request">The read request, whose project is returned.</param>
        /// <returns>A successful read with no references.</returns>
        public Result<ProjectReferences> Read(ProjectReadRequest request)
        {
            readingThreadIds.Add(Environment.CurrentManagedThreadId);
            EnterRead();
            if (waitForPeer)
            {
                WaitForPeer();
            }

            LeaveRead();
            return Result.Success(new ProjectReferences(Project: request.Project, Resolved: [], Unresolved: []));
        }

        private void EnterRead()
        {
            lock (gate)
            {
                inFlight++;
                maxInFlight = Math.Max(maxInFlight, inFlight);
            }
        }

        private void LeaveRead()
        {
            lock (gate)
            {
                inFlight--;
            }
        }

        private void WaitForPeer()
        {
            DateTime deadline = DateTime.UtcNow + PeerWait;
            while (DateTime.UtcNow < deadline && CurrentInFlight() < 2)
            {
                Thread.Sleep(millisecondsTimeout: 1);
            }
        }

        private int CurrentInFlight()
        {
            lock (gate)
            {
                return inFlight;
            }
        }
    }
}
