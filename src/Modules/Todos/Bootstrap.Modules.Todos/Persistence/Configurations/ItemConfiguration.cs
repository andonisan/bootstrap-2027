using Bootstrap.Modules.Todos.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bootstrap.Modules.Todos.Persistence.Configurations;

internal sealed class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ToTable("Items");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).ValueGeneratedNever();
        builder.Property(item => item.Title).HasMaxLength(Item.TitleMaxLength);
        builder.Property(item => item.Assignee).HasMaxLength(Item.AssigneeMaxLength);
        builder.Ignore(item => item.IsDone);
        builder.Ignore(item => item.DomainEvents);
        builder.HasIndex(item => new { item.ListId, item.CreatedAt });
    }
}
