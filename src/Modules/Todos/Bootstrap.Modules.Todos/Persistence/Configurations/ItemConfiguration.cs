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
        builder.Property(item => item.Title).HasMaxLength(Title.MaxLength);
        builder.Property(item => item.Assignee).HasMaxLength(Assignee.MaxLength);
        builder.Ignore(item => item.State);
        builder.HasIndex(item => new { item.ListId, item.CreatedAt });
    }
}
