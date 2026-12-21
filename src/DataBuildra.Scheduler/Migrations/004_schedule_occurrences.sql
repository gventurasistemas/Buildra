CREATE TABLE IF NOT EXISTS databuildra_schedule_occurrences (
  schedule_id text NOT NULL,
  occurrence_utc timestamptz NOT NULL,
  lease_owner text NULL,
  lease_expires_utc timestamptz NULL,
  started_at_utc timestamptz NOT NULL,
  PRIMARY KEY (schedule_id, occurrence_utc)
);
