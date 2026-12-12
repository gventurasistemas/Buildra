CREATE TABLE IF NOT EXISTS databuildra_project_insights (
  project_id uuid PRIMARY KEY REFERENCES databuildra_projects(id),
  nodes jsonb NOT NULL,
  edges jsonb NOT NULL,
  freshness jsonb NOT NULL,
  tests jsonb NOT NULL,
  updated_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);
