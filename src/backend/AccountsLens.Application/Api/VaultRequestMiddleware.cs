using System.Buffers;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Idempotency;
using AccountsLens.Application.Persistence;
using AccountsLens.Application.Services;
using AccountsLens.Contracts;
using Microsoft.AspNetCore.Http.Features;

namespace AccountsLens.Application.Api;

internal sealed class VaultRequestMiddleware(RequestDelegate next)
{
    private const int MaximumBodyBytes = 64 * 1024;
    private static readonly object OperationKey = new();

    public async Task InvokeAsync(HttpContext context, VaultCryptography cryptography, ICurrentUser currentUser)
    {
        var endpoint = context.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<VaultEndpoint>() is null)
        {
            await next(context);
            return;
        }

        if (!cryptography.Available)
        {
            throw VaultErrors.Unavailable();
        }

        if (context.Request.ContentLength > MaximumBodyBytes)
        {
            throw new BadHttpRequestException("Request body is too large.", StatusCodes.Status413PayloadTooLarge);
        }

        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit &&
            (limit.MaxRequestBodySize is null || limit.MaxRequestBodySize > MaximumBodyBytes))
        {
            limit.MaxRequestBodySize = MaximumBodyBytes;
        }

        var key = context.Request.Headers[IdempotencyMiddleware.HeaderName].ToString();
        if (endpoint is not RouteEndpoint route || endpoint.Metadata.GetMetadata<VaultWriteEndpoint>() is null ||
            string.IsNullOrWhiteSpace(key))
        {
            await next(context);
            return;
        }

        if (key.Length > 200)
        {
            throw new ApiException(HttpStatusCode.BadRequest, ErrorCode.InvalidRequest, "幂等键过长");
        }

        var scope = RequestFingerprint.ComputeScope(currentUser.UserId!.Value.ToString(),
            context.Request.Method, route.RoutePattern.RawText!, key);
        await InvokeKeyedWriteAsync(context, scope);
    }

    private async Task InvokeKeyedWriteAsync(HttpContext context, string scope)
    {
        var request = context.Request;
        var declaredLength = request.ContentLength;
        if (declaredLength == 0 || context.Features.Get<IHttpRequestBodyDetectionFeature>() is { CanHaveBody: false })
        {
            await InvokeWithFingerprintAsync(context, scope, ReadOnlyMemory<byte>.Empty);
            return;
        }

        // Read one extra byte to detect an oversized or inconsistent body independently of the host.
        var capacity = (int)(declaredLength ?? MaximumBodyBytes) + 1;
        var buffer = ArrayPool<byte>.Shared.Rent(capacity);
        var bytesToClear = capacity;
        var originalBody = request.Body;
        try
        {
            var bytesRead = await originalBody.ReadAtLeastAsync(buffer.AsMemory(0, capacity), capacity, false,
                context.RequestAborted);
            bytesToClear = bytesRead;
            if (bytesRead > MaximumBodyBytes)
            {
                throw new BadHttpRequestException("Request body is too large.", StatusCodes.Status413PayloadTooLarge);
            }

            if (declaredLength is not null && bytesRead != declaredLength)
            {
                throw new BadHttpRequestException("Request body length does not match Content-Length.");
            }

            using var bufferedBody = new MemoryStream(buffer, 0, bytesRead, writable: false);
            request.Body = bufferedBody;
            await InvokeWithFingerprintAsync(context, scope, buffer.AsMemory(0, bytesRead));
        }
        finally
        {
            request.Body = originalBody;
            CryptographicOperations.ZeroMemory(buffer.AsSpan(0, bytesToClear));
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private Task InvokeWithFingerprintAsync(HttpContext context, string scope, ReadOnlyMemory<byte> body)
    {
        var fingerprint = RequestFingerprint.ComputeBuffered(context.Request, body,
            rejectAmbiguousProperties: true, sortQueryValues: true);
        context.Items[OperationKey] = new VaultOperation(scope, Encoding.UTF8.GetBytes(fingerprint));
        return next(context);
    }

    public static VaultOperation? GetOperation(HttpContext context) =>
        context.Items.TryGetValue(OperationKey, out var operation) ? (VaultOperation)operation! : null;
}

internal sealed class VaultEndpoint;

internal sealed class VaultWriteEndpoint;
