using DataBuildra.Scheduler;
using Xunit;

namespace DataBuildra.Tests;
public sealed class SchedulerTests
{
    [Fact] public async Task CronAndRetryUseInjectedClock() { var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero)); var job = new Job { Failures = 1 }; var engine = new SchedulerEngine(clock); var ran = await engine.TickAsync(new("a", "0 12 * * *", "UTC", MisfirePolicy.Skip, 1), null, job, default); Assert.True(ran); Assert.Equal(2, job.Calls); Assert.Equal(3, engine.History.Count); }
    [Fact] public async Task MisfireAndNoOverlapArePredictable() { var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 12, 1, 0, TimeSpan.Zero)); var engine = new SchedulerEngine(clock); var job = new Job(); var schedule = new ScheduleDefinition("a", "0 12 * * *", "UTC", MisfirePolicy.FireOnce); Assert.True(await engine.TickAsync(schedule, clock.GetUtcNow().AddMinutes(-2), job, default)); Assert.False(await engine.TickAsync(new("b", "0 12 * * *", "UTC", MisfirePolicy.Skip), null, job, default)); }
    private sealed class Job : IScheduledJob { public int Calls; public int Failures; public Task ExecuteAsync(string id, CancellationToken token) { Calls++; if (Failures-- > 0) throw new InvalidOperationException(); return Task.CompletedTask; } }
    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
}
