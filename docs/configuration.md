# Configuration reference

Projects use `databuildra.yml`; `examples/sales` is the canonical fixture.
Profiles select adapter, target, schema, and environment-backed connection.
Secrets belong in environment variables or an external secret store, never in
committed YAML. Models, seeds, snapshots, tests, packages, contracts, and
state/defer declarations are validated by the loader; unsupported settings
fail with diagnostics rather than being ignored.
