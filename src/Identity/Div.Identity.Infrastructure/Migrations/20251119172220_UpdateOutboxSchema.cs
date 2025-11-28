using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Div.Identity.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class UpdateOutboxSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "outbox_messages",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxRetryCount",
                table: "outbox_messages",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PartitionKey",
                table: "outbox_messages",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "dead_letter_messages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalMessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Topic = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    MessageType = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Payload = table.Column<string>(type: "text", nullable: false),
                    OriginalCreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    MovedToDlqAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TotalRetryCount = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "text", nullable: false),
                    ErrorStackTrace = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    IsReprocessed = table.Column<bool>(type: "boolean", nullable: false),
                    ReprocessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AdminNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dead_letter_messages", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_IdempotencyKey",
                table: "outbox_messages",
                column: "IdempotencyKey",
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_PartitionKey",
                table: "outbox_messages",
                column: "PartitionKey");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Topic",
                table: "outbox_messages",
                column: "Topic");

            migrationBuilder.CreateIndex(
                name: "IX_DeadLetterMessages_MovedToDlqAt",
                table: "dead_letter_messages",
                column: "MovedToDlqAt");

            migrationBuilder.CreateIndex(
                name: "IX_DeadLetterMessages_OriginalMessageId",
                table: "dead_letter_messages",
                column: "OriginalMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_DeadLetterMessages_ReprocessingStatus",
                table: "dead_letter_messages",
                columns: new[] { "IsReprocessed", "MovedToDlqAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dead_letter_messages");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_IdempotencyKey",
                table: "outbox_messages");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_PartitionKey",
                table: "outbox_messages");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_Topic",
                table: "outbox_messages");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "outbox_messages");

            migrationBuilder.DropColumn(
                name: "MaxRetryCount",
                table: "outbox_messages");

            migrationBuilder.DropColumn(
                name: "PartitionKey",
                table: "outbox_messages");
        }
    }
}
