using System.Net;
using AccountsLens.Application.Api;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence.Caching;
using AccountsLens.Contracts;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace AccountsLens.Application.Idempotency;

/// <summary>
/// Idempotency-Key 幂等边界（specs/backend/architecture.md「HTTP 幂等请求边界」）。仅处理携带 Idempotency-Key 的
/// /api/ 状态变更请求；其余请求直接放行。
///
/// 流程：按（操作者 + 方法 + 路由模板 + 键）定位记录——
/// 已完成记录：指纹一致重放原响应（含 Set-Cookie / Cache-Control），不一致 409 IDEMPOTENCY_KEY_REUSED；
/// 无记录：抢分布式锁占位执行，仅 2xx 且未超限的响应入库供重放；
/// 失败/异常不占键，客户端可用同键安全重试；并发同键在执行中返回 409 IDEMPOTENCY_KEY_IN_PROGRESS。
/// 注册顺序须在认证授权之后（依赖操作者身份与路由模板）。
/// </summary>
public sealed class IdempotencyMiddleware(RequestDelegate next)
{
    public sealed class Bypass;

    public const string HeaderName = "Idempotency-Key";

    public const string ReplayedHeaderName = "Idempotency-Replayed";

    private const int MaxKeyLength = 200;

    private static readonly HashSet<string> UnsafeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete
    };

    public async Task InvokeAsync(HttpContext context, ICacheRepository cache,
        ICurrentUser currentUser, IOptions<IdempotencyOptions> options,
        ILogger<IdempotencyMiddleware> logger)
    {
        var key = context.Request.Headers[HeaderName].ToString();
        if (context.GetEndpoint()?.Metadata.GetMetadata<Bypass>() is not null ||
            string.IsNullOrWhiteSpace(key) || !UnsafeMethods.Contains(context.Request.Method) ||
            !context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        if (key.Length > MaxKeyLength)
        {
            await ApiResults.WriteErrorAsync(context, HttpStatusCode.BadRequest,
                ErrorCode.InvalidRequest, $"Idempotency-Key 长度不能超过 {MaxKeyLength} 字符");
            return;
        }

        var fingerprint = await RequestFingerprint.ComputeAsync(context.Request);
        var routeTemplate = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ??
                            context.Request.Path.Value ?? string.Empty;
        var actor = currentUser.UserId?.ToString() ?? "anonymous";
        var scope = RequestFingerprint.ComputeScope(actor, context.Request.Method, routeTemplate, key);
        var lockKey = scope + ":lock";
        var lockTtl = TimeSpan.FromSeconds(options.Value.InProgressLockSeconds);

        var existing = await cache.GetAsync<IdempotencyRecord>(scope);
        if (existing is not null)
        {
            await HandleExistingRecordAsync(context, existing, fingerprint);
            return;
        }

        var lockToken = await cache.AcquireLockAsync(lockKey, lockTtl);
        if (lockToken is null)
        {
            // 并发请求刚抢到锁但尚未写入占位记录：重读一次，仍无记录则报告执行中。
            existing = await cache.GetAsync<IdempotencyRecord>(scope);
            if (existing is not null)
            {
                await HandleExistingRecordAsync(context, existing, fingerprint);
                return;
            }

            await ApiResults.WriteErrorAsync(context, HttpStatusCode.Conflict,
                ErrorCode.IdempotencyKeyInProgress, "相同幂等键的请求正在执行中");
            return;
        }

        try
        {
            await cache.SetAsync(scope, new IdempotencyRecord { Fingerprint = fingerprint }, lockTtl);
            await ExecuteAndCaptureAsync(context, cache, options.Value, scope, fingerprint, logger);
        }
        finally
        {
            await cache.ReleaseLockAsync(lockKey, lockToken);
        }
    }

    private async Task HandleExistingRecordAsync(HttpContext context, IdempotencyRecord record,
        string fingerprint)
    {
        if (record.Fingerprint != fingerprint)
        {
            await ApiResults.WriteErrorAsync(context, HttpStatusCode.Conflict,
                ErrorCode.IdempotencyKeyReused, "相同幂等键不能用于不同的请求");
            return;
        }

        if (!record.Completed)
        {
            await ApiResults.WriteErrorAsync(context, HttpStatusCode.Conflict,
                ErrorCode.IdempotencyKeyInProgress, "相同幂等键的请求正在执行中");
            return;
        }

        await ReplayAsync(context, record);
    }

    private async Task ExecuteAndCaptureAsync(HttpContext context, ICacheRepository cache,
        IdempotencyOptions options, string recordKey, string fingerprint,
        ILogger<IdempotencyMiddleware> logger)
    {
        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context);
        }
        catch
        {
            // 失败不占键：客户端修正后可用同一键安全重试。
            context.Response.Body = originalBody;
            await cache.RemoveAsync(recordKey);
            throw;
        }

        context.Response.Body = originalBody;

        if (context.Response.StatusCode is >= 200 and < 300 && buffer.Length <= options.MaxStoredResponseBytes)
        {
            var record = new IdempotencyRecord
            {
                Fingerprint = fingerprint,
                Completed = true,
                StatusCode = context.Response.StatusCode,
                ContentType = context.Response.ContentType,
                SetCookie = context.Response.Headers.SetCookie
                    .Where(value => value is not null)
                    .Select(value => value!)
                    .ToArray(),
                CacheControl = context.Response.Headers.CacheControl.ToString(),
                Body = Convert.ToBase64String(buffer.ToArray())
            };
            await cache.SetAsync(recordKey, record,
                TimeSpan.FromHours(options.StoredResponseTtlHours));
        }
        else
        {
            await cache.RemoveAsync(recordKey);
            if (buffer.Length > options.MaxStoredResponseBytes)
            {
                logger.LogWarning(
                    "Idempotent response over {MaxBytes} bytes is not stored. {Method} {Path}",
                    options.MaxStoredResponseBytes, context.Request.Method, context.Request.Path.Value);
            }
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(originalBody);
    }

    private static async Task ReplayAsync(HttpContext context, IdempotencyRecord record)
    {
        context.Response.StatusCode = record.StatusCode;
        context.Response.ContentType = record.ContentType;
        if (record.SetCookie is { Length: > 0 } setCookie)
        {
            context.Response.Headers.Append(HeaderNames.SetCookie, setCookie);
        }

        if (!string.IsNullOrEmpty(record.CacheControl))
        {
            context.Response.Headers.CacheControl = record.CacheControl;
        }

        context.Response.Headers.Append(ReplayedHeaderName, "true");

        var body = Convert.FromBase64String(record.Body ?? string.Empty);
        context.Response.ContentLength = body.Length;
        await context.Response.Body.WriteAsync(body);
    }
}
