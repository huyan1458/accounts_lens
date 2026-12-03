using System.Text.Json;
using System.Text.Json.Serialization;

namespace AccountsLens.Contracts;

/// <summary>
/// HTTP API 与前端契约生成器共用的枚举/JSON 序列化配置（specs/backend/api-design.md「枚举 JSON 契约」）。
/// 属性名 camelCase、忽略 null；普通契约枚举 camelCase，ErrorCode 等枚举通过
/// <see cref="ScreamingSnakeCaseEnumConverter{TEnum}"/> 特性使用 SCREAMING_SNAKE_CASE。
/// 抽取或调整配置不得改变现有 API 字符串值。
/// </summary>
public static class ContractJson
{
    /// <summary>
    /// 独立的共享实例（如 envelope 的离线序列化）。ASP.NET 管道请通过
    /// <see cref="Apply"/> 应用到 HttpJsonOptions。
    /// </summary>
    public static JsonSerializerOptions Options { get; } = Create();

    public static void Apply(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.PropertyNameCaseInsensitive = true;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        // 具体枚举转换器必须排在通用 camelCase 枚举转换器之前：枚举类型上的
        // JsonConverter 特性会被 Converters 列表中的通用 JsonStringEnumConverter 抢先命中，
        // 只有列表顺序能保证 ErrorCode 使用 SCREAMING_SNAKE_CASE。
        options.Converters.Add(new ScreamingSnakeCaseEnumConverter<ErrorCode>());
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase,
            allowIntegerValues: false));
    }

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Apply(options);
        return options;
    }
}
