using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bootstrap.Modules.Todos.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206165145_AddDueDateNotices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "DueSoonNoticeFor",
            schema: "todos",
            table: "Items",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "OverdueNoticeFor",
            schema: "todos",
            table: "Items",
            type: "date",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DueSoonNoticeFor",
            schema: "todos",
            table: "Items");

        migrationBuilder.DropColumn(
            name: "OverdueNoticeFor",
            schema: "todos",
            table: "Items");
    }
}
