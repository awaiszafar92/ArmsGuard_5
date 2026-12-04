using ARMSGUARD.Repositories.Interfaces;
using Dapper;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ARMSGUARD.Services;

public sealed class DatabaseHealthCheck(IDbConnectionFactory connectionFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = connectionFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);
            var probe = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition("SELECT 1;", cancellationToken: cancellationToken));
            return probe == 1
                ? HealthCheckResult.Healthy("SQL Server database is reachable.")
                : HealthCheckResult.Degraded("Unexpected database probe result.");
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy("SQL Server database could not be reached.");
        }
    }
}
