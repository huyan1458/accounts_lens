namespace AccountsLens.Application.Api;

internal sealed class SensitiveResponse;

public static class SensitiveResponseCachePolicy
{
    public static void UseSensitiveResponseCachePolicy(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint()?.Metadata.GetMetadata<SensitiveResponse>() is not null)
            {
                context.Response.Headers.CacheControl = "no-store";
            }

            await next(context);
        });
    }
}
