namespace Nimbus.Domain.Common;

public class ErrorDetail
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Unit { get; set; }

    public ErrorDetail() { }

    public ErrorDetail(string code, string message, string? unit = null)
    {
        Code = code;
        Message = message;
        Unit = unit;
    }
}
