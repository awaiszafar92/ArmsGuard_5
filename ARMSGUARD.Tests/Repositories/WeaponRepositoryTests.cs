using System.Data;
using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Implementations;
using ARMSGUARD.Repositories.Interfaces;
using ARMSGUARD.Tests.Fakes;
using Moq;

namespace ARMSGUARD.Tests.Repositories;

public sealed class WeaponRepositoryTests
{
    private static (WeaponRepository Repo, MockDbConnection Db, Mock<IDbConnectionFactory> Factory) CreateSut()
    {
        var db = new MockDbConnection();
        var factory = new Mock<IDbConnectionFactory>();
        factory.Setup(f => f.CreateConnection()).Returns(db);
        var repo = new WeaponRepository(factory.Object, new WeaponDapperEntityMap());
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
    public void WeaponRepository_InheritsFromGenericDapperRepository()
    {
        Assert.Equal(typeof(DapperRepository<Weapon>), typeof(WeaponRepository).BaseType);
        Assert.True(typeof(IGenericRepository<Weapon>).IsAssignableFrom(typeof(IWeaponRepository)));
        Assert.True(typeof(IGenericRepository<Weapon>).IsAssignableFrom(typeof(WeaponRepository)));
    }

    [Fact]
    public async Task SearchAsync_WithWildcardsCategoryAndManufacturer_EscapesLikeAndBindsParameters()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildWeaponTable(
            new Weapon { WeaponId = 1, Name = "Atlas 100%", Category = "Handguns", Manufacturer = "Northstar Arms", Description = "Compact", ImagePath = "/images/catalog-handgun.svg", CreatedDate = DateTime.UtcNow });

        var results = await repo.SearchAsync(" 100%_test[1] ", "Handguns", "Northstar Arms");

        Assert.Single(results);
        var cmd = db.ExecutedCommands[0];
        Assert.Contains("ESCAPE '\\'", cmd.CommandText);
        Assert.Contains("LOWER([Category]) = LOWER(@Category)", cmd.CommandText);
        Assert.Contains("LOWER([Manufacturer]) = LOWER(@Manufacturer)", cmd.CommandText);
        Assert.Equal(@"%100\%\_test\[1]%", cmd.Parameters["Term"]);
        Assert.Equal("Handguns", cmd.Parameters["Category"]);
        Assert.Equal("Northstar Arms", cmd.Parameters["Manufacturer"]);
    }

    [Fact]
    public async Task SearchAsync_WithNoFilters_OmitsWhereClause()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildWeaponTable();

        var results = await repo.SearchAsync(null, "", "   ");

        Assert.Empty(results);
        Assert.DoesNotContain("WHERE", db.ExecutedCommands[0].CommandText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetByNameAsync_WhenFound_ReturnsWeapon()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildWeaponTable(
            new Weapon { WeaponId = 2, Name = "Atlas Compact", Category = "Handguns", Manufacturer = "Northstar Arms", Description = "Desc", ImagePath = "/images/catalog-handgun.svg", CreatedDate = DateTime.UtcNow });

        var weapon = await repo.GetByNameAsync("  Atlas Compact  ");

        Assert.NotNull(weapon);
        Assert.Equal("Atlas Compact", weapon!.Name);
        Assert.Equal("Atlas Compact", db.ExecutedCommands[0].Parameters["Name"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetByNameAsync_WhenNameIsBlank_ReturnsNullWithoutQueryingDb(string? name)
    {
        var (repo, _, factory) = CreateSut();

        var weapon = await repo.GetByNameAsync(name!);

        Assert.Null(weapon);
        factory.Verify(f => f.CreateConnection(), Times.Never);
    }

    [Fact]
    public async Task GetDistinctCategoriesAsync_ReturnsOrderedCategories()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) =>
        {
            var table = MockDbConnection.CreateTable(("Category", typeof(string)));
            table.Rows.Add("Handguns");
            table.Rows.Add("Rifles");
            return table;
        };

        var categories = await repo.GetDistinctCategoriesAsync();

        Assert.Equal(["Handguns", "Rifles"], categories);
        Assert.Contains("SELECT DISTINCT [Category]", db.ExecutedCommands[0].CommandText);
    }

    [Fact]
    public async Task GetDistinctManufacturersAsync_ReturnsManufacturers()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) =>
        {
            var table = MockDbConnection.CreateTable(("Manufacturer", typeof(string)));
            table.Rows.Add("Meridian Sporting");
            table.Rows.Add("Northstar Arms");
            return table;
        };

        var manufacturers = await repo.GetDistinctManufacturersAsync();

        Assert.Equal(["Meridian Sporting", "Northstar Arms"], manufacturers);
        Assert.Contains("SELECT DISTINCT [Manufacturer]", db.ExecutedCommands[0].CommandText);
    }

    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(5, 5)]
    [InlineData(500, 100)]
    public async Task GetRecentAsync_ClampsRequestedCountBetween1And100(int requested, int expected)
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildWeaponTable();

        await repo.GetRecentAsync(requested);

        Assert.Equal(expected, db.ExecutedCommands[0].Parameters["Count"]);
        Assert.Contains("SELECT TOP (@Count)", db.ExecutedCommands[0].CommandText);
    }

    [Fact]
    public async Task GetCountAsync_ReturnsScalarCount()
    {
        var (repo, db, _) = CreateSut();
        db.OnScalar = (_, _) => 12;

        var count = await repo.GetCountAsync();

        Assert.Equal(12, count);
        Assert.Contains("SELECT COUNT(1) FROM [dbo].[Weapons];", db.ExecutedCommands[0].CommandText);
    }

    [Fact]
    public async Task GetCategoryCountsAsync_ReturnsCaseInsensitiveDictionary()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) =>
        {
            var table = MockDbConnection.CreateTable(("Name", typeof(string)), ("Total", typeof(int)));
            table.Rows.Add("Handguns", 3);
            table.Rows.Add("Rifles", 2);
            return table;
        };

        var counts = await repo.GetCategoryCountsAsync();

        Assert.Equal(2, counts.Count);
        Assert.Equal(3, counts["handguns"]);
        Assert.Equal(2, counts["RIFLES"]);
    }
}
