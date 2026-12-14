using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Adapters.PostgreSql;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Core;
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
}
