using Nimbus.Domain.Constants;

namespace Nimbus.Domain.Exceptions;

public class AppException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }
    public string? Unit { get; }

    public AppException(ReturnCode returnCode, string? unit = null, string? message = null, Exception? innerException = null)
        : base(message ?? returnCode.Message, innerException)
    {
        StatusCode = returnCode.HttpCode;
        ErrorCode = returnCode.ErrorCode;
        Unit = unit;
    }
}
