using System.Net;
using AccountsLens.Application.Options;
using AccountsLens.Contracts;

namespace AccountsLens.Application.Api;

internal sealed class PasskeyRequestFilter(PasskeySite site) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!HttpMethods.IsGet(http.Request.Method) &&
            (site.Origin is null || http.Request.Headers.Origin.ToString() != site.Origin))
        {
            throw new ApiException(HttpStatusCode.Forbidden, ErrorCode.InvalidOrigin, "通行密钥未启用或来源不匹配");
        }

        try
        {
            return await next(context);
        }
        catch (ApiException exception) when (exception.Status == HttpStatusCode.TooManyRequests)
        {
            http.Response.Headers.RetryAfter = "60";
            throw;
        }
    }
}
