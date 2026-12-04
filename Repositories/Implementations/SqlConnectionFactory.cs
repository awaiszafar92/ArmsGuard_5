using System.Data.Common;
using ARMSGUARD.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace ARMSGUARD.Repositories.Implementations;

public sealed class SqlConnectionFactory(IConfiguration configuration) : IDbConnectionFactory
{
    public DbConnection CreateConnection()
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Configure the DefaultConnection connection string before accessing the database.");
        }

        return new SqlConnection(connectionString);
    }
}
