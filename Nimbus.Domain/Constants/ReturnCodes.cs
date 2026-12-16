namespace Nimbus.Domain.Constants;

public record ReturnCode(int HttpCode, string ErrorCode, string Message);

public static class ReturnCodes
{
    public static readonly ReturnCode Success = new(200, "SUCCESS", "Success");
    public static readonly ReturnCode BadRequest = new(400, "ERR_BAD_REQUEST", "Bad request");
    public static readonly ReturnCode Unauthorized = new(401, "ERR_UNAUTHORIZED", "Unauthorized");
    public static readonly ReturnCode Forbidden = new(403, "ERR_FORBIDDEN", "Forbidden");
    public static readonly ReturnCode NotFound = new(404, "ERR_NOT_FOUND", "Not found");
    public static readonly ReturnCode MethodNotAllowed = new(405, "ERR_METHOD_NOT_ALLOWED", "Method not allowed");
    public static readonly ReturnCode Conflict = new(409, "ERR_CONFLICT", "Conflict");
    public static readonly ReturnCode PayloadTooLarge = new(413, "ERR_PAYLOAD_TOO_LARGE", "Request body too large");
    public static readonly ReturnCode InternalServerError = new(500, "ERR_INTERNAL_SERVER_ERROR", "Internal server error");

    public static readonly ReturnCode InvalidCredentials = new(401, "ERR_INVALID_CREDENTIALS", "Invalid username or password");
    public static readonly ReturnCode TokenExpired = new(401, "ERR_TOKEN_EXPIRED", "Token has expired");

    public static readonly ReturnCode FileNotFound = new(404, "ERR_FILE_NOT_FOUND", "File not found");
    public static readonly ReturnCode FileEmpty = new(400, "ERR_FILE_EMPTY", "File is empty");
    public static readonly ReturnCode FileTooLarge = new(413, "ERR_FILE_TOO_LARGE", "File exceeds the allowed size");
    public static readonly ReturnCode FileTypeNotAllowed = new(415, "ERR_FILE_TYPE_NOT_ALLOWED", "File type is not allowed");
    public static readonly ReturnCode InvalidUploadState = new(409, "ERR_INVALID_UPLOAD_STATE", "File is not in a valid state for this operation");
    public static readonly ReturnCode InvalidPart = new(400, "ERR_INVALID_PART", "Invalid upload part");
    public static readonly ReturnCode UploadSessionNotFound = new(404, "ERR_UPLOAD_SESSION_NOT_FOUND", "Multipart upload session not found or expired");
    public static readonly ReturnCode StorageError = new(502, "ERR_STORAGE", "Object storage error");
    public static readonly ReturnCode ChatNotFound = new(404, "ERR_CHAT_NOT_FOUND", "Conversation not found");
    public static readonly ReturnCode RagUnavailable = new(502, "ERR_RAG", "Knowledge service error");

    public static ReturnCode FromHttpStatus(int statusCode) => statusCode switch
    {
        400 => BadRequest,
        401 => Unauthorized,
        403 => Forbidden,
        404 => NotFound,
        405 => MethodNotAllowed,
        409 => Conflict,
        413 => PayloadTooLarge,
        500 => InternalServerError,
        _ => new ReturnCode(statusCode, $"ERR_HTTP_{statusCode}", "Request failed"),
    };
}
