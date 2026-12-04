using AccountsLens.Contracts.Auth;
using FluentValidation;

namespace AccountsLens.Application.Validation;

public sealed class CompleteTotpLoginValidator : AbstractValidator<CompleteTotpLoginRequest>
{
    public CompleteTotpLoginValidator()
    {
        RuleFor(request => request.ChallengeId).NotEmpty().WithMessage("缺少登录验证流程标识");
        RuleFor(request => request.Code).NotEmpty().Matches(LoginTotpValidation.CodePattern)
            .WithMessage(LoginTotpValidation.CodeMessage);
    }
}

public sealed class StartTotpSetupValidator : AbstractValidator<StartTotpSetupRequest>
{
    public StartTotpSetupValidator() =>
        RuleFor(request => request.CurrentPassword).NotEmpty()
            .WithMessage("请输入有效的当前密码");
}

public sealed class EnableLoginTotpValidator : AbstractValidator<EnableLoginTotpRequest>
{
    public EnableLoginTotpValidator()
    {
        RuleFor(request => request.SetupId).NotEmpty().WithMessage("缺少绑定流程标识");
        RuleFor(request => request.Code).NotEmpty().Matches(LoginTotpValidation.CodePattern)
            .WithMessage(LoginTotpValidation.CodeMessage);
    }
}

public sealed class DisableLoginTotpValidator : AbstractValidator<DisableLoginTotpRequest>
{
    public DisableLoginTotpValidator()
    {
        RuleFor(request => request.CurrentPassword).NotEmpty()
            .WithMessage("请输入有效的当前密码");
        RuleFor(request => request.Code).NotEmpty().Matches(LoginTotpValidation.CodePattern)
            .WithMessage(LoginTotpValidation.CodeMessage);
    }
}

internal static class LoginTotpValidation
{
    public const string CodePattern = @"\A[0-9]{6}\z";
    public const string CodeMessage = "请输入六位动态验证码";
}
