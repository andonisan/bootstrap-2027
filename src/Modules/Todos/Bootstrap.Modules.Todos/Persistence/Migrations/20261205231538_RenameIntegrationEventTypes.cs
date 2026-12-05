using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bootstrap.Modules.Todos.Persistence.Migrations;

/// <summary>
/// The integration events took the glossary's names: TodoItemAssigned is Assignment and TodoItemCompleted is Completion.
/// The outbox stores each message's full type name, and the dispatcher hands a message only to the handlers of that
/// name, so a row written before the rename and not yet delivered would go to no one. The schema does not change:
/// the rows already in the outbox take the new names.
/// </summary>
public partial class _20261205231538_RenameIntegrationEventTypes : Migration
{
    private const string OldAssigned = "Bootstrap.Modules.Todos.Contracts.TodoItemAssigned";
    private const string OldCompleted = "Bootstrap.Modules.Todos.Contracts.TodoItemCompleted";
    private const string Assignment = "Bootstrap.Modules.Todos.Contracts.Assignment";
    private const string Completion = "Bootstrap.Modules.Todos.Contracts.Completion";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        Rename(migrationBuilder, OldAssigned, Assignment);
        Rename(migrationBuilder, OldCompleted, Completion);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        Rename(migrationBuilder, Assignment, OldAssigned);
        Rename(migrationBuilder, Completion, OldCompleted);
    }

    private static void Rename(MigrationBuilder migrationBuilder, string from, string to) =>
        migrationBuilder.Sql($"UPDATE [todos].[OutboxMessages] SET [Type] = '{to}' WHERE [Type] = '{from}';");
}
