using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Interfaces;
using Dapper;

namespace ARMSGUARD.Repositories.Implementations;

public sealed class MarketplaceEnquiryRepository(
    IDbConnectionFactory connectionFactory,
    IDapperEntityMap<MarketplaceEnquiry> entityMap)
    : DapperRepository<MarketplaceEnquiry>(connectionFactory, entityMap), IMarketplaceEnquiryRepository
{
    public async Task<IReadOnlyList<MarketplaceEnquiry>> GetByRequesterEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return [];
        }

        var sql = $"SELECT {SelectColumns} FROM {TableName} WHERE LOWER([RequesterEmail]) = LOWER(@Email) ORDER BY [CreatedDate] DESC, {KeyColumn} DESC;";
        await using var connection = CreateConnection();
        var rows = await connection.QueryAsync<MarketplaceEnquiry>(
            new CommandDefinition(sql, new { Email = email.Trim() }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<MarketplaceEnquiry>> GetByStatusAsync(string status, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return await GetAllAsync(cancellationToken);
        }

        var sql = $"SELECT {SelectColumns} FROM {TableName} WHERE [Status] = @Status ORDER BY [CreatedDate] DESC, {KeyColumn} DESC;";
        await using var connection = CreateConnection();
        var rows = await connection.QueryAsync<MarketplaceEnquiry>(
            new CommandDefinition(sql, new { Status = status.Trim() }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<MarketplaceEnquiry>> GetRecentAsync(int count, CancellationToken cancellationToken = default)
    {
        var safeCount = Math.Clamp(count, 1, 100);
        var sql = $"SELECT TOP (@Count) {SelectColumns} FROM {TableName} ORDER BY [CreatedDate] DESC, {KeyColumn} DESC;";
        await using var connection = CreateConnection();
        var rows = await connection.QueryAsync<MarketplaceEnquiry>(
            new CommandDefinition(sql, new { Count = safeCount }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<int> GetCountAsync(CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT COUNT(1) FROM {TableName};";
        await using var connection = CreateConnection();
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, cancellationToken: cancellationToken));
    }

    public async Task<int> GetPendingCountAsync(CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT COUNT(1) FROM {TableName} WHERE [Status] IN (@Submitted, @UnderReview);";
        await using var connection = CreateConnection();
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, new
        {
            Submitted = MarketplaceEnquiryStatuses.Submitted,
            UnderReview = MarketplaceEnquiryStatuses.UnderReview
        }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyDictionary<string, int>> GetStatusCountsAsync(CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT [Status] AS Name, COUNT(1) AS Total FROM {TableName} GROUP BY [Status];";
        await using var connection = CreateConnection();
        var rows = await connection.QueryAsync<StatusCountRow>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.ToDictionary(row => row.Name, row => row.Total, StringComparer.OrdinalIgnoreCase);
    }

    private sealed record StatusCountRow(string Name, int Total);
}
