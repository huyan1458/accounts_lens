using Asp.Versioning;

namespace AccountsLens.Application.Extensions;

public static class ApiVersioningExtensions
{
    public static IServiceCollection AddApplicationApiVersioning(this IServiceCollection services)
    {
        services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = false;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
                options.ReportApiVersions = true;
            })
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            })
            .AddOpenApi();
        return services;
    }

    public static WebApplication MapApplicationApiDocumentation(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            return app;
        }

        app.MapOpenApi().WithDocumentPerVersion();
        app.MapOpenApi("/swagger/{documentName}/swagger.json").WithDocumentPerVersion();
        app.UseSwaggerUI(options =>
        {
            foreach (var description in app.DescribeApiVersions())
            {
                options.SwaggerEndpoint($"{description.GroupName}/swagger.json",
                    $"Accounts Lens API {description.GroupName}");
            }
        });

        return app;
    }
}
