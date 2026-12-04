using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nimbus.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261202070821_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "file_objects",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Extension = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ContentType = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Size = table.Column<long>(type: "bigint", nullable: false),
                BucketName = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                ObjectKey = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                UploadType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                UploadId = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                PartSize = table.Column<long>(type: "bigint", nullable: true),
                TotalParts = table.Column<int>(type: "integer", nullable: false),
                ETag = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                UpdatedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_file_objects", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_file_objects_BucketName_ObjectKey",
            table: "file_objects",
            columns: new[] { "BucketName", "ObjectKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_file_objects_CreatedAt",
            table: "file_objects",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_file_objects_Status",
            table: "file_objects",
            column: "Status");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "file_objects");
    }
}
