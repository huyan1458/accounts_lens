using AccountsLens.Contracts;

namespace AccountsLens.Application.Events;

/// <summary>
/// 事件枚举 → 持久化字符串的统一转换（specs/backend/logging-security.md「审计与安全事件受控值」）：
/// 动作/事件类型/结果为 SCREAMING_SNAKE_CASE（保留连续大写缩写），资源类型为 PascalCase。
/// </summary>
public static class EventNaming
{
    public static string ToScreamingSnakeCase<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        return ScreamingSnakeCaseNamingPolicy.Instance.ConvertName(value.ToString());
    }

    public static string ToPascalCase<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        return value.ToString();
    }
}
