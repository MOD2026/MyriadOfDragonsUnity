using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
public sealed class IapBackgroundServiceTests
{
    [Test]
    public async Task EachJobRunsOncePerConfiguredInterval()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 10, 21, 0, 0, 0, TimeSpan.Zero));
        var jobs = new FakeJobs();
        var runner = new IapJobRunner(new IapJobRunnerOptions(300, 3600), clock, new AlwaysRunLock(), jobs.Retry, jobs.Voids, new NoJitter());
        await runner.TickAsync();
        await runner.TickAsync();
        clock.Advance(TimeSpan.FromSeconds(300));
        await runner.TickAsync();
        clock.Advance(TimeSpan.FromSeconds(3300));
        await runner.TickAsync();
        Assert.That(jobs.RetryCount, Is.EqualTo(3));
        Assert.That(jobs.VoidCount, Is.EqualTo(2));
    }

    [Test]
    public async Task TwoInstancesDoNotDoubleProcessWhenOnlyOneGetsTheDistributedLock()
    {
        var clock = new FakeClock(DateTimeOffset.UtcNow);
        var jobs = new FakeJobs();
        var runnerA = new IapJobRunner(new IapJobRunnerOptions(300, 3600), clock, new SelectiveLock(true), jobs.Retry, jobs.Voids, new NoJitter());
        var runnerB = new IapJobRunner(new IapJobRunnerOptions(300, 3600), clock, new SelectiveLock(false), jobs.Retry, jobs.Voids, new NoJitter());
        await Task.WhenAll(runnerA.TickAsync(), runnerB.TickAsync());
        Assert.That(jobs.RetryCount, Is.EqualTo(1));
        Assert.That(jobs.VoidCount, Is.EqualTo(1));
    }

    private sealed class FakeClock : IServerUtcClock
    {
        public FakeClock(DateTimeOffset utcNow) => UtcNow = utcNow;
        public DateTimeOffset UtcNow { get; private set; }
        public void Advance(TimeSpan amount) => UtcNow += amount;
    }

    private sealed class FakeJobs
    {
        public int RetryCount { get; private set; }
        public int VoidCount { get; private set; }
        public Task<int> Retry(DateTimeOffset _, CancellationToken __) { RetryCount++; return Task.FromResult(0); }
        public Task<int> Voids(DateTimeOffset _, CancellationToken __) { VoidCount++; return Task.FromResult(0); }
    }

    private sealed class AlwaysRunLock : IIapJobLock
    {
        public async Task<bool> TryRunAsync(string _, Func<CancellationToken, Task> action, CancellationToken cancellationToken)
        {
            await action(cancellationToken);
            return true;
        }
    }

    private sealed class NoJitter : IIapJobJitter
    {
        public TimeSpan Apply(TimeSpan interval) => interval;
    }

    private sealed class SelectiveLock : IIapJobLock
    {
        private readonly bool ownsLock;
        public SelectiveLock(bool ownsLock) => this.ownsLock = ownsLock;
        public async Task<bool> TryRunAsync(string _, Func<CancellationToken, Task> action, CancellationToken cancellationToken)
        {
            if (!ownsLock) return false;
            await action(cancellationToken);
            return true;
        }
    }
}
