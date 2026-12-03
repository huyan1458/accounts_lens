using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AccountsLens.Application.Api;
using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence.Models;
using Microsoft.Extensions.Options;

namespace AccountsLens.Application.Persistence;

internal sealed class VaultCryptography(IOptions<VaultOptions> options)
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly string? _activeKeyId = options.Value.ActiveKeyId;
    private readonly Dictionary<string, byte[]> _keys = options.Value.Keys.ToDictionary(
        entry => entry.Key, entry => Convert.FromBase64String(entry.Value), StringComparer.OrdinalIgnoreCase);

    public bool Available => _activeKeyId is not null;

    public (string KeyId, byte[] Payload) Protect(ReadOnlySpan<byte> plaintext, string context)
    {
        var keyId = _activeKeyId ?? throw VaultErrors.Unavailable();
        var payload = new byte[NonceSize + plaintext.Length + TagSize];
        var nonce = payload.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_keys[keyId], TagSize);
        aes.Encrypt(nonce, plaintext, payload.AsSpan(NonceSize, plaintext.Length),
            payload.AsSpan(NonceSize + plaintext.Length), Encoding.UTF8.GetBytes(context));
        return (keyId, payload);
    }

    public byte[] Unprotect(string keyId, byte[] payload, string context)
    {
        if (!_keys.TryGetValue(keyId, out var key))
        {
            throw VaultErrors.Unavailable();
        }

        if (payload.Length < NonceSize + TagSize)
        {
            throw new CryptographicException("Invalid vault ciphertext.");
        }

        var plaintext = new byte[payload.Length - NonceSize - TagSize];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(payload.AsSpan(0, NonceSize), payload.AsSpan(NonceSize, plaintext.Length),
            payload.AsSpan(NonceSize + plaintext.Length), plaintext, Encoding.UTF8.GetBytes(context));
        return plaintext;
    }

    public static string CredentialContext(VaultCredentialVersion version, Guid ownerId) =>
        string.Create(CultureInfo.InvariantCulture,
            $"vault:credential:1:{ownerId:N}:{version.AccountId:N}:{version.Kind}:{version.Id:N}:{version.Revision}");
}
