using AccountsLens.Contracts;

namespace AccountsLens.Application.Persistence.Models;

public class UserEntity
{
    // UUIDv7 时间有序，对主键索引插入局部性更友好；数据库不生成值。
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// 登录标识，入库统一小写规范化。
    /// </summary>
    public string Email { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// 版本化密码哈希（见 PasswordHasher），任何日志与响应不得出现。
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    public Guid? LoginTotpBindingId { get; set; }

    public byte[]? LoginTotpCiphertext { get; set; }

    public long? LoginTotpLastStep { get; set; }

    public UserRole Role { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}