namespace Nimbus.Domain.Enums;

public enum FileStatus
{
    Uploading = 0,
    Completed = 1,
    Aborted = 2,
}

public enum UploadType
{
    Direct = 0,
    Multipart = 1,
}
