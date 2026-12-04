using Nimbus.Domain.Common;
using Nimbus.Domain.Constants;
using Microsoft.AspNetCore.Http;

namespace Nimbus.Infrastructure.Extensions;

public static class HttpResponseExtensions
{
    public static Task WriteApiErrorAsync(
        this HttpResponse response,
        ReturnCode returnCode,
        string? unit = null,
        string? message = null,
        CancellationToken cancellationToken = default)
    {
        response.StatusCode = returnCode.HttpCode;
        var error = new ErrorDetail(returnCode.ErrorCode, message ?? returnCode.Message, unit);
        return response.WriteAsJsonAsync(ApiResponse<object>.Failure(error, returnCode.HttpCode), cancellationToken);
    }
}
