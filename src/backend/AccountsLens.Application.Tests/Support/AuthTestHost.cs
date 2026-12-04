using AccountsLens.Application.Api;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Endpoints;
using AccountsLens.Application.Extensions;
using AccountsLens.Application.Idempotency;
using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence;
using AccountsLens.Application.Persistence.Caching;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Application.Services;
using AccountsLens.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AccountsLens.Application.Tests.Support;

/// <summary>
/// 认证相关 HTTP 测试的共享宿主：TestServer + EF InMemory + 内存缓存，
/// 管线顺序与 Program.cs 一致（转发头 → 异常 → Origin → 路由 → 限流 → 认证 → 授权 → 幂等）。
/// </summary>
public static class AuthTestHost
{
    public const string Email = "admin@example.com";
    public const string Password = "Passw0rd!";
    public const string CookieName = "accounts-lens.session";
    public const string TrustedOrigin = "https://portal.example";

    public static async Task<WebApplication> CreateAsync(
        IDictionary<string, string?>? settings = null, bool seedUser = true,
        Action<WebApplication>? configureEndpoints = null, TimeProvider? clock = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development",
            ApplicationName = typeof(AuthEndpoints).Assembly.GetName().Name
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        var configValues = new Dictionary<string, string?>
        {
            ["Auth:TrustedOrigins:0"] = TrustedOrigin
        };
        if (settings is not null)
        {
            foreach (var setting in settings)
            {
                configValues[setting.Key] = setting.Value;
            }
        }

        builder.Configuration.AddInMemoryCollection(configValues);

        // 数据库名必须在 optionsAction 外计算：该委托可能每个上下文实例执行一次，
        // 在委托内生成 Guid 会让不同上下文连到不同的内存库。
        var databaseName = $"auth-test-{Guid.NewGuid():N}";
        builder.Services.AddDbContext<AccountsLensDbContext>(options =>
            options.UseInMemoryDatabase(databaseName));
        builder.Services.AddScoped(typeof(IRepository<,>), typeof(EfRepository<,>));
        builder.Services.AddSingleton<ICacheRepository, InMemoryCacheRepository>();
        if (clock is not null)
            builder.Services.AddSingleton(clock);
        builder.Services.AddApplicationServices();
        builder.Services.Configure<VaultOptions>(builder.Configuration.GetSection(VaultOptions.SectionName));
        builder.Services.AddApplicationValidation();
        builder.Services.AddApplicationReverseProxy(builder.Configuration);
        builder.Services.AddApplicationAuth(builder.Configuration);
        builder.Services.AddApplicationRateLimiting(builder.Configuration);
        builder.Services.AddApplicationIdempotency(builder.Configuration);
        builder.Services.AddApplicationApiVersioning();

        var app = builder.Build();
        app.UseApplicationForwardedHeaders();
        app.UseMiddleware<ApiExceptionMiddleware>();
        app.UseRouting();
        app.UseSensitiveResponseCachePolicy();
        app.UseMiddleware<OriginValidationMiddleware>();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<IdempotencyMiddleware>();

        var api = app.MapGroup("/api");
        api.MapApiVersion(1).MapAuthEndpoints();
        configureEndpoints?.Invoke(app);

        if (seedUser)
        {
            await SeedUserAsync(app);
        }

        try
        {
            await app.StartAsync();
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    private static async Task SeedUserAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<UserEntity, Guid>>();
        var now = DateTimeOffset.UtcNow;
        await users.AddAsync(new UserEntity
        {
            Email = Email,
            DisplayName = "管理员",
            PasswordHash = PasswordHasher.Hash(Password),
            Role = UserRole.PlatformAdmin,
            CreatedAt = now,
            UpdatedAt = now
        });
        await users.SaveChangesAsync();
    }
}
