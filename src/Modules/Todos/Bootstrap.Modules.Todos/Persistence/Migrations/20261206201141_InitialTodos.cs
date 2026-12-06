using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bootstrap.Modules.Todos.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206201141_InitialTodos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "todos");

        migrationBuilder.CreateTable(
            name: "IdempotentRequests",
            schema: "todos",
            columns: table => new
            {
                Caller = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Fingerprint = table.Column<string>(type: "character(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                StatusCode = table.Column<int>(type: "integer", nullable: false),
                Location = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                Body = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IdempotentRequests", x => new { x.Caller, x.Key });
            });

        migrationBuilder.CreateTable(
            name: "Lists",
            schema: "todos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Lists", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "todos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Payload = table.Column<string>(type: "jsonb", nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                OrderingKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FailedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                TraceParent = table.Column<string>(type: "character varying(55)", unicode: false, maxLength: 55, nullable: true),
                TraceState = table.Column<string>(type: "character varying(512)", unicode: false, maxLength: 512, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Items",
            schema: "todos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ListId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                Assignee = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DueSoonNoticeFor = table.Column<DateOnly>(type: "date", nullable: true),
                OverdueNoticeFor = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Items", x => x.Id);
                table.ForeignKey(
                    name: "FK_Items_Lists_ListId",
                    column: x => x.ListId,
                    principalSchema: "todos",
                    principalTable: "Lists",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Items_ListId_CreatedAt",
            schema: "todos",
            table: "Items",
            columns: new[] { "ListId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_NextAttemptAt_OccurredAt",
            schema: "todos",
            table: "OutboxMessages",
            columns: new[] { "NextAttemptAt", "OccurredAt" },
            filter: "\"ProcessedAt\" IS NULL AND \"FailedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_OrderingKey_OccurredAt",
            schema: "todos",
            table: "OutboxMessages",
            columns: new[] { "OrderingKey", "OccurredAt" },
            filter: "\"ProcessedAt\" IS NULL AND \"FailedAt\" IS NULL AND \"OrderingKey\" IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "IdempotentRequests",
            schema: "todos");

        migrationBuilder.DropTable(
            name: "Items",
            schema: "todos");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "todos");

        migrationBuilder.DropTable(
            name: "Lists",
            schema: "todos");
    }
}
