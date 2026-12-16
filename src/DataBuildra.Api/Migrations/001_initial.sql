CREATE TABLE IF NOT EXISTS databuildra_projects (
  id uuid PRIMARY KEY,
  name text NOT NULL UNIQUE,
  project_root text,
  created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE IF NOT EXISTS databuildra_runs (
  id uuid PRIMARY KEY,
  project_id uuid NOT NULL REFERENCES databuildra_projects(id),
  idempotency_key text NOT NULL,
  status text NOT NULL,
  created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_databuildra_runs_project_idempotency ON databuildra_runs (project_id, idempotency_key);
