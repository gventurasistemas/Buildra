using Dapper;
using Npgsql;

namespace DataBuildra.Scheduler;

public interface IScheduleOccurrenceStore
{
    Task<bool> TryAcquireAsync(string scheduleId, DateTimeOffset occurrenceUtc, string leaseOwner, DateTimeOffset nowUtc, TimeSpan lease, CancellationToken cancellationToken);
}

public sealed class PostgresScheduleOccurrenceStore(string connectionString) : IScheduleOccurrenceStore
{
    public async Task<bool> TryAcquireAsync(string scheduleId, DateTimeOffset occurrenceUtc, string leaseOwner, DateTimeOffset nowUtc, TimeSpan lease, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition("CREATE TABLE IF NOT EXISTS databuildra_schedule_occurrences (schedule_id text NOT NULL, occurrence_utc timestamptz NOT NULL, lease_owner text NULL, lease_expires_utc timestamptz NULL, started_at_utc timestamptz NOT NULL, PRIMARY KEY(schedule_id, occurrence_utc));", cancellationToken: cancellationToken));
        return await connection.ExecuteAsync(new CommandDefinition("INSERT INTO databuildra_schedule_occurrences(schedule_id,occurrence_utc,lease_owner,lease_expires_utc,started_at_utc) VALUES(@scheduleId,@occurrenceUtc,@leaseOwner,@expires,@now) ON CONFLICT(schedule_id,occurrence_utc) DO UPDATE SET lease_owner=EXCLUDED.lease_owner,lease_expires_utc=EXCLUDED.lease_expires_utc WHERE databuildra_schedule_occurrences.lease_expires_utc <= @now;", new { scheduleId, occurrenceUtc, leaseOwner, expires = nowUtc + lease, now = nowUtc }, cancellationToken: cancellationToken)) == 1;
    }
}
