using System.Text.Json.Serialization;

namespace AccountsLens.Contracts;

/// <summary>
/// 以 SCREAMING_SNAKE_CASE 序列化枚举的转换器，供契约枚举通过
/// [JsonConverter(typeof(ScreamingSnakeCaseEnumConverter&lt;TEnum&gt;))] 显式声明。
/// 带 <see cref="JsonStringEnumMemberNameAttribute"/> 显式名称的成员保留原值，不参与命名策略转换。
/// </summary>
public sealed class ScreamingSnakeCaseEnumConverter<TEnum>()
    : JsonStringEnumConverter<TEnum>(ScreamingSnakeCaseNamingPolicy.Instance, allowIntegerValues: false)
    where TEnum : struct, Enum;
