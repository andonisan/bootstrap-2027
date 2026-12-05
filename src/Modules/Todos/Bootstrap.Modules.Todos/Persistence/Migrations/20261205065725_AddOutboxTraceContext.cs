using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bootstrap.Modules.Todos.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261205065725_AddOutboxTraceContext : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "TraceParent",
            schema: "todos",
            table: "OutboxMessages",
            type: "varchar(55)",
            unicode: false,
            maxLength: 55,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TraceState",
            schema: "todos",
            table: "OutboxMessages",
            type: "varchar(512)",
            unicode: false,
            maxLength: 512,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TraceParent",
            schema: "todos",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "TraceState",
            schema: "todos",
            table: "OutboxMessages");
    }
}
