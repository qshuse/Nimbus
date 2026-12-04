using Nimbus.Domain.Constants;
using Nimbus.Domain.Exceptions;
using Nimbus.Infrastructure.Extensions;
using Microsoft.AspNetCore.Diagnostics;

namespace Nimbus.API.Middlewares;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Client tự huỷ request (vd: đóng tab khi đang upload) -> không cần trả lỗi
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Request {Path} was cancelled by the client", httpContext.Request.Path);
            return true;
        }

        if (httpContext.Response.HasStarted)
        {
            _logger.LogError(exception, "Exception after response started: {Message}", exception.Message);
            return false;
        }

        switch (exception)
        {
            case AppException appException:
                if (appException.StatusCode >= 500)
                    _logger.LogError(exception, "AppException: {Message}", exception.Message);
                else
                    _logger.LogWarning("AppException {ErrorCode}: {Message}", appException.ErrorCode, exception.Message);

                var returnCode = new ReturnCode(appException.StatusCode, appException.ErrorCode, appException.Message);
                await httpContext.Response.WriteApiErrorAsync(returnCode, appException.Unit, cancellationToken: cancellationToken);
                break;

            // Vượt Kestrel MaxRequestBodySize / FormOptions.MultipartBodyLengthLimit
            case BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge }:
            case InvalidDataException when exception.Message.Contains("length limit", StringComparison.OrdinalIgnoreCase):
                _logger.LogWarning("Request body too large: {Message}", exception.Message);
                await httpContext.Response.WriteApiErrorAsync(ReturnCodes.FileTooLarge, cancellationToken: cancellationToken);
                break;

            case BadHttpRequestException badRequest:
                _logger.LogWarning("Bad request: {Message}", exception.Message);
                await httpContext.Response.WriteApiErrorAsync(
                    ReturnCodes.FromHttpStatus(badRequest.StatusCode), message: exception.Message, cancellationToken: cancellationToken);
                break;

            default:
                _logger.LogError(exception, "Unhandled exception: {Message}", exception.Message);
                await httpContext.Response.WriteApiErrorAsync(
                    ReturnCodes.InternalServerError, message: exception.Message, cancellationToken: cancellationToken);
                break;
        }

        return true;
    }
}
