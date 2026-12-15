# Migration and compatibility

DataBuildra artifacts are native contracts and must not be renamed to imply dbt
compatibility. Migrate incrementally: compile offline, compare manifest and SQL,
run against a disposable schema, then promote after review. Preserve state
snapshots and adapter-specific backups when changing schemas. The supported,
partial, and not-tested matrix is maintained in [compatibility.md](compatibility.md).
