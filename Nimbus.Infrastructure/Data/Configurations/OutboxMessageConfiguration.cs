using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nimbus.Domain.Entities;

namespace Nimbus.Infrastructure.Data.Configurations;

public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EventType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Exchange).HasMaxLength(255).IsRequired();
        builder.Property(x => x.RoutingKey).HasMaxLength(255).IsRequired();
        builder.Property(x => x.Queue).HasMaxLength(255);
        builder.Property(x => x.Payload).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(2000);
        builder.Property(x => x.CreatedBy).HasMaxLength(128);
        builder.Property(x => x.UpdatedBy).HasMaxLength(128);

        // Index cho query lấy message chờ gửi
        builder.HasIndex(x => x.NextAttemptAt)
            .HasFilter("\"ProcessedAt\" IS NULL")
            .HasDatabaseName("IX_outbox_messages_pending");
        builder.HasIndex(x => x.ProcessedAt);
    }
}
