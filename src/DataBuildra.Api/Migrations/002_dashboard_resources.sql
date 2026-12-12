CREATE TABLE IF NOT EXISTS databuildra_connections (
  id uuid PRIMARY KEY,
  project_id uuid NOT NULL REFERENCES databuildra_projects(id),
  name text NOT NULL,
  adapter text NOT NULL,
  secret_reference text NOT NULL,
  created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
  UNIQUE (project_id, name)
);

CREATE TABLE IF NOT EXISTS databuildra_schedules (
  id uuid PRIMARY KEY,
  project_id uuid NOT NULL REFERENCES databuildra_projects(id),
  cron_expression text NOT NULL,
  enabled boolean NOT NULL DEFAULT true,
  created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);
