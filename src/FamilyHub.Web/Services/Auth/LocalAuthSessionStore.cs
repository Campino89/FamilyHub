using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;

namespace FamilyHub.Web.Services.Auth;

public sealed class LocalAuthSessionStore(IMemoryCache cache)
{
    public const string SessionClaim = "familyhub_session";

    public LocalAuthSession Create(AuthLoginResult login)
    {
        ArgumentNullException.ThrowIfNull(login);
        if (login.ExpiresIn <= 0 || string.IsNullOrWhiteSpace(login.AccessToken) ||
            string.IsNullOrWhiteSpace(login.Email))
            throw new ArgumentException("Invalid login response.", nameof(login));

        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var expires = DateTimeOffset.UtcNow.AddSeconds(Math.Min(login.ExpiresIn, 3600));
        var session = new LocalAuthSession(id, login.Email, login.AccessToken, expires);
        cache.Set(Key(id), session, expires);
        return session;
    }

    public LocalAuthSession? Get(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        return cache.TryGetValue<LocalAuthSession>(Key(id), out var session) &&
               session is not null && session.ExpiresUtc > DateTimeOffset.UtcNow
            ? session : null;
    }

    public void Remove(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
            cache.Remove(Key(id));
    }

    private static string Key(string id) => "familyhub-auth:" + id;
}

// Server memory only; the browser receives an encrypted cookie with the session ID.
public sealed record LocalAuthSession(string Id, string Email, string AccessToken, DateTimeOffset ExpiresUtc)
{
    public override string ToString() => nameof(LocalAuthSession);
}
