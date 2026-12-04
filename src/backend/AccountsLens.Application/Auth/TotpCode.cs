using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using AccountsLens.Contracts.Vault;

namespace AccountsLens.Application.Auth;

internal static class TotpCode
{
    public static string Compute(ReadOnlySpan<byte> key, long step, TotpAlgorithm algorithm, int digits)
    {
        Span<byte> counter = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = algorithm switch
        {
            TotpAlgorithm.Sha1 => HMACSHA1.HashData(key, counter),
            TotpAlgorithm.Sha256 => HMACSHA256.HashData(key, counter),
            TotpAlgorithm.Sha512 => HMACSHA512.HashData(key, counter),
            _ => throw new CryptographicException("Unsupported stored TOTP algorithm.")
        };

        var offset = hash[^1] & 0x0f;
        var value = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, sizeof(int))) & int.MaxValue;
        CryptographicOperations.ZeroMemory(hash);
        var modulus = digits == 6 ? 1_000_000 : 100_000_000;
        return (value % modulus).ToString($"D{digits}", CultureInfo.InvariantCulture);
    }
}
