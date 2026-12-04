using Nimbus.Domain.Dtos.Files;
using Nimbus.Domain.Entities;

namespace Nimbus.Infrastructure.Mappings;

public static class FileObjectMappings
{
    public static FileObjectDto ToDto(this FileObject f) => new(
        f.Id, f.FileName, f.Extension, f.ContentType, f.Size,
        f.Status, f.UploadType, f.RefName, f.RefKey, f.ETag, f.CreatedAt, f.CompletedAt);
}
