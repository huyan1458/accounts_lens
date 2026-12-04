using AccountsLens.Application.Auth;
using AccountsLens.Contracts.Vault;
using FluentValidation;

namespace AccountsLens.Application.Validation;

internal static class VaultValidation
{
    public const string ProviderPattern = @"\A[a-z0-9]+(?:-[a-z0-9]+)*\z";

    public static bool IsPrintable(string? value) =>
        !string.IsNullOrWhiteSpace(value) && !value.Any(char.IsControl);
}

internal sealed class CreateVaultAccountValidator : AbstractValidator<CreateVaultAccount>
{
    public CreateVaultAccountValidator()
    {
        RuleFor(request => request.Provider).NotEmpty().MaximumLength(48).Matches(VaultValidation.ProviderPattern)
            .WithMessage("平台代码只能包含小写字母、数字和连字符");
        RuleFor(request => request.DisplayName).Must(VaultValidation.IsPrintable).MaximumLength(120)
            .WithMessage("请输入有效的显示名称");
        RuleFor(request => request.LoginName).Must(VaultValidation.IsPrintable).MaximumLength(320)
            .WithMessage("请输入有效的登录名");
        RuleFor(request => request.Password).Length(1, 4096).When(request => request.Password is not null);
        RuleFor(request => request.Totp!).SetValidator(new TotpCredentialValidator());
    }
}

internal sealed class UpdateVaultAccountValidator : AbstractValidator<UpdateVaultAccount>
{
    public UpdateVaultAccountValidator()
    {
        RuleFor(request => request.ExpectedRevision).GreaterThan(0);
        RuleFor(request => request.Provider).NotEmpty().MaximumLength(48).Matches(VaultValidation.ProviderPattern)
            .WithMessage("平台代码只能包含小写字母、数字和连字符")
            .When(request => request.Provider is not null);
        RuleFor(request => request.DisplayName).Must(VaultValidation.IsPrintable).MaximumLength(120)
            .WithMessage("请输入有效的显示名称").When(request => request.DisplayName is not null);
        RuleFor(request => request.LoginName).Must(VaultValidation.IsPrintable).MaximumLength(320)
            .WithMessage("请输入有效的登录名").When(request => request.LoginName is not null);
        RuleFor(request => request.Password!.Value).Length(1, 4096)
            .When(request => request.Password?.Value is not null);
        RuleFor(request => request.Totp!.Value!).SetValidator(new TotpCredentialValidator())
            .When(request => request.Totp?.Value is not null);
        RuleFor(request => request).Must(request => request.Provider is not null || request.DisplayName is not null ||
            request.LoginName is not null || request.Password is not null || request.Totp is not null ||
            request.IsStarred is not null)
            .OverridePropertyName("changes").WithMessage("请提交至少一项修改");
    }
}

internal sealed class TotpCredentialValidator : AbstractValidator<TotpCredential>
{
    public TotpCredentialValidator()
    {
        RuleFor(credential => credential.Secret).Must(VaultTotp.IsValidSecret)
            .WithMessage("请输入有效的 Base32 种子，解码后至少 16 字节");
        RuleFor(credential => credential.Algorithm).IsInEnum();
        RuleFor(credential => credential.Digits).Must(digits => digits is 6 or 8)
            .WithMessage("验证码位数必须是 6 或 8");
        RuleFor(credential => credential.PeriodSeconds).InclusiveBetween(15, 120);
    }
}

internal sealed class UnlockVaultValidator : AbstractValidator<UnlockVault>
{
    public UnlockVaultValidator()
    {
        RuleFor(request => request.Password).NotEmpty().MaximumLength(4096)
            .WithMessage("请输入本站登录密码");
    }
}
