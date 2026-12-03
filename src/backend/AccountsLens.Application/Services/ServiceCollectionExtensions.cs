namespace AccountsLens.Application.Services;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// 注册应用服务：开放泛型 ServiceBase 及各实体的具体 Service。
    /// 生命周期为 Scoped，与仓储和 DbContext 一致。
    /// </summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped(typeof(IServiceBase<,>), typeof(ServiceBase<,>));
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IAuthService, AuthService>();
        return services;
    }
}
