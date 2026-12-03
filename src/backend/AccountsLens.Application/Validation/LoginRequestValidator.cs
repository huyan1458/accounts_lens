using FluentValidation;
using AccountsLens.Contracts.Auth;

namespace AccountsLens.Application.Validation;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("请输入邮箱")
            .EmailAddress().WithMessage("邮箱格式不正确")
            .Must(email => email.IndexOfAny(['\r', '\n']) < 0).WithMessage("邮箱格式不正确");
        RuleFor(request => request.Password)
            .Must(password => !string.IsNullOrEmpty(password)).WithMessage("请输入密码");
    }
}
