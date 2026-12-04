using Nimbus.Domain.Common;
using Nimbus.Domain.Constants;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Nimbus.API.Filters;

public class ModelStateValidationFilter : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.ModelState.IsValid) return;

        var invalidEntries = context.ModelState
            .Where(x => x.Value is { Errors.Count: > 0 })
            .ToList();

        // Model binding nuốt lỗi đọc form khi body vượt Kestrel/FormOptions limit -> trả 413 thay vì 400
        if (invalidEntries.SelectMany(x => x.Value!.Errors).Any(IsBodyTooLarge))
        {
            var tooLarge = new ErrorDetail(ReturnCodes.FileTooLarge.ErrorCode, ReturnCodes.FileTooLarge.Message);
            context.Result = new ObjectResult(ApiResponse<string>.Failure(tooLarge, ReturnCodes.FileTooLarge.HttpCode))
            {
                StatusCode = ReturnCodes.FileTooLarge.HttpCode,
            };
            return;
        }

        var messages = invalidEntries
            .SelectMany(x => x.Value!.Errors)
            .Select(e => !string.IsNullOrWhiteSpace(e.ErrorMessage)
                ? e.ErrorMessage
                : e.Exception?.Message ?? "Invalid value");

        var error = new ErrorDetail(
            ReturnCodes.BadRequest.ErrorCode,
            string.Join(" | ", messages),
            invalidEntries.FirstOrDefault().Key);

        context.Result = new BadRequestObjectResult(
            ApiResponse<string>.Failure(error, ReturnCodes.BadRequest.HttpCode));
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }

    private static bool IsBodyTooLarge(ModelError error)
    {
        for (var ex = error.Exception; ex is not null; ex = ex.InnerException)
        {
            if (ex is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge }) return true;
            if (ex is InvalidDataException && ex.Message.Contains("length limit", StringComparison.OrdinalIgnoreCase)) return true;
        }

        return error.ErrorMessage.Contains("Request body too large", StringComparison.OrdinalIgnoreCase)
               || error.ErrorMessage.Contains("body length limit", StringComparison.OrdinalIgnoreCase);
    }
}
