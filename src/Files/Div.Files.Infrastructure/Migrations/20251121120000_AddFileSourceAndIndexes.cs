using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Div.Files.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFileSourceAndIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SourceFileId",
                table: "Files",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_SourceFileId",
                table: "Files",
                column: "SourceFileId");

            migrationBuilder.CreateIndex(
                name: "IX_Files_UploadedBy_CreatedAt",
                table: "Files",
                columns: new[] { "UploadedBy", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Files_SourceFileId",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_UploadedBy_CreatedAt",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "SourceFileId",
                table: "Files");
        }
    }
}
