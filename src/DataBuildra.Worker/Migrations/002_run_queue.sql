CREATE TABLE IF NOT EXISTS databuildra_run_jobs (
  id uuid PRIMARY KEY,
  idempotency_key text NOT NULL UNIQUE,
  payload jsonb NOT NULL,
  status text NOT NULL CHECK (status IN ('Queued', 'Running', 'Succeeded', 'Failed', 'Cancelled')),
  created_at_utc timestamptz NOT NULL,
  lease_owner text NULL,
  lease_expires_at_utc timestamptz NULL,
  cancellation_requested boolean NOT NULL DEFAULT false,
  attempts integer NOT NULL DEFAULT 0
);
CREATE INDEX IF NOT EXISTS ix_databuildra_run_jobs_claim ON databuildra_run_jobs (status, lease_expires_at_utc, created_at_utc);
