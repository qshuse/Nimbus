using Nimbus.Domain.Entities;

namespace Nimbus.Domain.Repositories.Interfaces;

public interface IOutboxMessageRepository : IBaseRepository<OutboxMessage, Guid>
{
    /// <summary>Lấy các message chưa gửi, đã tới hạn retry (tracked để cập nhật trạng thái).</summary>
    Task<List<OutboxMessage>> GetPendingAsync(int batchSize, int maxAttempts, CancellationToken cancellationToken = default);

    /// <summary>Xoá các message đã gửi trước thời điểm <paramref name="before"/>.</summary>
    Task<int> DeleteProcessedBeforeAsync(DateTime before, CancellationToken cancellationToken = default);
}
