using System.Buffers.Binary;
using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Text;

namespace AccountsLens.Application.Domain;

internal static class SshKeyFormat
{
    public static string? Fingerprint(string publicKey, string privateKey)
    {
        if (!TryReadPublicKey(publicKey, out var publicBlob) || !MatchesPrivateKey(publicBlob, privateKey))
        {
            return null;
        }

        return "SHA256:" + Convert.ToBase64String(SHA256.HashData(publicBlob)).TrimEnd('=');
    }

    private static bool TryReadPublicKey(string text, out ReadOnlySpan<byte> blob)
    {
        blob = default;
        var line = text.AsSpan().Trim();
        var separator = line.IndexOfAny(' ', '\t');
        if (separator <= 0 || line.ContainsAny('\r', '\n', '\0'))
        {
            return false;
        }

        var algorithm = line[..separator];
        var fields = line[(separator + 1)..].TrimStart();
        var comment = fields.IndexOfAny(' ', '\t');
        var encoded = comment < 0 ? fields : fields[..comment];
        var decoded = new byte[encoded.Length / 4 * 3 + 3];
        if (!Convert.TryFromBase64Chars(encoded, decoded, out var length))
        {
            return false;
        }

        blob = decoded.AsSpan(0, length);
        var data = blob;
        return ReadString(ref data, out var wireAlgorithm) && data.Length > 4
            && wireAlgorithm.Length <= 128
            && algorithm.SequenceEqual(Encoding.ASCII.GetString(wireAlgorithm))
            && (algorithm.StartsWith("ssh-", StringComparison.Ordinal)
                || algorithm.StartsWith("ecdsa-", StringComparison.Ordinal)
                || algorithm.StartsWith("sk-", StringComparison.Ordinal));
    }

    private static bool MatchesPrivateKey(ReadOnlySpan<byte> publicBlob, string text)
    {
        var pem = text.AsSpan().Trim();
        if (!PemEncoding.TryFind(pem, out var fields) || fields.Location.GetOffsetAndLength(pem.Length) != (0, pem.Length))
        {
            return false;
        }

        var label = pem[fields.Label];
        if (label is not ("OPENSSH PRIVATE KEY" or "PRIVATE KEY" or "ENCRYPTED PRIVATE KEY"
            or "RSA PRIVATE KEY" or "EC PRIVATE KEY" or "DSA PRIVATE KEY"))
        {
            return false;
        }

        var binary = new byte[fields.DecodedDataLength];
        try
        {
            if (!Convert.TryFromBase64Chars(pem[fields.Base64Data], binary, out var length))
            {
                return false;
            }

            var data = binary.AsSpan(0, length);
            return label.SequenceEqual("OPENSSH PRIVATE KEY")
                ? MatchesOpenSshPublicKey(data, publicBlob)
                : AsnDecoder.TryReadEncodedValue(data, AsnEncodingRules.DER, out var tag, out _, out var contentLength,
                    out var consumed) && tag == Asn1Tag.Sequence && contentLength > 0 && consumed == length;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(binary);
        }
    }

    // The OpenSSH container stores the public blob outside its protected private section.
    private static bool MatchesOpenSshPublicKey(ReadOnlySpan<byte> data, ReadOnlySpan<byte> publicBlob)
    {
        var magic = "openssh-key-v1\0"u8;
        if (!data.StartsWith(magic))
        {
            return false;
        }

        data = data[magic.Length..];
        return ReadString(ref data, out var cipher) && !cipher.IsEmpty
            && ReadString(ref data, out var kdf) && !kdf.IsEmpty
            && ReadString(ref data, out _)
            && ReadUInt32(ref data, out var keyCount) && keyCount == 1
            && ReadString(ref data, out var embeddedPublicKey) && embeddedPublicKey.SequenceEqual(publicBlob)
            && ReadString(ref data, out var privateBlock) && !privateBlock.IsEmpty;
    }

    private static bool ReadString(ref ReadOnlySpan<byte> data, out ReadOnlySpan<byte> value)
    {
        value = default;
        if (!ReadUInt32(ref data, out var length) || length > data.Length)
        {
            return false;
        }

        value = data[..(int)length];
        data = data[(int)length..];
        return true;
    }

    private static bool ReadUInt32(ref ReadOnlySpan<byte> data, out uint value)
    {
        if (!BinaryPrimitives.TryReadUInt32BigEndian(data, out value))
        {
            return false;
        }

        data = data[sizeof(uint)..];
        return true;
    }
}
