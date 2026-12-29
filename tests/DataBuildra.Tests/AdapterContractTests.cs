using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class AdapterContractTests
{
    [Fact]
    public void QuotesOptionalSqlServerDatabaseAsSeparateRelationComponent()
    {
        var relation = new AdapterRelation("dbt", "orders", "CatalogA");

        Assert.Equal("[CatalogA].[dbt].[orders]", new SqlServerDialect().RenderRelation(relation));
        Assert.NotEqual(new AdapterRelation("dbt", "orders", "CatalogA"), new AdapterRelation("dbt", "orders", "CatalogB"));
    }
    [Fact]
    public async Task FakeAdapterConformsToCommonContractSuite()
    {
        var adapter = new FakeAdapter();

        await AdapterContractSuite.VerifyAsync(adapter);

        Assert.Equal(1, adapter.TransactionCommits);
        Assert.Equal(1, adapter.TransactionRollbacks);
        Assert.True(adapter.SessionDisposed);
        Assert.Equal("SELECT @customer_id", adapter.LastCommand!.Sql);
        Assert.Equal(7, adapter.LastCommand.Parameters[0].Value);
    }

    [Fact]
    public async Task SessionsHonorCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new FakeAdapter().OpenSessionAsync(cancellation.Token).AsTask());
    }

    private sealed class FakeAdapter : IDataBuildraAdapter
    {
        public string Name => "fake";
        public Version ContractVersion => AdapterContract.Version;
        public AdapterCapabilities Capabilities { get; } = new(true, true, true, true, true, true, true, true);
        public IAdapterDialect Dialect { get; } = new FakeDialect();
        public int TransactionCommits { get; private set; }
        public int TransactionRollbacks { get; private set; }
        public bool SessionDisposed { get; private set; }
        public AdapterCommand? LastCommand { get; private set; }

        public ValueTask<IAdapterSession> OpenSessionAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<IAdapterSession>(new FakeSession(this));
        }

        private sealed class FakeDialect : IAdapterDialect
        {
            public string Name => "fake";
            public string QuoteIdentifier(string identifier) => $"[{Identifier.Require(identifier)}]";
            public string RenderRelation(AdapterRelation relation) => $"{QuoteIdentifier(relation.Schema)}.{QuoteIdentifier(relation.Name)}";
        }

        private sealed class FakeSession(FakeAdapter adapter) : IAdapterSession
        {
            public ValueTask<AdapterCommandResult> ExecuteAsync(AdapterCommand command, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                adapter.LastCommand = command;
                return ValueTask.FromResult(new AdapterCommandResult(1));
            }

            public ValueTask<ImmutableArray<AdapterRow>> QueryAsync(AdapterCommand command, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                adapter.LastCommand = command;
                return ValueTask.FromResult(ImmutableArray.Create(new AdapterRow(
                    ImmutableDictionary<string, object?>.Empty.Add("value", 7))));
            }

            public ValueTask<CatalogRelation?> GetRelationAsync(AdapterRelation relation, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return ValueTask.FromResult<CatalogRelation?>(new CatalogRelation(
                    relation,
                    CatalogRelationKind.Table,
                    [new AdapterColumn("id", "int", false)]));
            }

            public ValueTask<IAdapterTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return ValueTask.FromResult<IAdapterTransaction>(new FakeTransaction(adapter));
            }

            public ValueTask DisposeAsync()
            {
                adapter.SessionDisposed = true;
                return ValueTask.CompletedTask;
            }
        }

        private sealed class FakeTransaction(FakeAdapter adapter) : IAdapterTransaction
        {
            public ValueTask CommitAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                adapter.TransactionCommits++;
                return ValueTask.CompletedTask;
            }

            public ValueTask RollbackAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                adapter.TransactionRollbacks++;
                return ValueTask.CompletedTask;
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}

public static class AdapterContractSuite
{
    public static async Task VerifyAsync(IDataBuildraAdapter adapter)
    {
        Assert.Equal(AdapterContract.Version, adapter.ContractVersion);
        Assert.Equal("[sales].[orders]", adapter.Dialect.RenderRelation(new AdapterRelation("sales", "orders")));
        Assert.Throws<BuildException>(() => adapter.Dialect.QuoteIdentifier("bad];drop"));

        await using var session = await adapter.OpenSessionAsync(default);
        var command = new AdapterCommand("SELECT @customer_id", [new AdapterParameter("customer_id", 7)]);
        var execution = await session.ExecuteAsync(command, default);
        var rows = await session.QueryAsync(command, default);
        var relation = await session.GetRelationAsync(new AdapterRelation("sales", "orders"), default);
        await using var committed = await session.BeginTransactionAsync(default);
        await committed.CommitAsync(default);
        await using var rolledBack = await session.BeginTransactionAsync(default);
        await rolledBack.RollbackAsync(default);

        Assert.Equal(1, execution.AffectedRows);
        Assert.Equal(7, Assert.Single(rows).Values["value"]);
        Assert.Equal(CatalogRelationKind.Table, relation!.Kind);
        Assert.Equal("id", Assert.Single(relation.Columns).Name);
    }
}
