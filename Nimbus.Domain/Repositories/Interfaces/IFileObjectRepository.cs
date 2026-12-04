using Nimbus.Domain.Dtos.Files;
using Nimbus.Domain.Entities;

namespace Nimbus.Domain.Repositories.Interfaces;

public interface IFileObjectRepository : IBaseRepository<FileObject, Guid>
{
    Task<(List<FileObject> Items, long TotalCount)> SearchAsync(
        FileSearchRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Lấy tất cả file gắn với 1 bản ghi (vd: RefName = "Product", RefKey = ID của product).</summary>
    Task<List<FileObject>> GetByRefAsync(string refName, string refKey, CancellationToken cancellationToken = default);
}
