using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nimbus.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261202072017_AddFileRef : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "RefKey",
            table: "file_objects",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RefName",
            table: "file_objects",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_file_objects_RefName_RefKey",
            table: "file_objects",
            columns: new[] { "RefName", "RefKey" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_file_objects_RefName_RefKey",
            table: "file_objects");

        migrationBuilder.DropColumn(
            name: "RefKey",
            table: "file_objects");

        migrationBuilder.DropColumn(
            name: "RefName",
            table: "file_objects");
    }
}
