using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Interfaces;
using Dapper;

namespace ARMSGUARD.Repositories.Implementations;

public sealed class WeaponRepository(
    IDbConnectionFactory connectionFactory,
    IDapperEntityMap<Weapon> entityMap)
    : DapperRepository<Weapon>(connectionFactory, entityMap), IWeaponRepository
{
    public async Task<IReadOnlyList<Weapon>> SearchAsync(
        string? term,
        string? category,
        string? manufacturer,
        CancellationToken cancellationToken = default)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(term))
        {
            conditions.Add("""
                ([Name] LIKE @Term ESCAPE '\'
                 OR [Category] LIKE @Term ESCAPE '\'
                 OR [Manufacturer] LIKE @Term ESCAPE '\'
                 OR [Description] LIKE @Term ESCAPE '\')
                """);
            parameters.Add("Term", $"%{EscapeLikePattern(term.Trim())}%");
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            conditions.Add("LOWER([Category]) = LOWER(@Category)");
            parameters.Add("Category", category.Trim());
        }

        if (!string.IsNullOrWhiteSpace(manufacturer))
        {
            conditions.Add("LOWER([Manufacturer]) = LOWER(@Manufacturer)");
            parameters.Add("Manufacturer", manufacturer.Trim());
        }

        var whereClause = conditions.Count > 0 ? $" WHERE {string.Join(" AND ", conditions)}" : string.Empty;
        var sql = $"SELECT {SelectColumns} FROM {TableName}{whereClause} ORDER BY [Name], {KeyColumn};";

        await using var connection = CreateConnection();
        var rows = await connection.QueryAsync<Weapon>(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<Weapon?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var sql = $"SELECT {SelectColumns} FROM {TableName} WHERE LOWER([Name]) = LOWER(@Name);";
        await using var connection = CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<Weapon>(
            new CommandDefinition(sql, new { Name = name.Trim() }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<string>> GetDistinctCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT DISTINCT [Category] FROM {TableName} ORDER BY [Category];";
        await using var connection = CreateConnection();
        var rows = await connection.QueryAsync<string>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<string>> GetDistinctManufacturersAsync(CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT DISTINCT [Manufacturer] FROM {TableName} ORDER BY [Manufacturer];";
        await using var connection = CreateConnection();
        var rows = await connection.QueryAsync<string>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<Weapon>> GetRecentAsync(int count, CancellationToken cancellationToken = default)
    {
        var safeCount = Math.Clamp(count, 1, 100);
        var sql = $"SELECT TOP (@Count) {SelectColumns} FROM {TableName} ORDER BY [CreatedDate] DESC, {KeyColumn} DESC;";
        await using var connection = CreateConnection();
        var rows = await connection.QueryAsync<Weapon>(new CommandDefinition(sql, new { Count = safeCount }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<int> GetCountAsync(CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT COUNT(1) FROM {TableName};";
        await using var connection = CreateConnection();
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyDictionary<string, int>> GetCategoryCountsAsync(CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT [Category] AS Name, COUNT(1) AS Total FROM {TableName} GROUP BY [Category] ORDER BY Total DESC, [Category];";
        await using var connection = CreateConnection();
        var rows = await connection.QueryAsync<CategoryCountRow>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.ToDictionary(row => row.Name, row => row.Total, StringComparer.OrdinalIgnoreCase);
    }

    private sealed record CategoryCountRow(string Name, int Total);
}
