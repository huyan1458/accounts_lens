using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace AccountsLens.Application.Idempotency;

/// <summary>
/// 幂等指纹与作用域计算（specs/backend/api-design.md「HTTP 幂等请求边界」）：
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
        using var buffer = new MemoryStream();
        try
        {
            await request.Body.CopyToAsync(buffer, request.HttpContext.RequestAborted);
            request.Body.Position = 0;
            return ComputeBuffered(request, buffer.GetBuffer().AsMemory(0, (int)buffer.Length),
                rejectAmbiguousProperties: false, sortQueryValues: false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
        }
    }

    internal static string ComputeBuffered(HttpRequest request, ReadOnlyMemory<byte> body,
        bool rejectAmbiguousProperties, bool sortQueryValues)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hasher.AppendData(Encoding.UTF8.GetBytes(request.PathBase + request.Path));
        hasher.AppendData("\n"u8);
        hasher.AppendData(Encoding.UTF8.GetBytes(NormalizeQuery(request, sortQueryValues)));
        hasher.AppendData("\n"u8);
        hasher.AppendData(Encoding.UTF8.GetBytes(request.ContentType ?? string.Empty));
        hasher.AppendData("\n"u8);
        AppendBody(hasher, request.ContentType, body, rejectAmbiguousProperties);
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

    /// <summary>
    /// 通用请求保留同键值顺序。凭据库按值排序以兼容已持久化的写入回执。
    /// </summary>
    private static string NormalizeQuery(HttpRequest request, bool sortQueryValues)
    {
        var pairs = request.Query
            .SelectMany(q => q.Value.Select(value => (Key: q.Key, Value: value ?? string.Empty)))
            .OrderBy(pair => pair.Key, StringComparer.Ordinal);
        if (sortQueryValues)
        {
            pairs = pairs.ThenBy(pair => pair.Value, StringComparer.Ordinal);
        }

        return string.Join('&', pairs.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
    }

    private static void AppendBody(IncrementalHash hasher, string? contentType, ReadOnlyMemory<byte> body,
        bool rejectAmbiguousProperties)
    {
        if (body.IsEmpty || contentType?.Contains("json", StringComparison.OrdinalIgnoreCase) != true)
        {
            hasher.AppendData(body.Span);
            return;
        }

        var output = new ArrayBufferWriter<byte>();
        try
        {
            using var document = JsonDocument.Parse(body);
            using (var writer = new Utf8JsonWriter(output))
            {
                WriteCanonical(document.RootElement, writer, rejectAmbiguousProperties);
            }

            hasher.AppendData(output.WrittenSpan);
        }
        catch (JsonException)
        {
            hasher.AppendData(body.Span);
        }
        finally
        {
            output.Clear();
        }
    }

    private static void WriteCanonical(JsonElement element, Utf8JsonWriter writer, bool rejectAmbiguousProperties)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                // Binding is case-insensitive. Canonical ordering must not hide which value was supplied last.
                var names = rejectAmbiguousProperties ? new HashSet<string>(StringComparer.OrdinalIgnoreCase) : null;
                foreach (var property in element.EnumerateObject()
                             .OrderBy(property => property.Name, StringComparer.Ordinal))
                {
                    if (names is not null && !names.Add(property.Name))
                    {
                        throw new BadHttpRequestException("Duplicate JSON property.");
                    }

                    writer.WritePropertyName(property.Name);
                    WriteCanonical(property.Value, writer, rejectAmbiguousProperties);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteCanonical(item, writer, rejectAmbiguousProperties);
                }

                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}
