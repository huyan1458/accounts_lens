using AccountsLens.Application.Auth;
using StackExchange.Redis;

namespace AccountsLens.Application.Extensions;

public static class RedisInitializationExtensions
{
    /// <summary>
    /// 启动时建立 Redis 连接并验证连通性；连接失败时抛异常阻止启动（Redis 为必需依赖）。
    /// </summary>
    public static async Task InitializeRedisAsync(this WebApplication app,
        CancellationToken cancellationToken = default)
    {
        var multiplexer = app.Services.GetRequiredService<IConnectionMultiplexer>();
        await multiplexer.GetDatabase().PingAsync().WaitAsync(cancellationToken);
        await app.Services.GetRequiredService<RedisSessionStore>().InitializeIndexAsync(cancellationToken);
    }
}
