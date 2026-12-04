using System.ComponentModel.DataAnnotations;

namespace Nimbus.API.Models.Requests;

public class UploadFilesRequest
{
    [Required, MinLength(1, ErrorMessage = "At least one file is required.")]
    public List<IFormFile> Files { get; set; } = [];

    /// <summary>Tên bảng / entity sở hữu file (vd: "Product"). Tuỳ chọn, đi cùng RefKey.</summary>
    [MaxLength(100)]
    public string? RefName { get; set; }

    /// <summary>ID của bản ghi trong bảng RefName (vd: ID của product).</summary>
    [MaxLength(100)]
    public string? RefKey { get; set; }
}

public class UploadPartRequest
{
    [Required]
    public IFormFile Chunk { get; set; } = null!;
}

public class GetPartUploadUrlsRequest
{
    /// <summary>Danh sách part cần lấy URL; rỗng = tất cả.</summary>
    public List<int>? PartNumbers { get; set; }
}
