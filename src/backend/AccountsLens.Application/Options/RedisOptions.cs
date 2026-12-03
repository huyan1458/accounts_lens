using System.ComponentModel.DataAnnotations;

namespace AccountsLens.Application.Options;

public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    /// <summary>
    /// 缓存键统一前缀，用于多应用共享实例时的命名空间隔离。
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    public string KeyPrefix { get; init; } = "accounts-lens:";

    [Range(1, 60)] public int ConnectTimeoutSeconds { get; init; } = 5;

    [Range(1, 60)] public int SyncTimeoutSeconds { get; init; } = 5;
}