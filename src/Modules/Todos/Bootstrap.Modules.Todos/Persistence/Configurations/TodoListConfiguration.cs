using Bootstrap.Modules.Todos.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bootstrap.Modules.Todos.Persistence.Configurations;

internal sealed class TodoListConfiguration : IEntityTypeConfiguration<TodoList>
{
    public void Configure(EntityTypeBuilder<TodoList> builder)
    {
        builder.ToTable("Lists");
        builder.HasKey(list => list.Id);
        builder.Property(list => list.Id).ValueGeneratedNever();
        builder.Property(list => list.Name).HasMaxLength(TodoList.NameMaxLength);
        builder.HasMany(list => list.Items).WithOne().HasForeignKey(item => item.ListId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(list => list.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
