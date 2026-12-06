using Bootstrap.Modules.Todos.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bootstrap.Modules.Todos.Persistence.Configurations;

internal sealed class TodoListConfiguration : IEntityTypeConfiguration<TodoList>
{
    /// <summary>The list's rowversion: every save of the list or of one of its items checks it and moves it on.</summary>
    public const string Version = "Version";

    public void Configure(EntityTypeBuilder<TodoList> builder)
    {
        builder.ToTable("Lists");
        builder.HasKey(list => list.Id);
        builder.Property(list => list.Id).ValueGeneratedNever();
        builder.Property(list => list.Name).HasMaxLength(ListName.MaxLength);
        builder.Property<byte[]>(Version).IsRowVersion();
        builder.Ignore(list => list.DomainEvents);
        builder.HasMany(list => list.Items).WithOne().HasForeignKey(item => item.ListId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(list => list.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
