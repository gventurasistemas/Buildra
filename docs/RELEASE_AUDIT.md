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

The lockfile count has been reconciled as 29 NuGet `packages.lock.json` files
plus one npm `package-lock.json`; these are different ecosystems, not a missing
NuGet lockfile. External attestation and human legal/brand review remain
pending. The decision remains **NO-GO for public release**.

## Prompt 7 update — package dry-run and clean install (2026-12-24)

Without publication, `dotnet pack` produced exactly one CLI package:
`DataBuildra.Cli.0.1.0-alpha.1.nupkg`, 132.270.472 bytes,
SHA-256 `419BBD80425CE54E39C49C2807674297C385E54F6214DC373E197F97F829FED0`.
The existing install smoke passed in an empty local NuGet cache on Windows:
install, `version`, `help`, compile of `examples/sales` (3 models), target
directory check and uninstall. The evidence is
`output/prompt-7-pack/install-evidence-2/result.json` and its digest matches
`output/prompt-7-pack/SHA256.json`.

This does not replace the remote Linux/Windows gate, Docker smoke, OIDC
provenance verification or missing differential/database prerequisites. Public
release remains **NO-GO**.

## Prompt 7 update — remote gate and provenance (2026-12-24)

The [P41 release gate run 51595373825](https://github.com/gventurasistemas/Buildra/actions/runs/51595373825)
passed on commit `f0bb0a4fbfc7c94041f4f06c543638721b7d45d4`: build/test,
clean install on Ubuntu and Windows, Docker smoke, and provenance verification.
The five TRX files totalled 425/425 passed and zero skipped. The remote package
digest was `D74F68143B457F6219BF6062060905FE6887BBEE08CCC7ADF969F9672348B506`,
matching both clean-install evidence files.

The preserved artifacts have GitHub digests recorded in
`docs/specs/prompt-7-technical-release-audit.md`; `verification.json` confirms
the OIDC/SLSA attestation for the exact repository, workflow and commit. This
closes the technical Prompt 7 gate in the executed scope, but it does not prove
global parity and does not replace human legal/brand approval. Public release
remains **NO-GO**.

## Prompt 8 update — final candidate decision (2026-12-24)

The exact candidate commit `9d8b40e` was rechecked by [run
51596646345](https://github.com/gventurasistemas/Buildra/actions/runs/51596646345).
Build/test, Ubuntu and Windows clean install, Docker smoke and OIDC/SLSA
provenance all passed; the five TRX files contained 425 passed and zero skipped.
The remote package digest was
`B594A69716365DB5EBDF2FE69A408C369ECAE26E3C1396DB40A91F19421302CF`, matching
both installation records.

Final decisions are intentionally separate: historical **GO technical P41.39**
is preserved; **NO-GO for global parity** remains because the 39-row canonical
matrix is limited to its exact fixtures and retains one `not-tested` release
gate, one unsupported contract, one native-only contract and one historical
failed run; and **NO-GO for public release** remains because legal/brand human
approval is missing and publication, tags and releases are not authorized. No
publication was performed.
