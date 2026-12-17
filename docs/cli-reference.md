# CLI reference

`databuildra --help` exposes `init`, `debug`, `parse`, `compile`, `plan`, `run`,
`build`, `test`, `seed`, `snapshot`, `freshness`, `deps`, `list`, and `version`.
Common options include `--project-dir`, `--profiles-dir`, `--target`,
`--select`, `--exclude`, `--threads`, `--timeout`, `--fail-fast`, and
`--log-format text|json`. Offline commands are `parse`, `compile`, `plan`,
`deps`, and `list`. `run`, `build`, `seed`, and `snapshot` require `--apply`.
Exit codes are 0 success, 1 execution failure, 2 invalid input, and 130 cancellation.
