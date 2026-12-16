using Nimbus.Domain.Dtos.Files;
using Nimbus.Domain.Entities;

namespace Nimbus.Domain.Repositories.Interfaces;

public interface IFileObjectRepository : IBaseRepository<FileObject, Guid>
{
    Task<(List<FileObject> Items, long TotalCount)> SearchAsync(
        FileSearchRequest request,
        CancellationToken cancellationToken = default);

    Task<List<FileObject>> GetByRefAsync(string refName, string refKey, CancellationToken cancellationToken = default);
}
