using ARMSGUARD.Repositories.Implementations;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace ARMSGUARD.Tests.Repositories;

public sealed class SqlConnectionFactoryTests
{
    [Fact]
    public void CreateConnection_WithValidDefaultConnection_ReturnsSqlConnection()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=(localdb)\\MSSQLLocalDB;Database=ArmsGuard;Trusted_Connection=True;"
            })
            .Build();

        var factory = new SqlConnectionFactory(config);
        using var connection = factory.CreateConnection();

        Assert.IsType<SqlConnection>(connection);
        Assert.Contains("Database=ArmsGuard", connection.ConnectionString);
    }

    [Fact]
    public void CreateConnection_WhenDefaultConnectionMissing_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();
        var factory = new SqlConnectionFactory(config);

        Assert.Throws<InvalidOperationException>(() => factory.CreateConnection());
    }
}
