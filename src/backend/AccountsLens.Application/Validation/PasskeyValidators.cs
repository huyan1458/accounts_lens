using System.Text.Json;
using AccountsLens.Contracts.Auth;
using FluentValidation;

namespace AccountsLens.Application.Validation;

public sealed class RegisterPasskeyValidator : AbstractValidator<RegisterPasskey>
{
    public RegisterPasskeyValidator()
    {
        RuleFor(x => x.Name).Must(PasskeyNames.Valid).WithMessage(PasskeyNames.Message);
        RuleFor(x => x.Password).Must(p => !string.IsNullOrEmpty(p)).WithMessage("请输入本站登录密码");
    }
}

public sealed class RenamePasskeyValidator : AbstractValidator<RenamePasskey>
{
    public RenamePasskeyValidator() =>
        RuleFor(x => x.Name).Must(PasskeyNames.Valid).WithMessage(PasskeyNames.Message);
}

internal static class PasskeyNames
{
    public const string Message = "名称须为 1 至 64 个字符";
    public static bool Valid(string? name) => name?.Trim() is { Length: >= 1 and <= 64 };
}

public sealed class DeletePasskeyValidator : AbstractValidator<DeletePasskey>
{
    public DeletePasskeyValidator() =>
        RuleFor(x => x.Password).Must(p => !string.IsNullOrEmpty(p)).WithMessage("请输入本站登录密码");
}

public sealed class FinishPasskeyValidator : AbstractValidator<FinishPasskey>
{
    public FinishPasskeyValidator()
    {
        RuleFor(x => x.FlowId).NotEmpty().WithMessage("缺少验证流程标识");
        RuleFor(x => x.Credential).Must(value => value.ValueKind == JsonValueKind.Object)
            .WithMessage("缺少通行密钥响应");
    }
}
