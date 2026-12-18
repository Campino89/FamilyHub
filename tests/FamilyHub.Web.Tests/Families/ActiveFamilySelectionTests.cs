using FamilyHub.Web.Services.Auth;
using FamilyHub.Web.Services.Families;
using Microsoft.Extensions.Caching.Memory;

namespace FamilyHub.Web.Tests.Families;

public sealed class ActiveFamilySelectionTests
{
    [Fact]
    public void SelectionIsIndependentPerSession_EvenForSameUser()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sessions = new LocalAuthSessionStore(cache);
        var selections = new ActiveFamilySelectionStore(cache, sessions);
        var login = new AuthLoginResult("person@example.test", "test-token", 3600);
        var first = sessions.Create(login);
        var second = sessions.Create(login);
        var firstFamily = Guid.NewGuid();
        var secondFamily = Guid.NewGuid();

        Assert.Null(selections.Get(first.Id));
        Assert.True(selections.Select(first.Id, firstFamily));
        Assert.True(selections.Select(second.Id, secondFamily));
        Assert.Equal(firstFamily, selections.Get(first.Id));
        Assert.Equal(secondFamily, selections.Get(second.Id));
        selections.Clear(first.Id);
        Assert.Null(selections.Get(first.Id));
        Assert.Equal(secondFamily, selections.Get(second.Id));
    }

    [Fact]
    public void RevokedSessionCannotReadOrSetSelection()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sessions = new LocalAuthSessionStore(cache);
        var selections = new ActiveFamilySelectionStore(cache, sessions);
        var session = sessions.Create(new AuthLoginResult("person@example.test", "test-token", 3600));
        Assert.True(selections.Select(session.Id, Guid.NewGuid()));
        sessions.Remove(session.Id);
        Assert.Null(selections.Get(session.Id));
        Assert.False(selections.Select(session.Id, Guid.NewGuid()));
        Assert.False(selections.Select(null, Guid.NewGuid()));
    }
}
