using Asp.Versioning;

namespace AccountsLens.Application.Extensions;

public static class ApiEndpointExtensions
{
    public static RouteGroupBuilder MapApiVersion(this RouteGroupBuilder api, int majorVersion, int minorVersion = 0)
    {
        var version = new ApiVersion(majorVersion, minorVersion);
        var versionSet = api.NewApiVersionSet().HasApiVersion(version).Build();
        return api.MapGroup("/v{version:apiVersion}")
            .WithApiVersionSet(versionSet)
            .MapToApiVersion(version);
    }
}
