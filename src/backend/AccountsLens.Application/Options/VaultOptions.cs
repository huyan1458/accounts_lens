using System.Security.Cryptography;

namespace AccountsLens.Application.Options;

public sealed class VaultOptions
{
    public const string SectionName = "Vault";

    public string? Key { get; init; }

    public bool HasValidKey()
    {
        if (Key is null)
        {
            return true;
        }

        Span<byte> buffer = stackalloc byte[32];
        try
        {
            return Convert.TryFromBase64String(Key, buffer, out var length) && length == buffer.Length;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }
}
