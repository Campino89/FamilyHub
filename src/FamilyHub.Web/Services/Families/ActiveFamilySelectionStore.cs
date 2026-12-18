using FamilyHub.Web.Services.Auth;
using Microsoft.Extensions.Caching.Memory;

namespace FamilyHub.Web.Services.Families;

/// <summary>Session-specific UI preference only; never an authorization decision.</summary>
public sealed class ActiveFamilySelectionStore(IMemoryCache cache, LocalAuthSessionStore sessions)
{
    public Guid? Get(string? sessionId)
    {
        var session = sessions.Get(sessionId);
        if (session is null)
            return null;

        return cache.TryGetValue<Guid>(Key(session.Id), out var familyId) ? familyId : null;
    }

    public bool Select(string? sessionId, Guid familyId)
    {
        var session = sessions.Get(sessionId);
        if (session is null || familyId == Guid.Empty)
            return false;

        cache.Set(Key(session.Id), familyId, session.ExpiresUtc);
        return true;
    }

    public void Clear(string? sessionId)
    {
        if (!string.IsNullOrWhiteSpace(sessionId))
            cache.Remove(Key(sessionId));
    }

    private static string Key(string sessionId) => "familyhub-active-family:" + sessionId;
}
