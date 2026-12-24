# P40 — Release audit

Audit date: 2026-12-15. Scope: requirements P0–P3, licensing, branding,
security, tests, installation, and compatibility evidence. No publication, tag,
push, or production execution was performed.

## Evidence

- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror`: passed with 0 warnings/errors.
- `DocumentationTests`: 1/1 passed; `git diff --check`: passed.
- Local tool install, Windows/Linux self-contained artifacts, checksums, Docker
  build, SBOM, and Trivy scan are recorded in the distribution and container specs.
- Apache-2.0 project license, security reporting, non-root image, parameterized
  values, identifier quoting, and opt-in telemetry are documented.

## Findings and decision

**NO-GO for public release.** The package is an alpha preview only. The full
solution test run previously recorded 211 passing tests and 8 environment-
conditional failures requiring the fixed dbt OSS reference or PostgreSQL
connection. External NuGet/container publication, signed release metadata,
and production rollback have not been authorized or validated. Compatibility
claims therefore remain limited to the matrix in `docs/compatibility.md`.

The no-go is explicit rather than a hidden failure; release promotion requires
the missing reference/database environments, human publication approval, and a
fresh security/dependency review.

## P41 v2 authorization boundary

On 2026-12-15 the sequential P41.00–P41.39 track was authorized to address
architecture, performance, compatibility, quality and distribution gaps. This
does not supersede this NO-GO, approve publication, or authorize tags, pushes,
releases, production execution, or P42+.

## Prompt 7 update — local technical gates (2026-12-24)

- Locked restore and Release build passed with 0 warnings/errors.
- Full configured tests produced 380 passed, 45 failed, 0 skipped, 425 total;
  failures require fixed dbt/MiniJinja references or PostgreSQL test connection.
- NuGet vulnerability audit returned exit 0 with 0 advisory entries across 28
  projects.
- Current CycloneDX JSON SBOM contains 65 components, all with license metadata;
  SHA-256: `3BA366C60C3AE5A1171E211AB392B98710723742BBC1B01976D73D17AB2C94FE`.
- Existing rollback reports `rollback_ok=true` with equal before/after hashes;
  Apache-2.0 `LICENSE`, `NOTICE`, `THIRD-PARTY-NOTICES.md` and the license
  inventory are present.

The workspace currently has 29 NuGet lockfiles while the older P41.36 document
states 30; this is an audit finding, not an approval. External attestation and
human legal/brand review remain pending. The decision remains **NO-GO for public
release**.
