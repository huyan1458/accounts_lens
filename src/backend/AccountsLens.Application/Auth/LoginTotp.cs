using System.Runtime.InteropServices;
using System.Security.Cryptography;
using AccountsLens.Contracts.Vault;

namespace AccountsLens.Application.Auth;

internal static class LoginTotp
{
    public const int PeriodSeconds = 30;
    public const int SecretBytes = 20;

    public static long? Match(byte[] secret, string code, DateTimeOffset now)
    {
        var current = now.ToUnixTimeSeconds() / PeriodSeconds;
        if (Matches(secret, code, current)) return current;
        if (Matches(secret, code, current - 1)) return current - 1;
        if (Matches(secret, code, current + 1)) return current + 1;
        return null;
    }

    private static bool Matches(byte[] secret, string code, long step)
    {
        var expected = TotpCode.Compute(secret, step, TotpAlgorithm.Sha1, 6);
        return CryptographicOperations.FixedTimeEquals(
            MemoryMarshal.AsBytes(code.AsSpan()), MemoryMarshal.AsBytes(expected.AsSpan()));
    }

    public static string EncodeSecret(ReadOnlySpan<byte> secret)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        // Login seeds are twenty bytes, so Base32 has exactly thirty-two characters and no padding.
        Span<char> result = stackalloc char[SecretBytes * 8 / 5];
        for (var index = 0; index < result.Length; index++)
        {
            var bit = index * 5;
            var offset = bit / 8;
            var shift = bit % 8;
            var pair = (secret[offset] << 8) | (offset + 1 < secret.Length ? secret[offset + 1] : 0);
            result[index] = alphabet[(pair >> (11 - shift)) & 31];
        }

        return new string(result);
    }
}
