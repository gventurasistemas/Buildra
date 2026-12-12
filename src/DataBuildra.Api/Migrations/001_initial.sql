CREATE TABLE IF NOT EXISTS databuildra_projects (
  id uuid PRIMARY KEY,
  name text NOT NULL UNIQUE,
  created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE IF NOT EXISTS databuildra_runs (
  id uuid PRIMARY KEY,
  project_id uuid NOT NULL REFERENCES databuildra_projects(id),
  idempotency_key text NOT NULL UNIQUE,
  status text NOT NULL,
  created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);
