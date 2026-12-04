using System.Net;
using AccountsLens.Contracts;

namespace AccountsLens.Application.Api;

internal static class VaultErrors
{
    public static ApiException Unavailable() =>
        new(HttpStatusCode.ServiceUnavailable, ErrorCode.VaultUnavailable, "凭据库密钥不可用");

    public static ApiException Locked() =>
        new(HttpStatusCode.Forbidden, ErrorCode.VaultLocked, "请先验证本站登录密码");

    public static ApiException AccountNotFound() =>
        new(HttpStatusCode.NotFound, ErrorCode.VaultAccountNotFound, "账号不存在");

    public static ApiException CredentialNotFound() =>
        new(HttpStatusCode.NotFound, ErrorCode.VaultCredentialNotFound, "凭据版本不存在或不可读取");

    public static ApiException RevisionConflict() =>
        new(HttpStatusCode.Conflict, ErrorCode.ConcurrencyConflict, "账号已修改，请刷新后重试");

    public static ApiException InvalidSshKeyPair() =>
        new(HttpStatusCode.BadRequest, ErrorCode.InvalidRequest, "请输入有效且配对的 SSH 公钥和私钥");

    public static ApiException InvalidAccountFields() =>
        new(HttpStatusCode.BadRequest, ErrorCode.InvalidRequest, "提交的字段与条目类型不符");
}
