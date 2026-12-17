namespace Nimbus.API.Models.Requests;

public class UploadFilesRequest
{
    public List<IFormFile> Files { get; set; } = [];

    public string? RefName { get; set; }

    public string? RefKey { get; set; }
}

public class UploadPartRequest
{
    public IFormFile Chunk { get; set; } = null!;
}

public class GetPartUploadUrlsRequest
{
    public List<int>? PartNumbers { get; set; }
}
