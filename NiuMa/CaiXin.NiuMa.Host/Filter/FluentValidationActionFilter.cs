using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CaiXin.NiuMa.Host.Filter;

/// <summary>
/// 在 MVC 动作执行前，按参数运行时类型解析 FluentValidation 的 <see cref="IValidator{T}"/> 并执行校验。
///
/// 背景：
/// <c>NiuMaHostModule</c> 通过
/// <c>AbpAspNetCoreMvcOptions.ConventionalControllers.Create(...)</c>
/// 把 Application 程序集里的应用服务注册成了“约定式 API 控制器”。
/// ABP 会把这类控制器类型加入 <c>DynamicProxyIgnoreTypes</c> 以提升性能，
/// 导致 <c>ValidationInterceptor</c> 不会挂载，
/// ABP 自带的 FluentValidation 集成（FluentObjectValidationContributor）也就不会执行。
///
/// 而 ABP 的 <c>AbpValidationActionFilter</c> 只校验 ModelState（DataAnnotations），
/// 不会调用 FluentValidation。因此这里在 MVC 层补上这段校验。
/// </summary>
public class FluentValidationActionFilter(IServiceProvider serviceProvider) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var argumentType = argument.GetType();

            // 只校验复杂对象（DTO / 命令对象），跳过值类型（含 CancellationToken、Guid、枚举等）和字符串
            if (argumentType.IsValueType || argumentType == typeof(string))
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argumentType);
            if (serviceProvider.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var validationContext = (IValidationContext)Activator.CreateInstance(
                typeof(ValidationContext<>).MakeGenericType(argumentType), argument)!;

            var result = await validator.ValidateAsync(validationContext);
            if (result.IsValid)
            {
                continue;
            }

            throw new Volo.Abp.Validation.AbpValidationException(
                "参数校验未通过!",
                result.Errors
                    .Select(error => new System.ComponentModel.DataAnnotations.ValidationResult(
                        error.ErrorMessage, new[] { error.PropertyName }))
                    .ToList());
        }

        await next();
    }
}
