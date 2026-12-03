using System.Security.Cryptography;

namespace AccountsLens.Application.Auth;

/// <summary>
/// PBKDF2-SHA256 密码哈希。格式：pbkdf2-sha256$&lt;iterations&gt;$&lt;salt-b64&gt;$&lt;hash-b64&gt;，
/// 版本化前缀允许未来调整算法与参数。比较使用恒定时间算法；
/// 用户不存在时调用方应使用 <see cref="DummyHash"/> 做哑校验以抹平时序差异。
/// </summary>
public static class PasswordHasher
{
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private const string Algorithm = "pbkdf2-sha256";

    /// <summary>
    /// 格式合法的哑哈希，用于用户不存在时的等时校验；任何密码都无法通过它验证。
    /// </summary>
    public static string DummyHash { get; } = $"{Algorithm}${Iterations}$" +
                                              $"{Convert.ToBase64String(new byte[SaltSize])}" +
                                              $"${Convert.ToBase64String(new byte[KeySize])}";

    public static string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"{Algorithm}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    public static bool Verify(string password, string passwordHash)
    {
        var parts = passwordHash.Split('$');
        if (parts is not [Algorithm, var iterationsText, var saltText, var keyText] ||
            !int.TryParse(iterationsText, out var iterations) || iterations <= 0)
        {
            return false;
        }

        byte[] salt;
        byte[] expectedKey;
        try
        {
            salt = Convert.FromBase64String(saltText);
            expectedKey = Convert.FromBase64String(keyText);
        }
        catch (FormatException)
        {
            return false;
        }

        var actualKey = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256,
            expectedKey.Length);
        return CryptographicOperations.FixedTimeEquals(actualKey, expectedKey);
    }
}