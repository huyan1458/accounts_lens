using FluentValidation;

namespace AccountsLens.Application.Validation;

/// <summary>在业务处理前校验已绑定的请求，支持异步规则与请求取消。</summary>
public sealed class RequestValidationFilter<TRequest> : IEndpointFilter where TRequest : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var request = context.Arguments.OfType<TRequest>().Single();
        var validator = context.HttpContext.RequestServices.GetRequiredService<IValidator<TRequest>>();
        await validator.ValidateAndThrowAsync(request, context.HttpContext.RequestAborted);
        return await next(context);
    }
}
