using System.Data;
using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Implementations;
using ARMSGUARD.Repositories.Interfaces;
using ARMSGUARD.Tests.Fakes;
using Moq;

namespace ARMSGUARD.Tests.Repositories;

public sealed class DapperGenericRepositoryTests
{
    private static (DapperRepository<Weapon> Repo, MockDbConnection Db, Mock<IDbConnectionFactory> Factory) CreateSut()
    {
        var db = new MockDbConnection();
        var factory = new Mock<IDbConnectionFactory>();
        factory.Setup(f => f.CreateConnection()).Returns(db);
        var repo = new DapperRepository<Weapon>(factory.Object, new WeaponDapperEntityMap());
        return (repo, db, factory);
    }

    private static DataTable BuildWeaponTable(params Weapon[] weapons)
    {
        var table = MockDbConnection.CreateTable(
            ("WeaponId", typeof(int)),
            ("Name", typeof(string)),
            ("Category", typeof(string)),
            ("Manufacturer", typeof(string)),
            ("Description", typeof(string)),
            ("ImagePath", typeof(string)),
            ("CreatedDate", typeof(DateTime)));

        foreach (var w in weapons)
        {
            table.Rows.Add(w.WeaponId, w.Name, w.Category, w.Manufacturer, w.Description, w.ImagePath, w.CreatedDate);
        }

        return table;
    }

    [Fact]
    public async Task GetAllAsync_ReturnsMappedEntities_AndUsesQuotedIdentifiers()
    {
        var (repo, db, factory) = CreateSut();
        var now = new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);
        db.OnQuery = (_, _) => BuildWeaponTable(
            new Weapon { WeaponId = 1, Name = "Atlas Compact", Category = "Handguns", Manufacturer = "Northstar Arms", Description = "Desc 1", ImagePath = "/images/catalog-handgun.svg", CreatedDate = now },
            new Weapon { WeaponId = 2, Name = "Ridgefield Sport", Category = "Rifles", Manufacturer = "Meridian Sporting", Description = "Desc 2", ImagePath = "/images/catalog-rifle.svg", CreatedDate = now });

        var result = await repo.GetAllAsync();

        Assert.Equal(2, result.Count);
        Assert.Equal("Atlas Compact", result[0].Name);
        Assert.Equal("Ridgefield Sport", result[1].Name);
        Assert.Contains("FROM [dbo].[Weapons] ORDER BY [WeaponId];", db.ExecutedCommands[0].CommandText);
        factory.Verify(f => f.CreateConnection(), Times.Once);
    }

    [Fact]
    public async Task GetAllAsync_WhenTableIsEmpty_ReturnsEmptyList()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildWeaponTable();

        var result = await repo.GetAllAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetByIdAsync_WhenFound_ReturnsEntityWithParameterizedId()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildWeaponTable(
            new Weapon { WeaponId = 7, Name = "Legacy 1874", Category = "Historical Firearms", Manufacturer = "Oldstone Works", Description = "Ref", ImagePath = "/images/catalog-historical.svg", CreatedDate = DateTime.UtcNow });

        var weapon = await repo.GetByIdAsync(7);

        Assert.NotNull(weapon);
        Assert.Equal(7, weapon!.WeaponId);
        Assert.Equal("Legacy 1874", weapon.Name);
        Assert.Contains("WHERE [WeaponId] = @Id;", db.ExecutedCommands[0].CommandText);
        Assert.Equal(7, db.ExecutedCommands[0].Parameters["Id"]);
    }

    [Fact]
    public async Task GetByIdAsync_WhenNotFound_ReturnsNull()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildWeaponTable();

        var weapon = await repo.GetByIdAsync(999);

        Assert.Null(weapon);
    }

    [Fact]
    public async Task AddAsync_InsertsParameterizedRecord_AndReturnsNewIdentity()
    {
        var (repo, db, _) = CreateSut();
        db.OnScalar = (_, _) => 42;
        var entity = new Weapon
        {
            Name = "Sentinel 9",
            Category = "Handguns",
            Manufacturer = "Northstar Arms",
            Description = "Reference record",
            ImagePath = "/images/catalog-handgun.svg",
            CreatedDate = DateTime.UtcNow
        };

        var insertedId = await repo.AddAsync(entity);

        Assert.Equal(42, insertedId);
        var cmd = db.ExecutedCommands[0];
        Assert.Contains("INSERT INTO [dbo].[Weapons]", cmd.CommandText);
        Assert.Contains("OUTPUT INSERTED.[WeaponId]", cmd.CommandText);
        Assert.Equal("Sentinel 9", cmd.Parameters["Name"]);
        Assert.Equal("Handguns", cmd.Parameters["Category"]);
    }

    [Fact]
    public async Task AddAsync_WhenEntityIsNull_ThrowsArgumentNullExceptionWithoutTouchingDb()
    {
        var (repo, _, factory) = CreateSut();

        await Assert.ThrowsAsync<ArgumentNullException>(() => repo.AddAsync(null!));
        factory.Verify(f => f.CreateConnection(), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WhenOneRowAffected_ReturnsTrue()
    {
        var (repo, db, _) = CreateSut();
        db.OnNonQuery = (_, _) => 1;
        var entity = new Weapon
        {
            WeaponId = 5,
            Name = "Atlas Compact MK2",
            Category = "Handguns",
            Manufacturer = "Northstar Arms",
            Description = "Updated",
            ImagePath = "/images/catalog-handgun.svg"
        };

        var updated = await repo.UpdateAsync(entity);

        Assert.True(updated);
        var cmd = db.ExecutedCommands[0];
        Assert.Contains("UPDATE [dbo].[Weapons] SET", cmd.CommandText);
        Assert.Contains("WHERE [WeaponId] = @Id;", cmd.CommandText);
        Assert.Equal(5, cmd.Parameters["Id"]);
        Assert.Equal("Atlas Compact MK2", cmd.Parameters["Name"]);
    }

    [Fact]
    public async Task UpdateAsync_WhenRecordDoesNotExist_ReturnsFalse()
    {
        var (repo, db, _) = CreateSut();
        db.OnNonQuery = (_, _) => 0;

        var updated = await repo.UpdateAsync(new Weapon { WeaponId = 999, Name = "Missing" });

        Assert.False(updated);
    }

    [Fact]
    public async Task UpdateAsync_WhenEntityIsNull_ThrowsArgumentNullException()
    {
        var (repo, _, factory) = CreateSut();

        await Assert.ThrowsAsync<ArgumentNullException>(() => repo.UpdateAsync(null!));
        factory.Verify(f => f.CreateConnection(), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_WhenOneRowAffected_ReturnsTrue()
    {
        var (repo, db, _) = CreateSut();
        db.OnNonQuery = (_, _) => 1;

        var deleted = await repo.DeleteAsync(3);

        Assert.True(deleted);
        Assert.Contains("DELETE FROM [dbo].[Weapons] WHERE [WeaponId] = @Id;", db.ExecutedCommands[0].CommandText);
        Assert.Equal(3, db.ExecutedCommands[0].Parameters["Id"]);
    }

    [Fact]
    public async Task DeleteAsync_WhenRecordNotFound_ReturnsFalse()
    {
        var (repo, db, _) = CreateSut();
        db.OnNonQuery = (_, _) => 0;

        var deleted = await repo.DeleteAsync(404);

        Assert.False(deleted);
    }

    [Fact]
    public void Constructor_WithUnsafeSqlIdentifierInEntityMap_ThrowsInvalidOperationException()
    {
        var factory = new Mock<IDbConnectionFactory>();
        var unsafeMap = new Mock<IDapperEntityMap<Weapon>>();
        unsafeMap.Setup(m => m.TableName).Returns("dbo.Weapons; DROP TABLE Users--");
        unsafeMap.Setup(m => m.KeyColumn).Returns("WeaponId");
        unsafeMap.Setup(m => m.InsertColumns).Returns(["Name"]);
        unsafeMap.Setup(m => m.UpdateColumns).Returns(["Name"]);

        Assert.Throws<InvalidOperationException>(() => new DapperRepository<Weapon>(factory.Object, unsafeMap.Object));
    }

    [Fact]
    public async Task GetAllAsync_WhenDatabaseThrows_PropagatesException()
    {
        var (repo, db, _) = CreateSut();
        db.ExceptionToThrow = new InvalidOperationException("Simulated SQL transient failure");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => repo.GetAllAsync());
        Assert.Equal("Simulated SQL transient failure", ex.Message);
    }
}
