using System.Data;
using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Implementations;
using ARMSGUARD.Repositories.Interfaces;
using ARMSGUARD.Tests.Fakes;
using Moq;

namespace ARMSGUARD.Tests.Repositories;

public sealed class MarketplaceEnquiryRepositoryTests
{
    private static (MarketplaceEnquiryRepository Repo, MockDbConnection Db, Mock<IDbConnectionFactory> Factory) CreateSut()
    {
        var db = new MockDbConnection();
        var factory = new Mock<IDbConnectionFactory>();
        factory.Setup(f => f.CreateConnection()).Returns(db);
        var repo = new MarketplaceEnquiryRepository(factory.Object, new MarketplaceEnquiryDapperEntityMap());
        return (repo, db, factory);
    }

    private static DataTable BuildEnquiryTable(params MarketplaceEnquiry[] enquiries)
    {
        var table = MockDbConnection.CreateTable(
            ("EnquiryId", typeof(int)),
            ("ItemName", typeof(string)),
            ("RequesterEmail", typeof(string)),
            ("Status", typeof(string)),
            ("CreatedDate", typeof(DateTime)));

        foreach (var e in enquiries)
        {
            table.Rows.Add(e.EnquiryId, e.ItemName, e.RequesterEmail, e.Status, e.CreatedDate);
        }

        return table;
    }

    [Fact]
    public void MarketplaceEnquiryRepository_InheritsFromGenericDapperRepository()
    {
        Assert.Equal(typeof(DapperRepository<MarketplaceEnquiry>), typeof(MarketplaceEnquiryRepository).BaseType);
        Assert.True(typeof(IGenericRepository<MarketplaceEnquiry>).IsAssignableFrom(typeof(IMarketplaceEnquiryRepository)));
        Assert.True(typeof(IGenericRepository<MarketplaceEnquiry>).IsAssignableFrom(typeof(MarketplaceEnquiryRepository)));
    }

    [Fact]
    public async Task InheritedCrud_AddAndUpdate_WorkThroughEnquiryRepository()
    {
        var (repo, db, _) = CreateSut();
        db.OnScalar = (_, _) => 15;
        db.OnNonQuery = (_, _) => 1;

        var id = await repo.AddAsync(new MarketplaceEnquiry
        {
            ItemName = "Atlas Compact",
            RequesterEmail = "member@example.com",
            Status = MarketplaceEnquiryStatuses.Submitted,
            CreatedDate = DateTime.UtcNow
        });

        var updated = await repo.UpdateAsync(new MarketplaceEnquiry
        {
            EnquiryId = id,
            Status = MarketplaceEnquiryStatuses.Responded
        });

        Assert.Equal(15, id);
        Assert.True(updated);
        Assert.Equal(2, db.ExecutedCommands.Count);
        Assert.Contains("INSERT INTO [dbo].[MarketplaceEnquiries]", db.ExecutedCommands[0].CommandText);
        Assert.Contains("UPDATE [dbo].[MarketplaceEnquiries] SET [Status] = @Status", db.ExecutedCommands[1].CommandText);
    }

    [Fact]
    public async Task GetByRequesterEmailAsync_ReturnsMatchingEnquiries()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildEnquiryTable(
            new MarketplaceEnquiry { EnquiryId = 1, ItemName = "Atlas Compact", RequesterEmail = "user@armsguard.test", Status = "Submitted", CreatedDate = DateTime.UtcNow });

        var list = await repo.GetByRequesterEmailAsync("  user@armsguard.test ");

        Assert.Single(list);
        Assert.Equal("user@armsguard.test", db.ExecutedCommands[0].Parameters["Email"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetByRequesterEmailAsync_WhenBlank_ReturnsEmptyWithoutQueryingDb(string? email)
    {
        var (repo, _, factory) = CreateSut();

        var list = await repo.GetByRequesterEmailAsync(email!);

        Assert.Empty(list);
        factory.Verify(f => f.CreateConnection(), Times.Never);
    }

    [Fact]
    public async Task GetByStatusAsync_WhenStatusProvided_FiltersByStatus()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildEnquiryTable(
            new MarketplaceEnquiry { EnquiryId = 4, ItemName = "Legacy 1874", RequesterEmail = "a@b.com", Status = "Under Review", CreatedDate = DateTime.UtcNow });

        var list = await repo.GetByStatusAsync("Under Review");

        Assert.Single(list);
        Assert.Contains("WHERE [Status] = @Status", db.ExecutedCommands[0].CommandText);
        Assert.Equal("Under Review", db.ExecutedCommands[0].Parameters["Status"]);
    }

    [Fact]
    public async Task GetByStatusAsync_WhenStatusBlank_FallsBackToGetAllAsync()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildEnquiryTable();

        await repo.GetByStatusAsync("   ");

        Assert.Contains("ORDER BY [EnquiryId];", db.ExecutedCommands[0].CommandText);
        Assert.DoesNotContain("WHERE", db.ExecutedCommands[0].CommandText, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(5, 5)]
    [InlineData(250, 100)]
    public async Task GetRecentAsync_ClampsCount(int requested, int expected)
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) => BuildEnquiryTable();

        await repo.GetRecentAsync(requested);

        Assert.Equal(expected, db.ExecutedCommands[0].Parameters["Count"]);
    }

    [Fact]
    public async Task GetPendingCountAsync_QueriesSubmittedAndUnderReviewStatuses()
    {
        var (repo, db, _) = CreateSut();
        db.OnScalar = (_, _) => 4;

        var pending = await repo.GetPendingCountAsync();

        Assert.Equal(4, pending);
        var cmd = db.ExecutedCommands[0];
        Assert.Equal(MarketplaceEnquiryStatuses.Submitted, cmd.Parameters["Submitted"]);
        Assert.Equal(MarketplaceEnquiryStatuses.UnderReview, cmd.Parameters["UnderReview"]);
    }

    [Fact]
    public async Task GetStatusCountsAsync_ReturnsBreakdownDictionary()
    {
        var (repo, db, _) = CreateSut();
        db.OnQuery = (_, _) =>
        {
            var table = MockDbConnection.CreateTable(("Name", typeof(string)), ("Total", typeof(int)));
            table.Rows.Add("Submitted", 2);
            table.Rows.Add("Responded", 5);
            return table;
        };

        var counts = await repo.GetStatusCountsAsync();

        Assert.Equal(2, counts["Submitted"]);
        Assert.Equal(5, counts["Responded"]);
    }
}
