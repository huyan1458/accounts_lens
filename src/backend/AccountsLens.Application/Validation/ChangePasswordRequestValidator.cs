using AccountsLens.Contracts.Auth;
using FluentValidation;

namespace AccountsLens.Application.Validation;

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(request => request.CurrentPassword)
            .Must(password => !string.IsNullOrEmpty(password)).WithMessage("请输入当前密码");
        RuleFor(request => request.NewPassword)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("请输入新密码")
            .Length(12, 128).WithMessage("新密码须为 12–128 个字符")
            .NotEqual(request => request.CurrentPassword).WithMessage("新密码须与当前密码不同");
        RuleFor(request => request.ConfirmNewPassword)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("请确认新密码")
            .Equal(request => request.NewPassword).WithMessage("两次输入的新密码不一致");
    }
}
