using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bootstrap.Modules.Todos.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206164008_AddIdempotentRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "IdempotentRequests",
            schema: "todos",
            columns: table => new
            {
                Caller = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Fingerprint = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                StatusCode = table.Column<int>(type: "int", nullable: false),
                Location = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                Body = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IdempotentRequests", x => new { x.Caller, x.Key });
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "IdempotentRequests",
            schema: "todos");
    }
}
