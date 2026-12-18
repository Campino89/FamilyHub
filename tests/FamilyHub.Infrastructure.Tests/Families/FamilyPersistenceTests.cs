using FamilyHub.Domain.Families;
using FamilyHub.Infrastructure.Data;
using FamilyHub.Infrastructure.Families;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FamilyHub.Infrastructure.Tests.Families;

public sealed class FamilyPersistenceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly DbContextOptions<FamilyHubDbContext> _options;

    public FamilyPersistenceTests()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<FamilyHubDbContext>()
            .UseSqlite(_connection)
            .Options;
        using var db = CreateContext();
        db.Database.EnsureCreated();
    }

    private FamilyHubDbContext CreateContext() => new(_options);

    [Fact]
    public async Task SaveNewFamily_PersistsOwnerAndMembers()
    {
        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var family = new Family("Test", owner);
        family.AddMember(member);

        await using (var db = CreateContext())
            await new FamilyRepository(db).SaveAsync(family);

        await using (var db = CreateContext())
        {
            var loaded = Assert.IsType<Family>(await new FamilyRepository(db).GetAsync(family.Id));
            Assert.Equal("Test", loaded.Name);
            Assert.Equal(owner, loaded.OwnerUserId);
            Assert.True(loaded.ContainsMember(member));
            Assert.Equal(2, loaded.Members.Count);
            Assert.Equal(2, await db.FamilyMembers.CountAsync());
        }
    }

    [Fact]
    public async Task Get_MissingFamily_ReturnsNull()
    {
        await using var db = CreateContext();
        Assert.Null(await new FamilyRepository(db).GetAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetForUser_FiltersMembership()
    {
        var user = Guid.NewGuid();
        var other = Guid.NewGuid();
        var owned = new Family("Owned", user);
        var joined = new Family("Joined", other);
        joined.AddMember(user);
        var unrelated = new Family("Unrelated", other);
        await using (var db = CreateContext())
        {
            var repository = new FamilyRepository(db);
            await repository.SaveAsync(owned);
            await repository.SaveAsync(joined);
            await repository.SaveAsync(unrelated);
        }
        await using (var db = CreateContext())
        {
            var repository = new FamilyRepository(db);
            var results = await repository.GetForUserAsync(user);
            Assert.Equal(2, results.Count);
            Assert.Contains(results, x => x.Id == owned.Id);
            Assert.Contains(results, x => x.Id == joined.Id);
            Assert.DoesNotContain(results, x => x.Id == unrelated.Id);
            Assert.Empty(await repository.GetForUserAsync(Guid.NewGuid()));
        }
    }

    [Fact]
    public async Task RenameAndAddMember_PersistAcrossContexts()
    {
        var family = new Family("Original", Guid.NewGuid());
        var member = Guid.NewGuid();
        await using (var db = CreateContext())
            await new FamilyRepository(db).SaveAsync(family);

        await using (var db = CreateContext())
        {
            var repository = new FamilyRepository(db);
            var loaded = Assert.IsType<Family>(await repository.GetAsync(family.Id));
            loaded.Rename("Renamed");
            Assert.True(loaded.AddMember(member));
            Assert.False(loaded.AddMember(member));
            await repository.SaveAsync(loaded);
        }
        await using (var db = CreateContext())
        {
            var loaded = Assert.IsType<Family>(await new FamilyRepository(db).GetAsync(family.Id));
            Assert.Equal("Renamed", loaded.Name);
            Assert.True(loaded.ContainsMember(member));
            Assert.Equal(2, loaded.Members.Count);
        }
    }

    [Fact]
    public async Task TransferOwnershipAndRemoveFormerOwner_PersistsChanges()
    {
        var originalOwner = Guid.NewGuid();
        var nextOwner = Guid.NewGuid();
        var family = new Family("Test", originalOwner);
        family.AddMember(nextOwner);
        await using (var db = CreateContext())
            await new FamilyRepository(db).SaveAsync(family);

        await using (var db = CreateContext())
        {
            var repository = new FamilyRepository(db);
            var loaded = Assert.IsType<Family>(await repository.GetAsync(family.Id));
            loaded.TransferOwnership(nextOwner);
            await repository.SaveAsync(loaded);
        }
        await using (var db = CreateContext())
        {
            var repository = new FamilyRepository(db);
            var loaded = Assert.IsType<Family>(await repository.GetAsync(family.Id));
            Assert.Equal(nextOwner, loaded.OwnerUserId);
            Assert.False(loaded.IsOwner(originalOwner));
            Assert.True(loaded.RemoveMember(originalOwner));
            await repository.SaveAsync(loaded);
        }
        await using (var db = CreateContext())
        {
            var loaded = Assert.IsType<Family>(await new FamilyRepository(db).GetAsync(family.Id));
            Assert.Equal(nextOwner, Assert.Single(loaded.Members).UserId);
            Assert.Equal(1, await db.FamilyMembers.CountAsync());
        }
    }

    [Fact]
    public async Task Save_RejectsDetachedExistingFamily()
    {
        var family = new Family("Test", Guid.NewGuid());
        await using (var db = CreateContext())
            await new FamilyRepository(db).SaveAsync(family);
        await using (var db = CreateContext())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                new FamilyRepository(db).SaveAsync(family));
            Assert.Equal(1, await db.Families.CountAsync());
        }
    }

    public void Dispose() => _connection.Dispose();
}
