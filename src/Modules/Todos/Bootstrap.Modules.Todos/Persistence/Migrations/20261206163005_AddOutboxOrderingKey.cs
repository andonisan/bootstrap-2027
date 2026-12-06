using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bootstrap.Modules.Todos.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206163005_AddOutboxOrderingKey : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "OrderingKey",
            schema: "todos",
            table: "OutboxMessages",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_OrderingKey_OccurredAt",
            schema: "todos",
            table: "OutboxMessages",
            columns: new[] { "OrderingKey", "OccurredAt" },
            filter: "[ProcessedAt] IS NULL AND [FailedAt] IS NULL AND [OrderingKey] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_OrderingKey_OccurredAt",
            schema: "todos",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "OrderingKey",
            schema: "todos",
            table: "OutboxMessages");
    }
}
