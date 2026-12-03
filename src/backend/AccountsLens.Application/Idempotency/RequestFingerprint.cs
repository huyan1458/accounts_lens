using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace AccountsLens.Application.Idempotency;

/// <summary>
/// 幂等指纹与作用域计算（specs/backend/architecture.md「HTTP 幂等请求边界」）：
/// 指纹 = SHA-256(实际路径含 PathBase + 规范化查询 + Content-Type + 规范化正文)；
/// 作用域 = SHA-256(操作者 + 方法 + 路由模板 + Idempotency-Key)。
/// JSON 正文规范化：对象属性递归按名字排序、忽略空白，使语义相同的正文指纹一致；
/// 非 JSON 或解析失败的正文按原始字节参与。返回哈希而非原文，避免敏感值落 Redis。
/// </summary>
public static class RequestFingerprint
{
    /// <summary>
    /// 计算请求指纹。会启用请求缓冲并读取正文，读取后重置流位置供后续管线使用。
    /// </summary>
    public static async Task<string> ComputeAsync(HttpRequest request)
    {
        request.EnableBuffering();
        var body = await ReadBodyAsync(request);

        var canonicalBody = TryCanonicalizeJson(request.ContentType, body) ?? body;

        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hasher.AppendData(Encoding.UTF8.GetBytes(request.PathBase + request.Path));
        hasher.AppendData("\n"u8);
        hasher.AppendData(Encoding.UTF8.GetBytes(NormalizeQuery(request)));
        hasher.AppendData("\n"u8);
        hasher.AppendData(Encoding.UTF8.GetBytes(request.ContentType ?? string.Empty));
        hasher.AppendData("\n"u8);
        hasher.AppendData(canonicalBody);
        return Base64Url.EncodeToString(hasher.GetHashAndReset());
    }

    /// <summary>
    /// 计算幂等键的存储作用域：同一操作者、HTTP 方法和路由模板下的同一键。
    /// </summary>
    public static string ComputeScope(string actor, string method, string routeTemplate, string key)
    {
        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes($"{actor}\n{method}\n{routeTemplate}\n{key}"));
        return $"idem:{Base64Url.EncodeToString(bytes)}";
    }

    private static async Task<byte[]> ReadBodyAsync(HttpRequest request)
    {
        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer);
        request.Body.Position = 0;
        return buffer.ToArray();
    }

    /// <summary>
    /// 查询参数规范化：按键名再按值序号排序后拼接，使 ?a=1&b=2 与 ?b=2&a=1 等价。
    /// </summary>
    private static string NormalizeQuery(HttpRequest request)
    {
        var pairs = request.Query
            .SelectMany(q => q.Value.Select(value => (Key: q.Key, Value: value ?? string.Empty)))
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ThenBy(pair => pair.Value, StringComparer.Ordinal);
        return string.Join('&', pairs.Select(pair => $"{pair.Key}={pair.Value}"));
    }

    private static byte[]? TryCanonicalizeJson(string? contentType, byte[] body)
    {
        if (body.Length == 0 || contentType?.Contains("json", StringComparison.OrdinalIgnoreCase) != true)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var output = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(output))
            {
                WriteCanonical(document.RootElement, writer);
            }

            return output.WrittenSpan.ToArray();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void WriteCanonical(JsonElement element, Utf8JsonWriter writer)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject()
                             .OrderBy(property => property.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteCanonical(property.Value, writer);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteCanonical(item, writer);
                }

                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}
