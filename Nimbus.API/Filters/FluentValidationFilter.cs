using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Nimbus.Domain.Common;
using Nimbus.Domain.Constants;

namespace Nimbus.API.Filters;

public class FluentValidationFilter(IServiceProvider serviceProvider) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var cancellationToken = context.HttpContext.RequestAborted;
        var failures = new List<ValidationFailure>();

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (serviceProvider.GetService(validatorType) is not IValidator validator) continue;

            var validationContext = new ValidationContext<object>(argument);
            var result = await validator.ValidateAsync(validationContext, cancellationToken);
            failures.AddRange(result.Errors);
        }

        if (failures.Count == 0)
        {
            await next();
            return;
        }

        var error = new ErrorDetail(
            ReturnCodes.BadRequest.ErrorCode,
            string.Join(" | ", failures.Select(f => f.ErrorMessage)),
            failures[0].PropertyName);

        context.Result = new BadRequestObjectResult(
            ApiResponse<string>.Failure(error, ReturnCodes.BadRequest.HttpCode));
    }
}
