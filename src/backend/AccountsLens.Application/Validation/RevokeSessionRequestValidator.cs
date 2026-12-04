using AccountsLens.Contracts.Auth;
using FluentValidation;

namespace AccountsLens.Application.Validation;

internal sealed class RevokeSessionRequestValidator : AbstractValidator<RevokeSessionRequest>
{
    public RevokeSessionRequestValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithMessage("请选择要退出的会话");
    }
}
