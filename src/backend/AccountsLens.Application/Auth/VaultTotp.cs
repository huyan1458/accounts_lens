using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using AccountsLens.Contracts.Vault;

namespace AccountsLens.Application.Auth;

internal static class VaultTotp
{
    public static bool IsValidSecret(string? value)
    {
        var key = Decode(value);
        if (key is null)
        {
            return false;
        }

        CryptographicOperations.ZeroMemory(key);
        return true;
    }

    public static VaultTotpCode Generate(TotpCredential credential, DateTimeOffset now)
    {
        var key = Decode(credential.Secret) ?? throw new CryptographicException("Invalid stored TOTP secret.");
        var step = now.ToUnixTimeSeconds() / credential.PeriodSeconds;
        Span<byte> counter = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);

        byte[] hash;
        try
        {
            hash = credential.Algorithm switch
            {
                TotpAlgorithm.Sha1 => HMACSHA1.HashData(key, counter),
                TotpAlgorithm.Sha256 => HMACSHA256.HashData(key, counter),
                TotpAlgorithm.Sha512 => HMACSHA512.HashData(key, counter),
                _ => throw new CryptographicException("Unsupported stored TOTP algorithm.")
            };
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }

        var offset = hash[^1] & 0x0f;
        var value = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, sizeof(int))) & int.MaxValue;
        CryptographicOperations.ZeroMemory(hash);
        var modulus = credential.Digits == 6 ? 1_000_000 : 100_000_000;
        var code = (value % modulus).ToString($"D{credential.Digits}", CultureInfo.InvariantCulture);
        return new VaultTotpCode(code, DateTimeOffset.FromUnixTimeSeconds((step + 1) * credential.PeriodSeconds));
    }

    private static byte[]? Decode(string? value)
    {
        if (value is null || value.Length > 256)
        {
            return null;
        }

        var characters = value.AsSpan().TrimEnd('=');
        var byteCount = characters.Length * 5 / 8;
        var padding = value.Length - characters.Length;
        var requiredPadding = (8 - characters.Length % 8) % 8;
        if (byteCount < 16 || characters.Length != (byteCount * 8 + 4) / 5 ||
            (padding != 0 && padding != requiredPadding))
        {
            return null;
        }

        var result = new byte[byteCount];
        var bits = 0;
        var accumulator = 0;
        var index = 0;
        foreach (var character in characters)
        {
            var symbol = character switch
            {
                >= 'A' and <= 'Z' => character - 'A',
                >= 'a' and <= 'z' => character - 'a',
                >= '2' and <= '7' => character - '2' + 26,
                _ => -1
            };
            if (symbol < 0)
            {
                CryptographicOperations.ZeroMemory(result);
                return null;
            }

            accumulator = (accumulator << 5) | symbol;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                result[index++] = (byte)(accumulator >> bits);
                accumulator &= (1 << bits) - 1;
            }
        }

        if (accumulator == 0)
        {
            return result;
        }

        CryptographicOperations.ZeroMemory(result);
        return null;
    }
}
