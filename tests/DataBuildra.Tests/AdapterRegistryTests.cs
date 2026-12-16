using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Adapters.PostgreSql;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Core;
using DataBuildra.Sdk;
using DataBuildra.Cli;
using AdapterFactory = DataBuildra.Adapters.Abstractions.IAdapterFactory;
using Xunit;

namespace DataBuildra.Tests;

public sealed class AdapterRegistryTests
{
    [Fact]
    public void SelectsProviderFactoriesCaseInsensitivelyAndRejectsInvalidRegistrations()
    {
        var registry = new AdapterRegistry([new SqlServerAdapterFactory(), new PostgreSqlAdapterFactory(), new DuckDbAdapterFactory()]);

        Assert.Equal(["duckdb", "postgres", "sqlserver"], registry.Names);
        Assert.IsType<DuckDbAdapter>(registry.Create("DUCKDB", new AdapterFactoryOptions("Data Source=:memory:", 30)));
        Assert.IsType<PostgreSqlAdapter>(registry.Create("postgres", new AdapterFactoryOptions("Host=localhost", 30)));
        Assert.IsType<SqlServerAdapter>(registry.Create("sqlserver", new AdapterFactoryOptions("Server=localhost;Database=test;Integrated Security=True;Encrypt=True;TrustServerCertificate=False", 30)));
        Assert.Throws<BuildException>(() => registry.Create("unknown", new AdapterFactoryOptions("x", 30)));
        Assert.Throws<BuildException>(() => new AdapterRegistry([new DuckDbAdapterFactory(), new DuckDbAdapterFactory()]));
    }

    [Fact]
    public async Task ResolvesAnAdditionalResourceCapableAdapterWithoutHostTypeBranches()
    {
        var registry = new AdapterRegistry([new TestAdapterFactory()]);
        var adapter = registry.Create("testadapter", new AdapterFactoryOptions("test", 30));

        var seed = Assert.IsAssignableFrom<ISeedAdapter>(adapter);
        var snapshot = Assert.IsAssignableFrom<ISnapshotAdapter>(adapter);
        var freshness = Assert.IsAssignableFrom<IFreshnessAdapter>(adapter);
        await seed.ReplaceSeedAsync(new SeedDocument("orders", ["id"], [["1"]], "hash"), "analytics", default);
        await snapshot.ApplySnapshotAsync("snap", "history", "SELECT 1", "id", "checksum", SnapshotDeletePolicy.Ignore, SnapshotStrategy.Check, default);
        Assert.Null(await freshness.GetFreshnessAsync(new SourceDefinition("raw.orders", new Relation("raw", "orders"), new FreshnessPolicy("loaded_at", TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2))), default));
    }

    [Fact]
    public void CliHostComposesExplicitPluginAdapterWithoutAutomaticDiscovery()
    {
        var registry = PluginHost.CreateAdapterRegistry([new TestPlugin()]);

        Assert.Contains("testadapter", registry.Names);
        Assert.IsType<TestAdapter>(registry.Create("testadapter", new AdapterFactoryOptions("test", 30)));
    }

    private sealed class TestAdapterFactory : AdapterFactory
    {
        public string Name => "testadapter";
        public IDataBuildraAdapter Create(AdapterFactoryOptions options) => new TestAdapter();
    }

    private sealed class TestPlugin : IDataBuildraPlugin
    {
        public PluginDescriptor Descriptor { get; } = new("test_plugin", "tests", PluginContract.Version);
        public void Register(IPluginRegistry registry) => registry.RegisterAdapter("testadapter", new TestAdapterFactory());
    }

    private sealed class TestAdapter : IDataBuildraAdapter, ISeedAdapter, ISnapshotAdapter, IFreshnessAdapter
    {
        public string Name => "testadapter";
        public Version ContractVersion => AdapterContract.Version;
        public AdapterCapabilities Capabilities { get; } = new(true, true, true, true, true, true, true, true);
        public IAdapterDialect Dialect { get; } = new TestDialect();
        public ValueTask<IAdapterSession> OpenSessionAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task ReplaceSeedAsync(SeedDocument seed, string schema, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task ApplySnapshotAsync(string schema, string table, string sourceSql, string uniqueKey, string changeColumn, SnapshotDeletePolicy deletionPolicy, SnapshotStrategy strategy, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<DateTimeOffset?> GetFreshnessAsync(SourceDefinition source, CancellationToken cancellationToken) => Task.FromResult<DateTimeOffset?>(null);
    }

    private sealed class TestDialect : IAdapterDialect
    {
        public string Name => "testadapter";
        public string QuoteIdentifier(string identifier) => $"[{Identifier.Require(identifier)}]";
        public string RenderRelation(AdapterRelation relation) => $"{QuoteIdentifier(relation.Schema)}.{QuoteIdentifier(relation.Name)}";
    }
}
