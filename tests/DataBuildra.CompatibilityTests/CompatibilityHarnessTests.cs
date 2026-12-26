using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Compiler;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.CompatibilityTests;

public sealed class CompatibilityHarnessTests
{
    [Fact]
    public void ComparatorAcceptsEquivalentNormalizedResults()
    {
        var reference = Snapshot("SELECT id\r\nFROM orders", [Row(("id", 1)), Row(("id", 1))], null);
        var candidate = Snapshot("SELECT id\nFROM orders", [Row(("id", 1)), Row(("id", 1))], null);

        var report = CompatibilityComparer.Compare(reference, candidate);

        Assert.True(report.Equivalent);
        Assert.Empty(report.Differences);
    }

    [Fact]
    public void ComparatorReportsDeliberateSqlSchemaRowAndErrorDivergences()
    {
        var reference = Snapshot("SELECT id FROM orders", [Row(("id", 1)), Row(("id", null))], "missing relation");
        var candidate = new CompatibilitySnapshot("simple", "SELECT name FROM orders", [new CompatibilityColumn("id", "text", true)], [Row(("id", 1))], null);

        var report = CompatibilityComparer.Compare(reference, candidate);

        Assert.False(report.Equivalent);
        Assert.Equal(["error", "rows", "schema", "sql"], report.Differences.Select(difference => difference.Area).Order());
    }

    [Fact]
    public void ComparatorNormalizesOnlyWhitespaceAndUtcInstants()
    {
        var reference = Snapshot("select id\r\n", [Row(("at", (object?)new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero)))], null);
        var candidate = Snapshot("select id\n\n", [Row(("at", (object?)new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.FromHours(-3))))], null);

        var report = CompatibilityComparer.Compare(reference, candidate);

        Assert.True(report.Equivalent, report.ToJson());
    }

    [Fact]
    public void IsolatedCatalogMustBeExplicitAndUnrelatedQualifierStillFails()
    {
        var normalized = CompatibilityNormalizer.RemoveIsolatedDuckDbCatalog("select * from \"reference\".\"main\".orders", "C:/tmp/reference.duckdb");
        Assert.Equal("select * from \"main\".orders", normalized);

        var report = CompatibilityComparer.Compare(Snapshot("select * from \"other\".orders", [Row(("id", 1))], null), Snapshot("select * from orders", [Row(("id", 1))], null));
        Assert.False(report.Equivalent);
        Assert.Contains(report.Differences, difference => difference.Area == "sql");
    }

    [Fact]
    public void DifferentialHarnessFailsForExitCodeDagAndArtifactDifferences()
    {
        var reference = Execution(Snapshot("select id", [Row(("id", 1))], null), [new DifferentialCommandEvidence("run", 0, "ok", "")], ["child->parent"], ["manifest.json"]);
        var candidate = Execution(Snapshot("select id", [Row(("id", 1))], null), [new DifferentialCommandEvidence("run", 2, "", "failed")], ["child->other"], ["run_results.json"]);

        var report = DifferentialHarness.Compare(reference, candidate);

        Assert.Equal(DifferentialResultStatus.Failed, report.Status);
        Assert.Equal(["artifacts", "dag", "exit-code"], report.Differences.Select(difference => difference.Area).Order());
        Assert.Contains("failed", candidate.Commands.Single().StandardError, StringComparison.Ordinal);
    }

    [Fact]
    public void DifferentialHarnessNeverPassesWithMissingArtifacts()
    {
        var snapshot = Snapshot("select id", [Row(("id", 1))], null);
        var execution = Execution(snapshot, [new DifferentialCommandEvidence("run", 0, "ok", "")], [], []);

        var report = DifferentialHarness.Compare(execution, execution);

        Assert.Equal(DifferentialResultStatus.Failed, report.Status);
        Assert.Contains(report.Differences, difference => difference.Area == "artifacts");
    }

    [Fact]
    public void DifferentialHarnessNeverPassesWithMissingCommandEvidence()
    {
        var snapshot = Snapshot("select id", [Row(("id", 1))], null);
        var reference = Execution(snapshot, [], [], ["manifest.json"]);
        var candidate = Execution(snapshot, [new DifferentialCommandEvidence("run", 0, "ok", "")], [], ["manifest.json"]);

        var report = DifferentialHarness.Compare(reference, candidate);

        Assert.Equal(DifferentialResultStatus.Failed, report.Status);
        Assert.Contains(report.Differences, difference => difference.Area == "commands");
    }

    [Fact]
    public void DifferentialHarnessReportsNotTestedInsteadOfPassingWithoutReference()
    {
        var report = DifferentialHarness.NotTested("reference-required", "Fixed dbt executable is unavailable.");

        Assert.Equal(DifferentialResultStatus.NotTested, report.Status);
        Assert.False(string.IsNullOrWhiteSpace(report.Limitation));
        Assert.Empty(report.Differences);
    }

    [Fact]
    public async Task ReferenceRunnerNeverFabricatesAnUnavailableReferenceResult()
    {
        var runner = new ReferenceRunner(null);

        await Assert.ThrowsAsync<ReferenceUnavailableException>(() => runner.RunAsync("fixtures/simple_model", CancellationToken.None));
        Assert.False(runner.IsAvailable);
        Assert.Contains("fixtures/simple_model", CompatibilityFixtures.Identified);
    }

    [Fact]
    public async Task ReferenceRunnerHonorsCancellationBeforeStartingAJob()
    {
        var runner = new ReferenceRunner(null);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.RunWithEvidenceAsync("fixtures/simple_model", cancellation.Token));
    }

    [Fact]
    public async Task ReferenceRunnerRejectsAnEmptyFixtureOperationally()
    {
        var options = ReferenceRunnerOptions.FromEnvironment();
        if (options is null)
            return;
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-empty-reference-{Guid.NewGuid():N}");
        Directory.CreateDirectory(fixture);
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => new ReferenceRunner(options).RunWithEvidenceAsync(fixture, CancellationToken.None));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ReferenceRunnerHonorsCancellationDuringExecution()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return;

        var root = Path.Combine(Path.GetTempPath(), $"databuildra-cancel-reference-{Guid.NewGuid():N}");
        var fixture = Path.Combine(root, "fixture");
        var executable = Path.Combine(root, "slow-reference.sh");
        Directory.CreateDirectory(fixture);
        await File.WriteAllTextAsync(executable, "#!/bin/sh\nsleep 30\n");
        File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        try
        {
            var runner = new ReferenceRunner(new ReferenceRunnerOptions(executable, fixture, Path.Combine(root, "reference.duckdb")));
            using var cancellation = new CancellationTokenSource();
            var running = runner.RunWithEvidenceAsync(fixture, cancellation.Token);
            await Task.Delay(250);
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task ConfiguredReferenceRunnerPerformsRealSqlSchemaAndDataComparison()
    {
        var options = RequireReferenceOptions();

        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-reference-runner-{Guid.NewGuid():N}");
        var database = Path.Combine(fixture, "reference.duckdb");
            Directory.CreateDirectory(Path.Combine(fixture, "models"));
            Directory.CreateDirectory(Path.Combine(fixture, "macros"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: reference_runner\nprofile: reference_runner\nmodel-paths: [models]\nmodels:\n  reference_runner:\n    +materialized: table\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"reference_runner:\n  target: dev\n  outputs:\n    dev: {{ type: duckdb, path: '{database.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "simple_model.sql"), "select 1 as id, 'reference' as name\n");
            var runnerOptions = new ReferenceRunnerOptions(options.ExecutablePath, fixture, database, "dev");
            var execution = await new ReferenceRunner(runnerOptions).RunWithEvidenceAsync(fixture, CancellationToken.None);
            var reference = execution.Snapshot;
            var sql = ModelCompiler.Compile(new Project("candidate", ".", "duckdb", [new Model("simple_model", "models/simple_model.sql", new Relation("main", "simple_model"), Materialization.Table, "select 1 as id, 'reference' as name", [], null)], new Dictionary<string, Relation>(), new Dictionary<string, SourceDefinition>())).Single().Sql;
            var candidateData = await ReferenceRunner.ReadDuckDbAsync(database, sql, CancellationToken.None);
            var candidate = new CompatibilitySnapshot(reference.Scenario, sql, candidateData.Schema, candidateData.Rows, null);

            var report = CompatibilityComparer.Compare(reference, candidate);

            Assert.True(report.Equivalent, report.ToJson());
            Assert.Equal(2, reference.Schema.Length);
            Assert.Single(reference.Rows);
            Assert.Equal(["build", "compile", "parse", "run", "test"], execution.Commands.Select(command => command.Command).Order());
            Assert.All(execution.Commands, command => Assert.Equal(0, command.ExitCode));
            Assert.Contains("manifest.json", execution.Artifacts.Keys);
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesDataBuildraCliForFilterSemanticsAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p403-filters-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p403_filter_semantics\nprofile: p403_filter_semantics\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p403_filter_semantics:\n  target: native\n  outputs:\n    reference: {{ type: duckdb, path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n    native: {{ type: duckdb, path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "filter_semantics.sql"), "select '{{ ' Hello ' | trim | lower | upper }}:{{ range(3) | join('-') }}' as filter_value\n");
            var inputHashes = await HashProjectInputsAsync(fixture);

            var referenceCommands = ImmutableArray.Create(
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "parse", "reference", "reference-target", CancellationToken.None),
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "compile", "reference", "reference-target", CancellationToken.None),
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target", CancellationToken.None));
            var nativeCommands = ImmutableArray.Create(
                await RunDataBuildraCliAsync("parse", "--project-dir", fixture, "--target", "native"),
                await RunDataBuildraCliAsync("compile", "--project-dir", fixture, "--target", "native"),
                await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--target", "native", "--apply"));

            var referenceSql = await File.ReadAllTextAsync(Path.Combine(fixture, "reference-target", "compiled", "p403_filter_semantics", "models", "filter_semantics.sql"));
            var nativeSql = await File.ReadAllTextAsync(Path.Combine(fixture, "target", "compiled", "filter_semantics.sql"));
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT filter_value FROM main.filter_semantics", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT filter_value FROM main.filter_semantics", CancellationToken.None);
            var report = CompatibilityComparer.Compare(
                new CompatibilitySnapshot("p403-filter-semantics", NormalizeIsolatedDuckDbCatalog(referenceSql, referenceDatabase), reference.Schema, reference.Rows, null),
                new CompatibilitySnapshot("p403-filter-semantics", nativeSql, candidate.Schema, candidate.Rows, null));

            Assert.True(report.Equivalent, report.ToJson());
            Assert.All(referenceCommands.Concat(nativeCommands), command => Assert.Equal(0, command.ExitCode));
            Assert.Equal(inputHashes, await HashProjectInputsAsync(fixture));
            Assert.NotEmpty(await HashArtifactsAsync(Path.Combine(fixture, "reference-target")));
            Assert.NotEmpty(await HashArtifactsAsync(Path.Combine(fixture, "target")));
        }
        finally
        {
            if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
        }
    }

    [Fact]
    public async Task InlineConfigStatementIsRejectedByBothEnginesAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p404-inline-config-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p404_inline_config\nprofile: p404_inline_config\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p404_inline_config:\n  target: native\n  outputs:\n    reference: {{ type: duckdb, path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n    native: {{ type: duckdb, path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "inline_config.sql"), "{% config(materialized='table') %}\nselect 1 as id\n");

            var reference = await RunDbtExitWithTargetAsync(options.ExecutablePath, fixture, "compile", "reference", "reference-target", CancellationToken.None);
            Assert.NotEqual(0, reference.ExitCode);

            var candidate = await RunDataBuildraExitAsync("compile", "--project-dir", fixture, "--target", "native");
            Assert.NotEqual(0, candidate.ExitCode);
            Assert.Contains("config", candidate.StandardError + candidate.StandardOutput, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
        }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceAndDataBuildraReportComparableMissingRelationDiagnosticsAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p405-diagnostics-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p405_diagnostics\nprofile: p405_diagnostics\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p405_diagnostics:\n  target: native\n  outputs:\n    reference: {{ type: duckdb, path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n    native: {{ type: duckdb, path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "missing_relation.sql"), "select * from p405_relation_that_does_not_exist\n");

            var reference = await RunDbtExitWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target", CancellationToken.None);
            var candidate = await RunDataBuildraExitAsync("run", "--project-dir", fixture, "--target", "native", "--apply");
            var referenceDiagnostic = $"{reference.StandardOutput}\n{reference.StandardError}".Trim();
            var candidateDiagnostic = $"{candidate.StandardOutput}\n{candidate.StandardError}".Trim();

            Assert.NotEqual(0, reference.ExitCode);
            Assert.NotEqual(0, candidate.ExitCode);
            Assert.False(string.IsNullOrWhiteSpace(referenceDiagnostic));
            Assert.False(string.IsNullOrWhiteSpace(candidateDiagnostic));
            Assert.True(HasMissingRelationDiagnostic(referenceDiagnostic));
            Assert.True(HasMissingRelationDiagnostic(candidateDiagnostic));
        }
        finally
        {
            if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
        }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDuckDbEphemeralConsumerAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p507-ephemeral-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p507_ephemeral\nprofile: p507_ephemeral\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p507_ephemeral:\n  target: native\n  outputs:\n    reference: {{ type: duckdb, path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n    native: {{ type: duckdb, path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: analytics, threads: 1 }}\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "base.sql"), "{{ config(materialized='ephemeral') }}\nselect 1 as id union all select 2 as id\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "consumer.sql"), "{{ config(materialized='table') }}\nselect id from {{ ref('base') }} order by id\n");

            var reference = await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target", CancellationToken.None);
            var candidate = await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--target", "native", "--apply");
            var referenceSnapshot = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id FROM main.consumer ORDER BY id", CancellationToken.None);
            var candidateSnapshot = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id FROM analytics.consumer ORDER BY id", CancellationToken.None);
            var report = CompatibilityComparer.Compare(
                new CompatibilitySnapshot("p507-ephemeral-consumer", "select id from base order by id", referenceSnapshot.Schema, referenceSnapshot.Rows, null),
                new CompatibilitySnapshot("p507-ephemeral-consumer", "select id from base order by id", candidateSnapshot.Schema, candidateSnapshot.Rows, null));

            Assert.True(report.Equivalent, report.ToJson());
            Assert.Equal(0, reference.ExitCode);
            Assert.Equal(0, candidate.ExitCode);
            Assert.Empty((await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT table_name FROM information_schema.tables WHERE table_schema = 'main' AND table_name = 'base'", CancellationToken.None)).Rows);
            Assert.Empty((await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT table_name FROM information_schema.tables WHERE table_schema = 'analytics' AND table_name = 'base'", CancellationToken.None)).Rows);
            Assert.NotEmpty(await HashArtifactsAsync(Path.Combine(fixture, "reference-target")));
            Assert.NotEmpty(await HashArtifactsAsync(Path.Combine(fixture, "target")));
        }
        finally
        {
            if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
        }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDuckDbTimestampTombstoneAndErrorAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p603-snapshot-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "snapshots"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p603_snapshot\nprofile: p603_snapshot\nsnapshot-paths: [snapshots]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p603_snapshot:\n  target: dev\n  outputs:\n    dev: {{ type: duckdb, path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n");
            var snapshot = Path.Combine(fixture, "snapshots", "history.sql");
            await File.WriteAllTextAsync(snapshot, "{% snapshot history %}\n{{ config(unique_key='id', strategy='timestamp', updated_at='updated_at', target_schema='snap', hard_deletes='new_record') }}\nselect id, updated_at from raw_orders\n{% endsnapshot %}\n");

            await CreateSnapshotSourceAsync(referenceDatabase, "2026-12-24 10:00:00+00", includeSecond: true);
            await CreateSnapshotSourceAsync(nativeDatabase, "2026-12-24 10:00:00+00", includeSecond: true);
            var firstReference = await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "snapshot", "dev", "reference-target-1", CancellationToken.None);
            var nativeAdapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            await nativeAdapter.ApplySnapshotAsync("snap", "history", "SELECT id, updated_at FROM raw_orders", "id", "updated_at", SnapshotDeletePolicy.Tombstone, CancellationToken.None, SnapshotStrategy.Timestamp);

            await ReplaceSnapshotSourceAsync(referenceDatabase, "2026-12-24 11:00:00+00");
            await ReplaceSnapshotSourceAsync(nativeDatabase, "2026-12-24 11:00:00+00");
            var secondReference = await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "snapshot", "dev", "reference-target-2", CancellationToken.None);
            await nativeAdapter.ApplySnapshotAsync("snap", "history", "SELECT id, updated_at FROM raw_orders", "id", "updated_at", SnapshotDeletePolicy.Tombstone, CancellationToken.None, SnapshotStrategy.Timestamp);

            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id, updated_at, dbt_valid_to IS NULL AS active, CAST(dbt_is_deleted AS BOOLEAN) AS deleted FROM snap.history ORDER BY id, updated_at, active DESC", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id, updated_at, valid_to_utc IS NULL AS active, is_deleted AS deleted FROM snap.history ORDER BY id, updated_at, active DESC", CancellationToken.None);
            var report = CompatibilityComparer.Compare(new CompatibilitySnapshot("p603-timestamp-tombstone", "snapshot history", reference.Schema, reference.Rows, null), new CompatibilitySnapshot("p603-timestamp-tombstone", "snapshot history", candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, $"{report.ToJson()} reference_schema={JsonSerializer.Serialize(reference.Schema)} candidate_schema={JsonSerializer.Serialize(candidate.Schema)} reference_rows={JsonSerializer.Serialize(reference.Rows)} candidate_rows={JsonSerializer.Serialize(candidate.Rows)}");
            Assert.All(new[] { firstReference, secondReference }, command => Assert.Equal(0, command.ExitCode));

            await File.WriteAllTextAsync(snapshot, "{% snapshot history %}\n{{ config(unique_key='id', strategy='timestamp', updated_at='missing_column', target_schema='snap', hard_deletes='new_record') }}\nselect id, updated_at from raw_orders\n{% endsnapshot %}\n");
            var referenceFailure = await RunDbtExitWithTargetAsync(options.ExecutablePath, fixture, "snapshot", "dev", "reference-target-error", CancellationToken.None);
            await Assert.ThrowsAnyAsync<Exception>(() => nativeAdapter.ApplySnapshotAsync("snap", "history", "SELECT id, missing_column FROM raw_orders", "id", "missing_column", SnapshotDeletePolicy.Tombstone, CancellationToken.None, SnapshotStrategy.Timestamp));
            Assert.NotEqual(0, referenceFailure.ExitCode);
            Assert.False(string.IsNullOrWhiteSpace($"{referenceFailure.StandardOutput}\n{referenceFailure.StandardError}".Trim()));
        }
        finally
        {
            if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
        }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDuckDbFreshnessStatusesAndNullAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p605-freshness-{Guid.NewGuid():N}");
        var referenceProject = Path.Combine(fixture, "reference");
        var candidateProject = Path.Combine(fixture, "candidate");
        var referenceDatabase = Path.Combine(referenceProject, "reference.duckdb");
        var candidateDatabase = Path.Combine(candidateProject, "candidate.duckdb");
        const string connectionVariable = "DATABUILDRA_P605_DUCKDB";
        Directory.CreateDirectory(Path.Combine(referenceProject, "models"));
        Directory.CreateDirectory(Path.Combine(candidateProject, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(referenceProject, "dbt_project.yml"), "name: p605_reference\nprofile: p605_reference\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(referenceProject, "profiles.yml"), $"p605_reference:\n  target: dev\n  outputs:\n    dev: {{ type: duckdb, path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n");
            await File.WriteAllTextAsync(Path.Combine(referenceProject, "models", "placeholder.sql"), "select 1 as id\n");
            await File.WriteAllTextAsync(Path.Combine(referenceProject, "models", "schema.yml"), "version: 2\nsources:\n  - name: raw\n    schema: raw\n    config:\n      freshness:\n        warn_after: {count: 60, period: minute}\n        error_after: {count: 120, period: minute}\n      loaded_at_field: loaded_at\n    tables:\n      - name: orders\n");
            await File.WriteAllTextAsync(Path.Combine(candidateProject, "databuildra.yml"), "name: p605_candidate\nconfig_version: 1\nprofile: warehouse\nsources:\n  raw:\n    schema: raw\n    tables: { orders: orders }\n    freshness:\n      orders: { loaded_at: loaded_at, warn_after_minutes: 60, error_after_minutes: 120 }\n");
            await File.WriteAllTextAsync(Path.Combine(candidateProject, "profiles.yml"), $"warehouse:\n  target: dev\n  outputs:\n    dev: {{ adapter: duckdb, connection_string_env: {connectionVariable}, schema: raw, timeout_seconds: 60 }}\n");
            await File.WriteAllTextAsync(Path.Combine(candidateProject, "models", "placeholder.sql"), "select 1 as id\n");

            await CreateFreshnessSourceAsync(referenceDatabase, DateTimeOffset.UtcNow.AddMinutes(-5));
            await CreateFreshnessSourceAsync(candidateDatabase, DateTimeOffset.UtcNow.AddMinutes(-5));
            Environment.SetEnvironmentVariable(connectionVariable, $"Data Source={candidateDatabase}");
            var freshReference = await RunDbtExitWithTargetAndArgsAsync(options.ExecutablePath, referenceProject, "dev", "reference-fresh", ["freshness", "--resource-type", "source"], CancellationToken.None);
            var freshCandidate = await RunDataBuildraExitAsync("freshness", "--project-dir", candidateProject, "--target", "dev", "--log-format", "json");
            Assert.Equal("pass", await ReadDbtFreshnessStatusAsync(Path.Combine(referenceProject, "reference-fresh")));
            Assert.True(freshReference.ExitCode == freshCandidate.ExitCode, $"dbt stdout={freshReference.StandardOutput} stderr={freshReference.StandardError}; candidate stdout={freshCandidate.StandardOutput} stderr={freshCandidate.StandardError}");
            Assert.Equal("Fresh", ReadNativeFreshnessStatus(freshCandidate));

            await ReplaceFreshnessSourceAsync(referenceDatabase, DateTimeOffset.UtcNow.AddMinutes(-90));
            await ReplaceFreshnessSourceAsync(candidateDatabase, DateTimeOffset.UtcNow.AddMinutes(-90));
            var warnReference = await RunDbtWithTargetAndArgsAsync(options.ExecutablePath, referenceProject, "dev", "reference-warn", ["freshness", "--resource-type", "source"], CancellationToken.None);
            var warnCandidate = await RunDataBuildraExitAsync("freshness", "--project-dir", candidateProject, "--target", "dev", "--log-format", "json");
            Assert.Equal(0, warnReference.ExitCode);
            Assert.Equal(0, warnCandidate.ExitCode);
            Assert.Equal("warn", await ReadDbtFreshnessStatusAsync(Path.Combine(referenceProject, "reference-warn")));
            Assert.Equal("Warn", ReadNativeFreshnessStatus(warnCandidate));

            await ReplaceFreshnessSourceAsync(referenceDatabase, null);
            await ReplaceFreshnessSourceAsync(candidateDatabase, null);
            var nullReference = await RunDbtExitWithTargetAndArgsAsync(options.ExecutablePath, referenceProject, "dev", "reference-null", ["freshness", "--resource-type", "source"], CancellationToken.None);
            var nullCandidate = await RunDataBuildraExitAsync("freshness", "--project-dir", candidateProject, "--target", "dev", "--log-format", "json");
            Assert.NotEqual(0, nullReference.ExitCode);
            Assert.NotEqual(0, nullCandidate.ExitCode);
            Assert.Equal("error", await ReadDbtFreshnessStatusAsync(Path.Combine(referenceProject, "reference-null")));
            Assert.Equal("Error", ReadNativeFreshnessStatus(nullCandidate));
        }
        finally
        {
            Environment.SetEnvironmentVariable(connectionVariable, null);
            if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
        }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDuckDbIncrementalDataAsync()
    {
        var options = RequireReferenceOptions();

        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2824-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        Directory.CreateDirectory(Path.Combine(fixture, "macros"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2824_reference\nprofile: p2824_reference\nmodel-paths: [\"models\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2824_reference:\n  target: native\n  outputs:\n    reference:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: main\n      threads: 1\n    native:\n      type: duckdb\n      path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: analytics\n      threads: 1\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "orders.sql"), "{{ config(materialized='incremental', unique_key='id', incremental_strategy='delete+insert') }}\n{% if is_incremental() %}\nselect 1 as id, 11 as amount union all select 2 as id, 20 as amount\n{% else %}\nselect 1 as id, 10 as amount\n{% endif %}\n");

            var referenceCommands = new[]
            {
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target-1", CancellationToken.None),
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target-2", CancellationToken.None)
            };
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id, amount FROM main.orders ORDER BY id", CancellationToken.None);

            var nativeCommands = new[]
            {
                await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply"),
                await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply")
            };
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id, amount FROM analytics.orders ORDER BY id", CancellationToken.None);

            var report = CompatibilityComparer.Compare(
                new CompatibilitySnapshot("incremental", "incremental-delete-insert", reference.Schema, reference.Rows, null),
                new CompatibilitySnapshot("incremental", "incremental-delete-insert", candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, $"{report.ToJson()} reference={System.Text.Json.JsonSerializer.Serialize(reference.Schema)} candidate={System.Text.Json.JsonSerializer.Serialize(candidate.Schema)}");
            Assert.All(referenceCommands.Concat(nativeCommands), command => Assert.Equal(0, command.ExitCode));
            Assert.Equal(referenceCommands.Select(command => command.Command), nativeCommands.Select(command => command.Command));
        }
        finally
        {
            if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
        }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDuckDbTableAndViewDataAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p5-table-view-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p5_table_view\nprofile: p5_table_view\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p5_table_view:\n  target: native\n  outputs:\n    reference:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: main\n      threads: 1\n    native:\n      type: duckdb\n      path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: analytics\n      threads: 1\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "orders_table.sql"), "{{ config(materialized='table') }}\nselect 1 as id, 10 as amount union all select 2 as id, 20 as amount\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "orders_view.sql"), "{{ config(materialized='view') }}\nselect 1 as id, 10 as amount union all select 2 as id, 20 as amount\n");

            var referenceCommand = await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target", CancellationToken.None);
            var nativeCommand = await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply");
            foreach (var model in new[] { "orders_table", "orders_view" })
            {
                var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, $"SELECT id, amount FROM main.{model} ORDER BY id", CancellationToken.None);
                var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, $"SELECT id, amount FROM analytics.{model} ORDER BY id", CancellationToken.None);
                var report = CompatibilityComparer.Compare(
                    new CompatibilitySnapshot($"table-view-{model}", "select id, amount from orders", reference.Schema, reference.Rows, null),
                    new CompatibilitySnapshot($"table-view-{model}", "select id, amount from orders", candidate.Schema, candidate.Rows, null));
                Assert.True(report.Equivalent, $"{model}: {report.ToJson()}");
            }

            Assert.Equal(0, referenceCommand.ExitCode);
            Assert.Equal(0, nativeCommand.ExitCode);
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDuckDbFullRefreshDataAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p5-full-refresh-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p5_full_refresh\nprofile: p5_full_refresh\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p5_full_refresh:\n  target: native\n  outputs:\n    reference:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: main\n      threads: 1\n    native:\n      type: duckdb\n      path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: analytics\n      threads: 1\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "orders.sql"), "{{ config(materialized='table') }}\nselect 1 as id, 10 as amount\n");

            var referenceCommand = await RunDbtWithTargetAndArgsAsync(options.ExecutablePath, fixture, "reference", "reference-target", ["run", "--full-refresh"], CancellationToken.None);
            var nativeCommand = await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply", "--full-refresh");
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id, amount FROM main.orders ORDER BY id", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id, amount FROM analytics.orders ORDER BY id", CancellationToken.None);
            var report = CompatibilityComparer.Compare(
                new CompatibilitySnapshot("full-refresh", "select id, amount from orders", reference.Schema, reference.Rows, null),
                new CompatibilitySnapshot("full-refresh", "select id, amount from orders", candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, report.ToJson());
            Assert.Equal(0, referenceCommand.ExitCode);
            Assert.Equal(0, nativeCommand.ExitCode);
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDuckDbAppendDataAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p5-append-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p5_append\nprofile: p5_append\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p5_append:\n  target: native\n  outputs:\n    reference:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: main\n      threads: 1\n    native:\n      type: duckdb\n      path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: analytics\n      threads: 1\n");
            var model = Path.Combine(fixture, "models", "orders.sql");
            await File.WriteAllTextAsync(model, "{{ config(materialized='incremental', incremental_strategy='append') }}\n{% if is_incremental() %}select 2 as id, 20 as amount{% else %}select 1 as id, 10 as amount{% endif %}\n");

            var referenceCommands = new[]
            {
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target-1", CancellationToken.None),
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target-2", CancellationToken.None)
            };
            var nativeCommands = new[]
            {
                await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply"),
                await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply")
            };
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id, amount FROM main.orders ORDER BY id", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id, amount FROM analytics.orders ORDER BY id", CancellationToken.None);
            var report = CompatibilityComparer.Compare(
                new CompatibilitySnapshot("append", "incremental-append", reference.Schema, reference.Rows, null),
                new CompatibilitySnapshot("append", "incremental-append", candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, report.ToJson());
            Assert.All(referenceCommands.Concat(nativeCommands), command => Assert.Equal(0, command.ExitCode));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDuckDbUpsertMergeDataAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p5-upsert-merge-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p5_upsert_merge\nprofile: p5_upsert_merge\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p5_upsert_merge:\n  target: native\n  outputs:\n    reference:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: main\n      threads: 1\n    native:\n      type: duckdb\n      path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: analytics\n      threads: 1\n");
            var model = Path.Combine(fixture, "models", "orders.sql");
            await File.WriteAllTextAsync(model, "{{ config(materialized='incremental', unique_key='id', incremental_strategy='merge') }}\n{% if is_incremental() %}select 1 as id, 11 as amount union all select 2 as id, 20 as amount{% else %}select 1 as id, 10 as amount{% endif %}\n");
            var referenceCommands = new[]
            {
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target-1", CancellationToken.None),
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target-2", CancellationToken.None)
            };
            await File.WriteAllTextAsync(model, "{{ config(materialized='incremental', unique_key='id', incremental_strategy='upsert') }}\n{% if is_incremental() %}select 1 as id, 11 as amount union all select 2 as id, 20 as amount{% else %}select 1 as id, 10 as amount{% endif %}\n");
            var nativeCommands = new[]
            {
                await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply"),
                await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply")
            };
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id, amount FROM main.orders ORDER BY id", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id, amount FROM analytics.orders ORDER BY id", CancellationToken.None);
            var report = CompatibilityComparer.Compare(
                new CompatibilitySnapshot("upsert-merge", "incremental-upsert-merge-observable", reference.Schema, reference.Rows, null),
                new CompatibilitySnapshot("upsert-merge", "incremental-upsert-merge-observable", candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, report.ToJson());
            Assert.All(referenceCommands.Concat(nativeCommands), command => Assert.Equal(0, command.ExitCode));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDuckDbRollbackAfterFailureAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p5-rollback-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p5_rollback\nprofile: p5_rollback\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p5_rollback:\n  target: native\n  outputs:\n    reference:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: main\n      threads: 1\n    native:\n      type: duckdb\n      path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      schema: analytics\n      threads: 1\n");
            var project = Path.Combine(fixture, "models", "orders.sql");
            await File.WriteAllTextAsync(project, "{{ config(materialized='table') }}\nselect 1 as id, 10 as amount\n");
            await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target-initial", CancellationToken.None);
            await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply");
            await File.WriteAllTextAsync(project, "{{ config(materialized='table') }}\nselect * from relation_that_does_not_exist\n");
            var referenceFailure = await RunDbtExitWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target-failure", CancellationToken.None);
            var nativeFailure = await RunDataBuildraExitAsync("run", "--project-dir", fixture, "--apply");
            Assert.NotEqual(0, referenceFailure.ExitCode);
            Assert.NotEqual(0, nativeFailure.ExitCode);
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id, amount FROM main.orders ORDER BY id", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id, amount FROM analytics.orders ORDER BY id", CancellationToken.None);
            var report = CompatibilityComparer.Compare(
                new CompatibilitySnapshot("rollback", "table-after-failed-run", reference.Schema, reference.Rows, null),
                new CompatibilitySnapshot("rollback", "table-after-failed-run", candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, report.ToJson());
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDagConfigurationAndDataAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_reference\nprofile: p2829_reference\nmodel-paths: [\"models\"]\nmodels:\n  p2829_reference:\n    +materialized: table\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_reference:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "base.sql"), "select 1 as id union all select 1 as id\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "child.sql"), "select id, count(*) as copies from {{ ref('base') }} group by id\n");

            await RunDbtAsync(options.ExecutablePath, fixture, "build", CancellationToken.None);
            using var manifest = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(fixture, "target", "manifest.json")));
            var dbtNodes = manifest.RootElement.GetProperty("nodes").EnumerateObject().Where(node => node.Name.StartsWith("model.p2829_reference.", StringComparison.Ordinal)).ToDictionary(node => node.Value.GetProperty("name").GetString()!, node => node.Value, StringComparer.Ordinal);
            Assert.Equal(["base", "child"], dbtNodes.Keys.Order());
            Assert.Contains("model.p2829_reference.base", dbtNodes["child"].GetProperty("depends_on").GetProperty("nodes").EnumerateArray().Select(value => value.GetString()));
            Assert.Equal("table", dbtNodes["child"].GetProperty("config").GetProperty("materialized").GetString());

            var baseModel = new Model("base", "models/base.sql", new Relation("analytics", "base"), Materialization.Table, "select 1 as id union all select 1 as id", []);
            var childModel = new Model("child", "models/child.sql", new Relation("analytics", "child"), Materialization.Table, "select id, count(*) as copies from {{ ref('base') }} group by id", []);
            var nativePlan = ModelCompiler.Compile(new Project("p2829_reference", ".", "duckdb", [baseModel, childModel], new Dictionary<string, Relation>()), adapterName: "duckdb");
            Assert.Equal(["base"], nativePlan.Single(model => model.Model.Name == "child").Dependencies);
            Assert.All(nativePlan, model => Assert.Equal(Materialization.Table, model.Model.Materialization));
            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            foreach (var model in nativePlan) await adapter.MaterializeAsync(model, CancellationToken.None);
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id, copies FROM main.child", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id, copies FROM analytics.child", CancellationToken.None);
            var report = CompatibilityComparer.Compare(new CompatibilitySnapshot("dag-config-data", "select id, count(*) as copies from base group by id", reference.Schema, reference.Rows, null), new CompatibilitySnapshot("dag-config-data", "select id, count(*) as copies from base group by id", candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, report.ToJson());
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeSeedSchemaAndRowsAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-seed-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "seeds"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_seed\nprofile: p2829_seed\nseed-paths: [\"seeds\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_seed:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            var csv = Path.Combine(fixture, "seeds", "orders.csv");
            await File.WriteAllTextAsync(csv, "id,active,amount\n1,true,10.5\n2,false,20.0\n");
            var inputHashes = await HashProjectInputsAsync(fixture);

            var referenceCommand = await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "seed", "dev", "reference-target", CancellationToken.None);
            var document = await SeedCsv.ReadAsync(fixture, csv, CancellationToken.None);
            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            await adapter.ReplaceSeedAsync(document, "analytics", CancellationToken.None);
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id, active, amount FROM main.orders ORDER BY id", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id, active, amount FROM analytics.orders ORDER BY id", CancellationToken.None);
            var report = CompatibilityComparer.Compare(new CompatibilitySnapshot("seed", "seed orders", reference.Schema, reference.Rows, null), new CompatibilitySnapshot("seed", "seed orders", candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, $"{report.ToJson()} reference={System.Text.Json.JsonSerializer.Serialize(reference.Schema)} candidate={System.Text.Json.JsonSerializer.Serialize(candidate.Schema)}");
            Assert.Equal(0, referenceCommand.ExitCode);
            Assert.Equal(inputHashes, await HashProjectInputsAsync(fixture));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeCheckSnapshotHistoryAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-snapshot-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "snapshots"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_snapshot\nprofile: p2829_snapshot\nsnapshot-paths: [\"snapshots\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_snapshot:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            var snapshot = Path.Combine(fixture, "snapshots", "history.sql");
            await File.WriteAllTextAsync(snapshot, "{% snapshot history %}\n{{ config(unique_key='id', strategy='check', check_cols=['checksum'], target_schema='snap') }}\nselect 1 as id, 'a' as checksum\n{% endsnapshot %}\n");
            var inputHashes = await HashProjectInputsAsync(fixture);
            var firstReferenceCommand = await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "snapshot", "dev", "reference-target-1", CancellationToken.None);
            await File.WriteAllTextAsync(snapshot, "{% snapshot history %}\n{{ config(unique_key='id', strategy='check', check_cols=['checksum'], target_schema='snap') }}\nselect 1 as id, 'b' as checksum\n{% endsnapshot %}\n");
            var secondReferenceCommand = await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "snapshot", "dev", "reference-target-2", CancellationToken.None);
            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            await adapter.ApplySnapshotAsync("snap", "history", "SELECT 1 AS id, 'a' AS checksum", "id", "checksum", SnapshotDeletePolicy.Ignore, CancellationToken.None);
            await adapter.ApplySnapshotAsync("snap", "history", "SELECT 1 AS id, 'b' AS checksum", "id", "checksum", SnapshotDeletePolicy.Ignore, CancellationToken.None);
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id, checksum, dbt_valid_to IS NULL AS active FROM snap.history ORDER BY checksum", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id, checksum, valid_to_utc IS NULL AS active FROM snap.history ORDER BY checksum", CancellationToken.None);
            var report = CompatibilityComparer.Compare(new CompatibilitySnapshot("snapshot-check", "snapshot history", reference.Schema, reference.Rows, null), new CompatibilitySnapshot("snapshot-check", "snapshot history", candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, report.ToJson());
            Assert.All(new[] { firstReferenceCommand, secondReferenceCommand }, command => Assert.Equal(0, command.ExitCode));
            Assert.Equal(inputHashes["dbt_project.yml"], (await HashProjectInputsAsync(fixture))["dbt_project.yml"]);
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeTestFailureAndRecoveryAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-test-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_test\nprofile: p2829_test\nmodel-paths: [\"models\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_test:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            var modelPath = Path.Combine(fixture, "models", "orders.sql");
            await File.WriteAllTextAsync(modelPath, "select cast(null as integer) as id\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "schema.yml"), "version: 2\nmodels:\n  - name: orders\n    columns:\n      - name: id\n        data_tests: [not_null]\n");
            Assert.NotEqual(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));

            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Table, "SELECT CAST(NULL AS INTEGER) AS id", []);
            await adapter.MaterializeAsync(new CompiledModel(model, model.Sql, []), CancellationToken.None);
            Assert.Equal(1, await adapter.CountFailuresAsync(model, new DataTest("id", "not_null"), CancellationToken.None));

            await File.WriteAllTextAsync(modelPath, "select 1 as id\n");
            Assert.Equal(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));
            var repaired = model with { Sql = "SELECT 1 AS id" };
            await adapter.MaterializeAsync(new CompiledModel(repaired, repaired.Sql, []), CancellationToken.None);
            Assert.Equal(0, await adapter.CountFailuresAsync(repaired, new DataTest("id", "not_null"), CancellationToken.None));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeUniqueFailureAndRecoveryAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-unique-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_unique\nprofile: p2829_unique\nmodel-paths: [\"models\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_unique:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            var modelPath = Path.Combine(fixture, "models", "orders.sql");
            await File.WriteAllTextAsync(modelPath, "select 1 as id union all select 1 as id\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "schema.yml"), "version: 2\nmodels:\n  - name: orders\n    columns:\n      - name: id\n        data_tests: [unique]\n");
            Assert.NotEqual(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));

            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Table, "SELECT 1 AS id UNION ALL SELECT 1 AS id", []);
            await adapter.MaterializeAsync(new CompiledModel(model, model.Sql, []), CancellationToken.None);
            Assert.Equal(2, await adapter.CountFailuresAsync(model, new DataTest("id", "unique"), CancellationToken.None));

            await File.WriteAllTextAsync(modelPath, "select 1 as id union all select 2 as id\n");
            Assert.Equal(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));
            var repaired = model with { Sql = "SELECT 1 AS id UNION ALL SELECT 2 AS id" };
            await adapter.MaterializeAsync(new CompiledModel(repaired, repaired.Sql, []), CancellationToken.None);
            Assert.Equal(0, await adapter.CountFailuresAsync(repaired, new DataTest("id", "unique"), CancellationToken.None));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeAcceptedValuesFailureAndRecoveryAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-accepted-values-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_accepted_values\nprofile: p2829_accepted_values\nmodel-paths: [\"models\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_accepted_values:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            var modelPath = Path.Combine(fixture, "models", "orders.sql");
            await File.WriteAllTextAsync(modelPath, "select 'ok' as state union all select 'bad' as state\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "schema.yml"), "version: 2\nmodels:\n  - name: orders\n    columns:\n      - name: state\n        data_tests:\n          - accepted_values:\n              arguments:\n                values: ['ok']\n");
            Assert.NotEqual(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));

            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Table, "SELECT 'ok' AS state UNION ALL SELECT 'bad' AS state", []);
            await adapter.MaterializeAsync(new CompiledModel(model, model.Sql, []), CancellationToken.None);
            Assert.Equal(1, await adapter.CountFailuresAsync(model, new DataTest("state", "accepted_values", AcceptedValues: ["ok"]), CancellationToken.None));

            await File.WriteAllTextAsync(modelPath, "select 'ok' as state union all select 'ok' as state\n");
            Assert.Equal(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));
            var repaired = model with { Sql = "SELECT 'ok' AS state UNION ALL SELECT 'ok' AS state" };
            await adapter.MaterializeAsync(new CompiledModel(repaired, repaired.Sql, []), CancellationToken.None);
            Assert.Equal(0, await adapter.CountFailuresAsync(repaired, new DataTest("state", "accepted_values", AcceptedValues: ["ok"]), CancellationToken.None));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeRelationshipsFailureAndRecoveryAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-relationships-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_relationships\nprofile: p2829_relationships\nmodel-paths: [\"models\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_relationships:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            var parentPath = Path.Combine(fixture, "models", "customers.sql");
            var childPath = Path.Combine(fixture, "models", "orders.sql");
            await File.WriteAllTextAsync(parentPath, "select 1 as id\n");
            await File.WriteAllTextAsync(childPath, "select 1 as customer_id union all select 2 as customer_id\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "schema.yml"), "version: 2\nmodels:\n  - name: orders\n    columns:\n      - name: customer_id\n        data_tests:\n          - relationships:\n              arguments:\n                to: ref('customers')\n                field: id\n");
            Assert.NotEqual(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));

            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            var parent = new Model("customers", "models/customers.sql", new Relation("main", "customers"), Materialization.Table, "SELECT 1 AS id", []);
            var child = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Table, "SELECT 1 AS customer_id UNION ALL SELECT 2 AS customer_id", []);
            await adapter.MaterializeAsync(new CompiledModel(parent, parent.Sql, []), CancellationToken.None);
            await adapter.MaterializeAsync(new CompiledModel(child, child.Sql, []), CancellationToken.None);
            var relationship = new DataTest("customer_id", "relationships", RelatedModel: "customers", RelatedColumn: "id");
            Assert.Equal(1, await adapter.CountFailuresAsync(child, relationship, CancellationToken.None));

            await File.WriteAllTextAsync(childPath, "select 1 as customer_id union all select 1 as customer_id\n");
            Assert.Equal(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));
            var repaired = child with { Sql = "SELECT 1 AS customer_id UNION ALL SELECT 1 AS customer_id" };
            await adapter.MaterializeAsync(new CompiledModel(repaired, repaired.Sql, []), CancellationToken.None);
            Assert.Equal(0, await adapter.CountFailuresAsync(repaired, relationship, CancellationToken.None));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeSingularFailureAndRecoveryAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-singular-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        Directory.CreateDirectory(Path.Combine(fixture, "tests"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_singular\nprofile: p2829_singular\nmodel-paths: [\"models\"]\ntest-paths: [\"tests\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_singular:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            var modelPath = Path.Combine(fixture, "models", "orders.sql");
            var testPath = Path.Combine(fixture, "tests", "orders_positive.sql");
            await File.WriteAllTextAsync(modelPath, "select 1 as id union all select -1 as id\n");
            await File.WriteAllTextAsync(testPath, "select * from {{ ref('orders') }} where id <= 0\n");
            Assert.NotEqual(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));

            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Table, "SELECT 1 AS id UNION ALL SELECT -1 AS id", []);
            await adapter.MaterializeAsync(new CompiledModel(model, model.Sql, []), CancellationToken.None);
            var singular = new DataTest(null, "singular", Sql: "SELECT * FROM \"analytics\".\"orders\" WHERE id <= 0");
            Assert.Equal(1, await adapter.CountFailuresAsync(model, singular, CancellationToken.None));

            await File.WriteAllTextAsync(modelPath, "select 1 as id union all select 2 as id\n");
            Assert.Equal(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));
            var repaired = model with { Sql = "SELECT 1 AS id UNION ALL SELECT 2 AS id" };
            await adapter.MaterializeAsync(new CompiledModel(repaired, repaired.Sql, []), CancellationToken.None);
            Assert.Equal(0, await adapter.CountFailuresAsync(repaired, singular, CancellationToken.None));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativePreHookMarkerAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-hook-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_hook\nprofile: p2829_hook\nmodel-paths: [\"models\"]\nmodels:\n  p2829_hook:\n    +pre-hook: [\"create schema if not exists analytics\", \"create table if not exists analytics.hook_marker as select 7 as id\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_hook:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "orders.sql"), "select id from analytics.hook_marker\n");
            Assert.Equal(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id FROM analytics.hook_marker", CancellationToken.None);

            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            await adapter.ExecuteHookAsync("CREATE SCHEMA IF NOT EXISTS analytics; CREATE TABLE IF NOT EXISTS analytics.hook_marker AS SELECT 7 AS id", CancellationToken.None);
            var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Table, "SELECT id FROM analytics.hook_marker", []);
            await adapter.MaterializeAsync(new CompiledModel(model, model.Sql, []), CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id FROM analytics.hook_marker", CancellationToken.None);
            Assert.Single(reference.Rows);
            Assert.Single(candidate.Rows);
            Assert.Equal(Convert.ToInt64(reference.Rows[0]["id"], System.Globalization.CultureInfo.InvariantCulture), Convert.ToInt64(candidate.Rows[0]["id"], System.Globalization.CultureInfo.InvariantCulture));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativePostHookMarkerAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-post-hook-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_post_hook\nprofile: p2829_post_hook\nmodel-paths: [\"models\"]\nmodels:\n  p2829_post_hook:\n    +post-hook: [\"create schema if not exists analytics\", \"create table if not exists analytics.post_hook_marker as select 9 as id\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_post_hook:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "orders.sql"), "select 1 as id\n");
            Assert.Equal(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id FROM analytics.post_hook_marker", CancellationToken.None);

            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Table, "SELECT 1 AS id", []);
            await adapter.MaterializeAsync(new CompiledModel(model, model.Sql, []), CancellationToken.None);
            await adapter.ExecuteHookAsync("CREATE SCHEMA IF NOT EXISTS analytics; CREATE TABLE IF NOT EXISTS analytics.post_hook_marker AS SELECT 9 AS id", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id FROM analytics.post_hook_marker", CancellationToken.None);
            Assert.Single(reference.Rows);
            Assert.Single(candidate.Rows);
            Assert.Equal(Convert.ToInt64(reference.Rows[0]["id"], System.Globalization.CultureInfo.InvariantCulture), Convert.ToInt64(candidate.Rows[0]["id"], System.Globalization.CultureInfo.InvariantCulture));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeStoreFailuresAsync()
    {
        var options = RequireReferenceOptions();
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2829-store-failures-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2829_store_failures\nprofile: p2829_store_failures\nmodel-paths: [\"models\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2829_store_failures:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "orders.sql"), "select cast(null as integer) as id\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "schema.yml"), "version: 2\nmodels:\n  - name: orders\n    columns:\n      - name: id\n        data_tests:\n          - not_null:\n              config:\n                store_failures: true\n");
            Assert.NotEqual(0, await RunDbtExitAsync(options.ExecutablePath, fixture, "build", CancellationToken.None));

            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Table, "SELECT CAST(NULL AS INTEGER) AS id", []);
            await adapter.MaterializeAsync(new CompiledModel(model, model.Sql, []), CancellationToken.None);
            var test = new DataTest("id", "not_null", StoreFailures: true);
            Assert.Equal(1, await adapter.CountFailuresAsync(model, test, CancellationToken.None));
            await adapter.StoreFailuresAsync(model, test, CancellationToken.None);
            var stored = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT COUNT(*) AS failures FROM databuildra_quality.orders__not_null", CancellationToken.None);
            Assert.Equal(1L, Convert.ToInt64(stored.Rows[0]["failures"], System.Globalization.CultureInfo.InvariantCulture));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ImportedDbtProjectRunsThroughBothClisWithEquivalentDagSqlDataAndTestsAsync()
    {
        var options = ReferenceRunnerOptions.FromEnvironment()
            ?? throw new ReferenceUnavailableException("P28-HF.02 requires the fixed dbt OSS reference environment.");
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-hf02-import-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        Directory.CreateDirectory(Path.Combine(fixture, "macros"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: imported_sales\nconfig-version: 2\nprofile: imported_sales\nmodel-paths: [models]\nmacro-paths: [macros]\nvars: { suffix: imported }\nmodels:\n  imported_sales:\n    +materialized: table\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"imported_sales:\n  target: native\n  outputs:\n    reference: {{ type: duckdb, path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n    native: {{ type: duckdb, path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "schema.yml"), "version: 2\nsources:\n  - name: raw\n    schema: main\n    tables:\n      - name: orders\nmodels:\n  - name: report\n    columns:\n      - name: id\n        data_tests: [not_null, unique]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "macros", "format_marker.sql"), "{% macro format_marker(value) %}{{ value }}_{{ var('suffix') }}{% endmacro %}");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "report.sql"), "select '{{ format_marker('same') }}' as marker, id from {{ source('raw', 'orders') }}\n");
            var inputHashes = await HashProjectInputsAsync(fixture);

            await CreateOrdersAsync(referenceDatabase);
            await CreateOrdersAsync(nativeDatabase);
            var referenceCommands = ImmutableArray.Create(
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "parse", "reference", "reference-target", CancellationToken.None),
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "compile", "reference", "reference-target", CancellationToken.None),
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target", CancellationToken.None),
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "test", "reference", "reference-target", CancellationToken.None));

            var nativeCommands = ImmutableArray.Create(
                await RunDataBuildraCliAsync("parse", "--project-dir", fixture),
                await RunDataBuildraCliAsync("compile", "--project-dir", fixture),
                await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply"),
                await RunDataBuildraCliAsync("test", "--project-dir", fixture));

            using var referenceManifest = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(fixture, "reference-target", "manifest.json")));
            using var nativeManifest = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(fixture, "target", "manifest.json")));
            var referenceNode = referenceManifest.RootElement.GetProperty("nodes").EnumerateObject().Single(node => node.Name == "model.imported_sales.report").Value;
            Assert.Equal(["source.imported_sales.raw.orders"], referenceNode.GetProperty("depends_on").GetProperty("nodes").EnumerateArray().Select(node => node.GetString()));
            Assert.Single(nativeManifest.RootElement.GetProperty("nodes").EnumerateArray());

            var referenceSql = await File.ReadAllTextAsync(Path.Combine(fixture, "reference-target", "compiled", "imported_sales", "models", "report.sql"));
            var nativeSql = await File.ReadAllTextAsync(Path.Combine(fixture, "target", "compiled", "report.sql"));
            Assert.Contains("\"reference\".\"main\".\"orders\"", referenceSql, StringComparison.Ordinal);
            Assert.Contains("\"main\".\"orders\"", nativeSql, StringComparison.Ordinal);
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT marker, id FROM main.report ORDER BY id", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT marker, id FROM main.report ORDER BY id", CancellationToken.None);
            var report = CompatibilityComparer.Compare(
                new CompatibilitySnapshot("hf02-dbt-import", NormalizeIsolatedDuckDbCatalog(referenceSql, referenceDatabase), reference.Schema, reference.Rows, null),
                new CompatibilitySnapshot("hf02-dbt-import", nativeSql, candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, report.ToJson());
            Assert.All(referenceCommands.Concat(nativeCommands), command => Assert.Equal(0, command.ExitCode));
            Assert.Equal(["compile", "parse", "run", "test"], referenceCommands.Select(command => command.Command).Order());
            Assert.Equal(["compile", "parse", "run", "test"], nativeCommands.Select(command => command.Command).Order());
            Assert.Equal(inputHashes, await HashProjectInputsAsync(fixture));

            var harnessReport = DifferentialHarness.Compare(
                new DifferentialExecution(new CompatibilitySnapshot("hf02-harness", NormalizeIsolatedDuckDbCatalog(referenceSql, referenceDatabase), reference.Schema, reference.Rows, null), referenceCommands, ["model.imported_sales.report->source.imported_sales.raw.orders"], await HashArtifactsAsync(Path.Combine(fixture, "reference-target"))),
                new DifferentialExecution(new CompatibilitySnapshot("hf02-harness", nativeSql, candidate.Schema, candidate.Rows, null), nativeCommands, ImmutableArray<string>.Empty, await HashArtifactsAsync(Path.Combine(fixture, "target"))));
            Assert.Equal(DifferentialResultStatus.Failed, harnessReport.Status);
            Assert.Contains(harnessReport.Differences, difference => difference.Area is "dag" or "artifacts");
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [Fact]
    public async Task ImportedDbtProjectResolvesProjectPathAndInlineRelationsEquivalentlyAsync()
    {
        var options = ReferenceRunnerOptions.FromEnvironment()
            ?? throw new ReferenceUnavailableException("P28-HF.04 requires the fixed dbt OSS reference environment.");
        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-hf04-relations-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        Directory.CreateDirectory(Path.Combine(fixture, "macros"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: imported_relations\nconfig-version: 2\nprofile: imported_relations\nmodel-paths: [models]\nmacro-paths: [macros]\nmodels:\n  imported_relations:\n    +materialized: table\n    +schema: mart\n    base:\n      +alias: base_project\n    consumer:\n      +alias: consumer_project\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"imported_relations:\n  target: native\n  outputs:\n    reference: {{ type: duckdb, path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n    native: {{ type: duckdb, path: '{nativeDatabase.Replace("\\", "/", StringComparison.Ordinal)}', schema: main, threads: 1 }}\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "macros", "generate_schema_name.sql"), "{% macro generate_schema_name(custom_schema_name, node) %}{{ custom_schema_name if custom_schema_name is not none else target.schema }}{% endmacro %}");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "base.sql"), "select 1 as id\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "consumer.sql"), "select id from {{ ref('base') }} where '{{ this }}' is not null\n");
            var inputHashes = await HashProjectInputsAsync(fixture);

            var referenceCommands = new[]
            {
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "parse", "reference", "reference-target", CancellationToken.None),
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "compile", "reference", "reference-target", CancellationToken.None),
                await RunDbtWithTargetAsync(options.ExecutablePath, fixture, "run", "reference", "reference-target", CancellationToken.None)
            };
            var nativeCommands = new[]
            {
                await RunDataBuildraCliAsync("parse", "--project-dir", fixture),
                await RunDataBuildraCliAsync("compile", "--project-dir", fixture),
                await RunDataBuildraCliAsync("run", "--project-dir", fixture, "--apply")
            };
            Assert.All(referenceCommands.Concat(nativeCommands), command => Assert.Equal(0, command.ExitCode));

            var referenceSql = await File.ReadAllTextAsync(Path.Combine(fixture, "reference-target", "compiled", "imported_relations", "models", "consumer.sql"));
            var nativeSql = await File.ReadAllTextAsync(Path.Combine(fixture, "target", "compiled", "consumer.sql"));
            Assert.Contains("\"reference\".\"mart\".\"base_project\"", referenceSql, StringComparison.Ordinal);
            Assert.Contains("\"mart\".\"base_project\"", nativeSql, StringComparison.Ordinal);
            Assert.Contains("\"mart\".\"consumer_project\"", nativeSql, StringComparison.Ordinal);
            Assert.Contains("\"reference\".\"mart\".\"consumer_project\"", referenceSql, StringComparison.Ordinal);
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id FROM mart.consumer_project", CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id FROM mart.consumer_project", CancellationToken.None);
            var report = CompatibilityComparer.Compare(
                new CompatibilitySnapshot("hf04-config-relations", NormalizeIsolatedDuckDbCatalog(referenceSql, referenceDatabase), reference.Schema, reference.Rows, null),
                new CompatibilitySnapshot("hf04-config-relations", nativeSql, candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, report.ToJson());
            Assert.Equal(inputHashes, await HashProjectInputsAsync(fixture));
        }
        finally { if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    private static async Task RunDbtAsync(string executable, string fixture, CancellationToken cancellationToken) => await RunDbtAsync(executable, fixture, "run", cancellationToken);
    private static async Task RunDbtAsync(string executable, string fixture, string command, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
        start.ArgumentList.Add(command); start.ArgumentList.Add("--project-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--profiles-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--target"); start.ArgumentList.Add("dev"); start.ArgumentList.Add("--no-send-anonymous-usage-stats"); start.ArgumentList.Add("--log-level"); start.ArgumentList.Add("error");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start the configured dbt reference executable.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken); var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0) throw new InvalidOperationException($"dbt incremental run failed with exit code {process.ExitCode}: {await stderr}\n{await stdout}");
    }

    private static async Task<int> RunDbtExitAsync(string executable, string fixture, string command, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
        start.ArgumentList.Add(command); start.ArgumentList.Add("--project-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--profiles-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--target"); start.ArgumentList.Add("dev"); start.ArgumentList.Add("--no-send-anonymous-usage-stats"); start.ArgumentList.Add("--log-level"); start.ArgumentList.Add("error");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start the configured dbt reference executable.");
        await process.WaitForExitAsync(cancellationToken);
        return process.ExitCode;
    }

    private static async Task<DifferentialCommandEvidence> RunDbtWithTargetAsync(string executable, string fixture, string command, string target, string targetPath, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
        start.ArgumentList.Add(command); start.ArgumentList.Add("--project-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--profiles-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--target"); start.ArgumentList.Add(target); start.ArgumentList.Add("--target-path"); start.ArgumentList.Add(targetPath); start.ArgumentList.Add("--no-send-anonymous-usage-stats"); start.ArgumentList.Add("--log-level"); start.ArgumentList.Add("error");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start the configured dbt reference executable.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken); var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var evidence = new DifferentialCommandEvidence(command, process.ExitCode, await stdout, await stderr);
        if (process.ExitCode != 0) throw new InvalidOperationException($"dbt {command} failed with exit code {process.ExitCode}: {evidence.StandardError}\n{evidence.StandardOutput}");
        return evidence;
    }

    private static async Task<DifferentialCommandEvidence> RunDbtWithTargetAndArgsAsync(string executable, string fixture, string target, string targetPath, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        start.ArgumentList.Add("--project-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--profiles-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--target"); start.ArgumentList.Add(target); start.ArgumentList.Add("--target-path"); start.ArgumentList.Add(targetPath); start.ArgumentList.Add("--no-send-anonymous-usage-stats"); start.ArgumentList.Add("--log-level"); start.ArgumentList.Add("error");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start the configured dbt reference executable.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken); var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var evidence = new DifferentialCommandEvidence(arguments[0], process.ExitCode, await stdout, await stderr);
        if (process.ExitCode != 0) throw new InvalidOperationException($"dbt {arguments[0]} failed with exit code {process.ExitCode}: {evidence.StandardError}\n{evidence.StandardOutput}");
        return evidence;
    }

    private static async Task<DifferentialCommandEvidence> RunDbtExitWithTargetAsync(string executable, string fixture, string command, string target, string targetPath, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
        start.ArgumentList.Add(command); start.ArgumentList.Add("--project-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--profiles-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--target"); start.ArgumentList.Add(target); start.ArgumentList.Add("--target-path"); start.ArgumentList.Add(targetPath); start.ArgumentList.Add("--no-send-anonymous-usage-stats"); start.ArgumentList.Add("--log-level"); start.ArgumentList.Add("error");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start the configured dbt reference executable.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken); var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return new DifferentialCommandEvidence(command, process.ExitCode, await stdout, await stderr);
    }

    private static async Task<DifferentialCommandEvidence> RunDbtExitWithTargetAndArgsAsync(string executable, string fixture, string target, string targetPath, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        start.ArgumentList.Add("--project-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--profiles-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--target"); start.ArgumentList.Add(target); start.ArgumentList.Add("--target-path"); start.ArgumentList.Add(targetPath); start.ArgumentList.Add("--no-send-anonymous-usage-stats"); start.ArgumentList.Add("--log-level"); start.ArgumentList.Add("error");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start the configured dbt reference executable.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken); var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return new DifferentialCommandEvidence(arguments[0], process.ExitCode, await stdout, await stderr);
    }

    private static async Task<string> ReadDbtFreshnessStatusAsync(string targetPath)
    {
        var artifact = Path.Combine(targetPath, "sources.json");
        if (!File.Exists(artifact)) artifact = Path.Combine(targetPath, "run_results.json");
        if (!File.Exists(artifact))
        {
            var files = Directory.Exists(targetPath)
                ? string.Join(";", Directory.EnumerateFiles(targetPath, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(targetPath, path)).OrderBy(path => path, StringComparer.Ordinal))
                : "<target-path-missing>";
            throw new FileNotFoundException($"dbt freshness artifact is absent; target files: {files}", artifact);
        }
        var text = await File.ReadAllTextAsync(artifact);
        using var document = JsonDocument.Parse(text);
        var results = document.RootElement.GetProperty("results");
        if (results.GetArrayLength() == 0)
        {
            var manifestPath = Path.Combine(targetPath, "manifest.json");
            var sources = "<manifest-missing>";
            if (File.Exists(manifestPath))
            {
                using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(manifestPath));
                sources = manifest.RootElement.TryGetProperty("sources", out var sourceNodes)
                    ? string.Join(",", sourceNodes.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal))
                    : "<sources-property-missing>";
            }
            throw new InvalidOperationException($"dbt freshness artifact has no results; manifest sources: {sources}; artifact: {text}");
        }
        return results[0].GetProperty("status").GetString()!.ToLowerInvariant();
    }

    private static string ReadNativeFreshnessStatus(DifferentialCommandEvidence evidence)
    {
        using var document = JsonDocument.Parse(evidence.StandardOutput);
        var source = document.RootElement.GetProperty("sources")[0];
        var status = source.TryGetProperty("Status", out var namedStatus) ? namedStatus : source.GetProperty("status");
        return status.ValueKind switch
        {
            JsonValueKind.String => status.GetString()!,
            JsonValueKind.Number => ((FreshnessStatus)status.GetInt32()).ToString(),
            _ => throw new InvalidOperationException($"Native freshness status is not text or enum value: {evidence.StandardOutput}")
        };
    }

    private static async Task CreateOrdersAsync(string databasePath)
    {
        var adapter = new DuckDbAdapter($"Data Source={databasePath}");
        await using var session = await adapter.OpenSessionAsync(CancellationToken.None);
        await session.ExecuteAsync(new DataBuildra.Adapters.Abstractions.AdapterCommand("CREATE TABLE orders (id integer); INSERT INTO orders VALUES (1), (2)", ImmutableArray<DataBuildra.Adapters.Abstractions.AdapterParameter>.Empty), CancellationToken.None);
    }

    private static async Task CreateSnapshotSourceAsync(string databasePath, string timestamp, bool includeSecond)
    {
        var adapter = new DuckDbAdapter($"Data Source={databasePath}");
        await using var session = await adapter.OpenSessionAsync(CancellationToken.None);
        var second = includeSecond ? ", (2, TIMESTAMPTZ '2026-12-24 10:00:00+00')" : string.Empty;
        await session.ExecuteAsync(new DataBuildra.Adapters.Abstractions.AdapterCommand($"CREATE TABLE raw_orders (id integer, updated_at TIMESTAMPTZ); INSERT INTO raw_orders VALUES (1, TIMESTAMPTZ '{timestamp}'){second}", ImmutableArray<DataBuildra.Adapters.Abstractions.AdapterParameter>.Empty), CancellationToken.None);
    }

    private static async Task ReplaceSnapshotSourceAsync(string databasePath, string timestamp)
    {
        var adapter = new DuckDbAdapter($"Data Source={databasePath}");
        await using var session = await adapter.OpenSessionAsync(CancellationToken.None);
        await session.ExecuteAsync(new DataBuildra.Adapters.Abstractions.AdapterCommand($"DELETE FROM raw_orders; INSERT INTO raw_orders VALUES (1, TIMESTAMPTZ '{timestamp}')", ImmutableArray<DataBuildra.Adapters.Abstractions.AdapterParameter>.Empty), CancellationToken.None);
    }

    private static async Task CreateFreshnessSourceAsync(string databasePath, DateTimeOffset? loadedAt)
    {
        var adapter = new DuckDbAdapter($"Data Source={databasePath}");
        await using var session = await adapter.OpenSessionAsync(CancellationToken.None);
        var value = loadedAt is null ? "NULL" : $"TIMESTAMPTZ '{loadedAt.Value.UtcDateTime:yyyy-MM-dd HH:mm:ss}+00'";
        await session.ExecuteAsync(new DataBuildra.Adapters.Abstractions.AdapterCommand($"CREATE SCHEMA raw; CREATE TABLE raw.orders (loaded_at TIMESTAMPTZ); INSERT INTO raw.orders VALUES ({value})", ImmutableArray<DataBuildra.Adapters.Abstractions.AdapterParameter>.Empty), CancellationToken.None);
    }

    private static async Task ReplaceFreshnessSourceAsync(string databasePath, DateTimeOffset? loadedAt)
    {
        var adapter = new DuckDbAdapter($"Data Source={databasePath}");
        await using var session = await adapter.OpenSessionAsync(CancellationToken.None);
        var value = loadedAt is null ? "NULL" : $"TIMESTAMPTZ '{loadedAt.Value.UtcDateTime:yyyy-MM-dd HH:mm:ss}+00'";
        await session.ExecuteAsync(new DataBuildra.Adapters.Abstractions.AdapterCommand($"DELETE FROM raw.orders; INSERT INTO raw.orders VALUES ({value})", ImmutableArray<DataBuildra.Adapters.Abstractions.AdapterParameter>.Empty), CancellationToken.None);
    }

    private static async Task<DifferentialCommandEvidence> RunDataBuildraCliAsync(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "DataBuildra.Cli.dll"));
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start DataBuildra CLI.");
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var evidence = new DifferentialCommandEvidence(arguments[0], process.ExitCode, await stdout, await stderr);
        if (process.ExitCode != 0) throw new InvalidOperationException($"DataBuildra CLI failed with exit code {process.ExitCode}: {evidence.StandardError}\n{evidence.StandardOutput}");
        return evidence;
    }

    private static async Task<DifferentialCommandEvidence> RunDataBuildraExitAsync(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "DataBuildra.Cli.dll"));
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start DataBuildra CLI.");
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return new DifferentialCommandEvidence(arguments[0], process.ExitCode, await stdout, await stderr);
    }

    private static bool HasMissingRelationDiagnostic(string diagnostic) =>
        diagnostic.Contains("p405_relation_that_does_not_exist", StringComparison.OrdinalIgnoreCase)
        || diagnostic.Contains("does not exist", StringComparison.OrdinalIgnoreCase)
        || diagnostic.Contains("not found", StringComparison.OrdinalIgnoreCase)
        || diagnostic.Contains("missing", StringComparison.OrdinalIgnoreCase);

    private static async Task<ImmutableDictionary<string, string>> HashArtifactsAsync(string target)
    {
        var result = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(target, "*", SearchOption.AllDirectories))
            result.Add(Path.GetRelativePath(target, path).Replace('\\', '/'), Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path))));
        return result.ToImmutable();
    }

    private static async Task<ImmutableDictionary<string, string>> HashProjectInputsAsync(string root)
    {
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(root, path).Replace('\\', '/').StartsWith("target/", StringComparison.OrdinalIgnoreCase)
                && !Path.GetRelativePath(root, path).Replace('\\', '/').StartsWith("reference-target/", StringComparison.OrdinalIgnoreCase)
                && !Path.GetRelativePath(root, path).Replace('\\', '/').StartsWith("logs/", StringComparison.OrdinalIgnoreCase)
                && !path.EndsWith(".duckdb", StringComparison.OrdinalIgnoreCase));
        var hashes = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        foreach (var path in files)
            hashes.Add(Path.GetRelativePath(root, path).Replace('\\', '/'), Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path))));
        return hashes.ToImmutable();
    }

    private static ReferenceRunnerOptions RequireReferenceOptions() => ReferenceRunnerOptions.FromEnvironment() ?? throw new InvalidOperationException("The fixed dbt reference environment is required for differential tests.");

    private static string NormalizeIsolatedDuckDbCatalog(string sql, string databasePath) =>
        CompatibilityNormalizer.RemoveIsolatedDuckDbCatalog(sql, databasePath);

    private static CompiledModel Incremental(string sql, IncrementalStrategy strategy, IReadOnlyList<string> keys) =>
        new(new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Incremental, sql, [], new IncrementalConfig(keys, strategy)), sql, []);

    private static CompatibilitySnapshot Snapshot(string sql, ImmutableArray<ImmutableDictionary<string, object?>> rows, string? error) =>
        new("simple", sql, [new CompatibilityColumn("id", "integer", true)], rows, error);

    private static DifferentialExecution Execution(
        CompatibilitySnapshot snapshot,
        DifferentialCommandEvidence[] commands,
        string[] dag,
        string[] artifacts) =>
        new(snapshot, commands.ToImmutableArray(), dag.ToImmutableArray(), artifacts.ToImmutableDictionary(artifact => artifact, _ => "captured", StringComparer.Ordinal));

    private static ImmutableDictionary<string, object?> Row((string Name, object? Value) value) =>
        ImmutableDictionary<string, object?>.Empty.Add(value.Name, value.Value);
}
