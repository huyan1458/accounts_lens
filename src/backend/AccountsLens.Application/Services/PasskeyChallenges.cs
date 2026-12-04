using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Persistence.Caching;
using AccountsLens.Contracts.Auth;

namespace AccountsLens.Application.Services;

internal enum PasskeyPurpose { Login, Unlock, Register }

internal sealed class PasskeyChallenges(ICacheRepository cache, ICurrentUser current)
{
    internal sealed record Challenge(string Options, string? Name);
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private string Key(PasskeyPurpose purpose, Guid id)
    {
        var prefix = $"passkey:{purpose}:{id:N}";
        if (purpose == PasskeyPurpose.Login) return prefix;
        var session = current.SessionId ?? throw new InvalidOperationException("Session required.");
        return $"{prefix}:{current.UserId:N}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(session)))}";
    }

    public async Task<PasskeyOptions> IssueAsync(PasskeyPurpose purpose, string options, string? name = null)
    {
        var id = Guid.NewGuid();
        await cache.SetAsync(Key(purpose, id), new Challenge(options, name), Lifetime);
        return new PasskeyOptions(id, JsonSerializer.Deserialize<JsonElement>(options));
    }

    public async Task<Challenge?> TakeAsync(PasskeyPurpose purpose, Guid id)
    {
        var key = Key(purpose, id);
        var value = await cache.GetAsync<Challenge>(key);
        return value != null && await cache.CompareExchangeAsync(key, value, null, Lifetime) ? value : null;
    }
}
