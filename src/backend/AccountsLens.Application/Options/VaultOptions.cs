using System.Text.RegularExpressions;

namespace AccountsLens.Application.Options;

public sealed partial class VaultOptions
{
    public const string SectionName = "Vault";

    public string? ActiveKeyId { get; init; }

    public Dictionary<string, string> Keys { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public bool HasValidKeys()
    {
        if (ActiveKeyId is null && Keys.Count == 0)
        {
            return true;
        }

        return ActiveKeyId is not null && Keys.ContainsKey(ActiveKeyId) &&
            Keys.All(entry => KeyIdPattern().IsMatch(entry.Key) && IsKey(entry.Value));
    }

    private static bool IsKey(string value)
    {
        Span<byte> buffer = stackalloc byte[32];
        try
        {
            return Convert.TryFromBase64String(value, buffer, out var length) && length == buffer.Length;
        }
        finally
        {
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(buffer);
        }
    }

    [GeneratedRegex(@"\A[a-zA-Z0-9_-]{1,64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex KeyIdPattern();
}
