using Nimbus.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Nimbus.Infrastructure.Data.Configurations;

public class FileObjectConfiguration : IEntityTypeConfiguration<FileObject>
{
    public void Configure(EntityTypeBuilder<FileObject> builder)
    {
        builder.ToTable("file_objects");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.Extension).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(255).IsRequired();
        builder.Property(x => x.BucketName).HasMaxLength(63).IsRequired();
        builder.Property(x => x.ObjectKey).HasMaxLength(1024).IsRequired();
        builder.Property(x => x.UploadId).HasMaxLength(1024);
        builder.Property(x => x.ETag).HasMaxLength(128);
        builder.Property(x => x.RefName).HasMaxLength(100);
        builder.Property(x => x.RefKey).HasMaxLength(100);
        builder.Property(x => x.CreatedBy).HasMaxLength(128);
        builder.Property(x => x.UpdatedBy).HasMaxLength(128);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.UploadType).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(x => new { x.BucketName, x.ObjectKey }).IsUnique();
        builder.HasIndex(x => new { x.RefName, x.RefKey });
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAt);
    }
}
