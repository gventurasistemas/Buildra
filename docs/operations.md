# Operations

Build the non-root image with `docker build -t databuildra:dev .`. Compose
provides PostgreSQL 17 metadata with healthcheck and a named volume; inspect
`docker-compose.yml` before use. Mount projects at `/workspace` and ensure UID
10001 can write artifacts. Keep credentials outside images and logs, review SQL,
and retain manifest, run-results, and state snapshots as evidence.
