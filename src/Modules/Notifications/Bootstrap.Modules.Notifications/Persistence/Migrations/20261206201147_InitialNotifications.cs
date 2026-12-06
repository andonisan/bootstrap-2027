using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bootstrap.Modules.Notifications.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206201147_InitialNotifications : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "notifications");

        migrationBuilder.CreateTable(
            name: "InboxMessages",
            schema: "notifications",
            columns: table => new
            {
                MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                Handler = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InboxMessages", x => new { x.MessageId, x.Handler });
            });

        migrationBuilder.CreateTable(
            name: "Notifications",
            schema: "notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                Recipient = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                Subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Body = table.Column<string>(type: "text", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notifications", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_MessageId",
            schema: "notifications",
            table: "Notifications",
            column: "MessageId");

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_Recipient_SentAt",
            schema: "notifications",
            table: "Notifications",
            columns: new[] { "Recipient", "SentAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "InboxMessages",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "Notifications",
            schema: "notifications");
    }
}
