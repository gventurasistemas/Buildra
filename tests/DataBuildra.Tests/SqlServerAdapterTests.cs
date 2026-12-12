using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class SqlServerAdapterTests
{
    [Fact]
    public void DeclaresV1ContractTlsAndDialectWithoutOpeningConnection()
    {
        var adapter = new SqlServerAdapter("Server=localhost;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=False", 30);

        Assert.Equal("sqlserver", adapter.Name);
        Assert.Equal(AdapterContract.Version, adapter.ContractVersion);
        Assert.True(adapter.Capabilities.SupportsTransactions);
        Assert.True(adapter.Capabilities.SupportsCancellation);
        Assert.True(adapter.Capabilities.SupportsReplaceView);
        Assert.True(adapter.Capabilities.SupportsTablePromotion);
        Assert.True(adapter.Capabilities.SupportsLocks);
        Assert.Equal("[sales].[orders]", adapter.Dialect.RenderRelation(new AdapterRelation("sales", "orders")));
        Assert.Throws<BuildException>(() => adapter.Dialect.QuoteIdentifier("orders];drop"));
    }

    [Theory]
    [InlineData("Server=localhost;Database=DataBuildraTests;Integrated Security=True;Encrypt=False;TrustServerCertificate=False")]
    [InlineData("Server=localhost;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=True")]
    public void RejectsInsecureTlsConfiguration(string connectionString) =>
        Assert.Throws<BuildException>(() => new SqlServerAdapter(connectionString, 30));

    [Fact]
    public void RejectsMissingConnectionStringAndInvalidTimeout()
    {
        Assert.Throws<BuildException>(() => new SqlServerAdapter(" ", 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SqlServerAdapter("Server=localhost;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=False", 0));
    }

    [Fact]
    public void AllowsUntrustedCertificateOnlyWhenExplicitAndLocal()
    {
        var adapter = new SqlServerAdapter("Server=localhost\\SQLEXPRESS02;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=True", 30, true);

        Assert.Equal("sqlserver", adapter.Name);
        Assert.Throws<BuildException>(() => new SqlServerAdapter("Server=sql.example.test;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=True", 30, true));
        Assert.Throws<BuildException>(() => new SqlServerAdapter("Server=localhost;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=True", 30));
    }
}
