# License inventory — P04 baseline

Updated: 09/12/2026. This is a technical inventory, not legal advice or a completed release audit. It covers project files, direct NuGet dependencies resolved for the starter, and the inspected external reference. Transitive dependencies, native runtime components, test images, generated assets and future npm packages require their own review before release.

## Project-owned files

| Item | Declared license / status | Evidence |
|---|---|---|
| DataBuildra source and documentation | Intended Apache-2.0 | Root `LICENSE` contains Apache License 2.0 text; `Directory.Build.props` declares `PackageLicenseExpression` as `Apache-2.0`. |
| NOTICE | Attribution/disclaimer file, not a license grant | Root `NOTICE`; states independent status and absence of bundled upstream dbt source. |
| External dbt reference | Apache-2.0 observed | [P01 inventory](../rea/P01-inventory.md), `../dbt-main/LICENSE`; reference is not bundled or copied. |

No author/copyright owner was invented in the Apache appendix. A release must add accurate notices only after human legal/provenance review.

## Direct NuGet dependencies

Metadata was read from the locally restored `.nuspec` for the exact central versions.

| Package | Version | License expression observed | Evidence path |
|---|---:|---|---|
| YamlDotNet | 18.1.0 | MIT | `~/.nuget/packages/yamldotnet/18.1.0/yamldotnet.nuspec` |
| Microsoft.Data.SqlClient | 7.1.2 | MIT | `~/.nuget/packages/microsoft.data.sqlclient/7.1.2/microsoft.data.sqlclient.nuspec` |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT | `~/.nuget/packages/microsoft.net.test.sdk/17.14.1/microsoft.net.test.sdk.nuspec` |
| xunit | 2.9.3 | Apache-2.0 | `~/.nuget/packages/xunit/2.9.3/xunit.nuspec` |
| xunit.runner.visualstudio | 3.1.1 | Apache-2.0 | `~/.nuget/packages/xunit.runner.visualstudio/3.1.1/xunit.runner.visualstudio.nuspec` |

## Outstanding review

- Generate an SBOM and inventory every resolved transitive package and native asset before distribution.
- Review license expressions, notices, vulnerabilities and compatibility for future packages/adapters/frontend dependencies at introduction time.
- Preserve applicable notices when distributing packages or binaries; do not assume a package's declared expression resolves all obligations.
- Human legal review is required before public release or a material dependency/license change.
