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

/// <summary>认证授权之后执行。占位、续期、完成和清理共用一个键，见 API 幂等规范。</summary>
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
        var ttl = TimeSpan.FromSeconds(options.Value.InProgressLockSeconds);
        var pending = new IdempotencyRecord { Fingerprint = fingerprint, Owner = Guid.NewGuid() };
        if (!await cache.TryAddAsync(scope, pending, ttl))
        {
            var existing = await cache.GetAsync<IdempotencyRecord>(scope);
            if (existing is not null)
            {
                await HandleExistingRecordAsync(context, existing, fingerprint);
            }
            else
            {
                // 占位刚消失时保守返回冲突，避免在结果不确定时再次执行。
                await WriteInProgressAsync(context);
            }
            return;
        }

        using var stop = new CancellationTokenSource();
        var renewal = RenewAsync(cache, scope, pending, ttl, logger, stop.Token);
        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        IdempotencyRecord? completed = null;
        try
        {
            context.Response.Body = buffer;
            await next(context);
            if (context.Response.StatusCode is >= 200 and < 300 && buffer.Length <= options.Value.MaxStoredResponseBytes)
            {
                completed = new IdempotencyRecord
                {
                    Fingerprint = fingerprint,
                    Completed = true,
                    StatusCode = context.Response.StatusCode,
                    ContentType = context.Response.ContentType,
                    SetCookie = context.Response.Headers.SetCookie.OfType<string>().ToArray(),
                    CacheControl = context.Response.Headers.CacheControl.ToString(),
                    Body = Convert.ToBase64String(buffer.ToArray())
                };
            }
            else if (buffer.Length > options.Value.MaxStoredResponseBytes)
            {
                logger.LogWarning("Idempotent response exceeds {MaxBytes} bytes", options.Value.MaxStoredResponseBytes);
            }
        }
        finally
        {
            context.Response.Body = originalBody;
            await stop.CancelAsync();
            await renewal;
            await UpdateReservationAsync(cache, scope, pending, completed,
                TimeSpan.FromHours(options.Value.StoredResponseTtlHours), logger);
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(originalBody, context.RequestAborted);
    }

    private static async Task RenewAsync(ICacheRepository cache, string key, IdempotencyRecord pending,
        TimeSpan ttl, ILogger logger, CancellationToken stop)
    {
        using var timer = new PeriodicTimer(ttl / 3);
        try
        {
            while (await timer.WaitForNextTickAsync(stop))
            {
                if (await UpdateReservationAsync(cache, key, pending, pending, ttl, logger) == false) return;
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }

    private static async Task<bool?> UpdateReservationAsync(ICacheRepository cache, string key,
        IdempotencyRecord pending, IdempotencyRecord? replacement, TimeSpan ttl, ILogger logger)
    {
        try
        {
            if (await cache.CompareExchangeAsync(key, pending, replacement, ttl)) return true;
            logger.LogWarning("Idempotency reservation no longer owned");
        }
        catch (Exception error)
        {
            // 业务可能已提交。缓存故障不能替换原结果或异常。
            logger.LogWarning("Idempotency update failed ({ErrorType})", error.GetType().Name);
            // 所有权未知，下一个周期仍可尝试续期。
            return null;
        }
        return false;
    }

    private static async Task HandleExistingRecordAsync(HttpContext context, IdempotencyRecord record,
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
            await WriteInProgressAsync(context);
            return;
        }

        await ReplayAsync(context, record);
    }

    private static Task WriteInProgressAsync(HttpContext context) =>
        ApiResults.WriteErrorAsync(context, HttpStatusCode.Conflict,
            ErrorCode.IdempotencyKeyInProgress, "相同幂等键的请求正在执行中");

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
