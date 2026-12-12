namespace DataBuildra.Scheduler;

public enum MisfirePolicy { Skip, FireOnce }
public sealed record ScheduleDefinition(string Id, string Cron, string TimeZoneId, MisfirePolicy MisfirePolicy, int MaxRetries = 0);
public sealed record ScheduleHistory(string ScheduleId, DateTimeOffset OccurredAtUtc, bool Started, int Attempt, string? Error = null);

public interface IScheduledJob { Task ExecuteAsync(string scheduleId, CancellationToken cancellationToken); }

public sealed class CronSchedule
{
    private readonly string _minute;
    private readonly string _hour;
    public CronSchedule(string expression)
    {
        var parts = expression.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 5 || parts[2..].Any(part => part != "*")) throw new ArgumentException("Only five-field minute/hour cron expressions with wildcard day fields are supported.", nameof(expression));
        _minute = parts[0]; _hour = parts[1];
    }
    public bool IsMatch(DateTime local) => Matches(_minute, local.Minute, 0, 59) && Matches(_hour, local.Hour, 0, 23);
    private static bool Matches(string field, int value, int min, int max) => field == "*" || (field.StartsWith("*/", StringComparison.Ordinal) && int.TryParse(field[2..], out var interval) && interval > 0 && value % interval == 0) || (int.TryParse(field, out var exact) && exact >= min && exact <= max && exact == value);
}

public sealed class SchedulerEngine(TimeProvider timeProvider)
{
    private readonly HashSet<string> _running = new(StringComparer.Ordinal);
    private readonly List<ScheduleHistory> _history = [];
    public IReadOnlyList<ScheduleHistory> History => _history.AsReadOnly();
    public async Task<bool> TickAsync(ScheduleDefinition schedule, DateTimeOffset? lastTickUtc, IScheduledJob job, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(schedule.TimeZoneId);
        var local = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var cron = new CronSchedule(schedule.Cron);
        var missed = lastTickUtc is not null && !cron.IsMatch(local) && schedule.MisfirePolicy == MisfirePolicy.FireOnce;
        if ((!cron.IsMatch(local) && !missed) || !TryStart(schedule.Id)) return false;
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                _history.Add(new(schedule.Id, now, true, attempt));
                try { await job.ExecuteAsync(schedule.Id, cancellationToken); return true; }
                catch (Exception ex) when (attempt < schedule.MaxRetries) { _history.Add(new(schedule.Id, now, false, attempt, ex.GetType().Name)); }
            }
        }
        finally { lock (_running) _running.Remove(schedule.Id); }
    }
    private bool TryStart(string id) { lock (_running) return _running.Add(id); }
}
