using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bootstrap.Modules.Todos.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224112718_NudgeOncePerDay : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "LastNudgedOn",
            schema: "todos",
            table: "Items",
            type: "date",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LastNudgedOn",
            schema: "todos",
            table: "Items");
    }
}
