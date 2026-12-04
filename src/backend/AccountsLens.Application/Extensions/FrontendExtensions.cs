namespace AccountsLens.Application.Extensions;

public static class FrontendExtensions
{
    public static void UseFrontend(this WebApplication app)
    {
        var index = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
        if (!index.Exists)
        {
            return;
        }

        app.UseStaticFiles();
        app.UseWhen(IsFrontendRoute, branch => branch.Run(context =>
        {
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.ContentLength = index.Length;
            return HttpMethods.IsHead(context.Request.Method)
                ? Task.CompletedTask
                : context.Response.SendFileAsync(index, context.RequestAborted);
        }));
    }

    private static bool IsFrontendRoute(HttpContext context)
    {
        var request = context.Request;
        var path = request.Path;
        return context.GetEndpoint() is null &&
               (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)) &&
               !Path.HasExtension(path.Value) &&
               !path.StartsWithSegments("/assets") &&
               !path.StartsWithSegments("/api") &&
               !path.StartsWithSegments("/health") &&
               !path.StartsWithSegments("/swagger") &&
               !path.StartsWithSegments("/openapi");
    }
}
