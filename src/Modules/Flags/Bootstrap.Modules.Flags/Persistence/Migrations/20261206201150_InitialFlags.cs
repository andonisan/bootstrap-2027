using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bootstrap.Modules.Flags.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206201150_InitialFlags : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "flags");

        migrationBuilder.CreateTable(
            name: "Changes",
            schema: "flags",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                From = table.Column<string>(type: "jsonb", nullable: false),
                To = table.Column<string>(type: "jsonb", nullable: false),
                By = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Changes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Settings",
            schema: "flags",
            columns: table => new
            {
                Key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Roles = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Users = table.Column<string>(type: "character varying(3250)", maxLength: 3250, nullable: false),
                Rollout = table.Column<int>(type: "integer", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Settings", x => x.Key);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Changes_Key_At",
            schema: "flags",
            table: "Changes",
            columns: new[] { "Key", "At" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Changes",
            schema: "flags");

        migrationBuilder.DropTable(
            name: "Settings",
            schema: "flags");
    }
}
