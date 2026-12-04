namespace Nimbus.Domain.Common;

public class ApiResponse<T>
{
    public int StatusCode { get; set; }
    public T? Metadata { get; set; }
    public ErrorDetail? Error { get; set; }

    public ApiResponse() { }

    protected ApiResponse(int statusCode, T? metadata, ErrorDetail? error = null)
    {
        StatusCode = statusCode;
        Metadata = metadata;
        Error = error;
    }

    public static ApiResponse<T> Success(T metadata, int statusCode = 200) => new(statusCode, metadata);

    public static ApiResponse<T> Failure(ErrorDetail error, int statusCode = 400) => new(statusCode, default, error);
}
