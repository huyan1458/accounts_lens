using System.Text;
using System.Text.Json;

namespace AccountsLens.Contracts;

/// <summary>
/// PascalCase → SCREAMING_SNAKE_CASE 命名策略。
/// 仅在前一个字符为小写字母或数字时插入下划线，因此连续大写缩写保持为一个词，
/// 例如 OAuthAuthorized → OAUTH_AUTHORIZED、ApiKeyCreated → API_KEY_CREATED，
/// 不会产生 O_AUTH_* 等不兼容值（见 specs/backend/logging-security.md「审计与安全事件受控值」）。
/// </summary>
public sealed class ScreamingSnakeCaseNamingPolicy : JsonNamingPolicy
{
    public static ScreamingSnakeCaseNamingPolicy Instance { get; } = new();

    private ScreamingSnakeCaseNamingPolicy()
    {
    }

    public override string ConvertName(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        var builder = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                if (i > 0 && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1])))
                {
                    builder.Append('_');
                }

                builder.Append(c);
            }
            else
            {
                builder.Append(char.ToUpperInvariant(c));
            }
        }

        return builder.ToString();
    }
}
