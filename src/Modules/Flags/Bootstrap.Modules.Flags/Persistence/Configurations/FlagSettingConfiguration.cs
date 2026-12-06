using Bootstrap.Modules.Flags.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bootstrap.Modules.Flags.Persistence.Configurations;

internal sealed class FlagSettingConfiguration : IEntityTypeConfiguration<FlagSetting>
{
    public const string Version = "Version";

    public void Configure(EntityTypeBuilder<FlagSetting> builder)
    {
        builder.ToTable("Settings");
        builder.HasKey(setting => setting.Key);
        builder.Property(setting => setting.Key).ValueGeneratedNever().HasMaxLength(FlagKey.MaxLength);
        builder.Property(setting => setting.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(setting => setting.State).HasConversion<string>().HasMaxLength(16);
        builder.Property(setting => setting.Roles).HasMaxLength(256);
        builder.Property(setting => setting.Users).HasMaxLength(UserList.MaxCount * (UserList.MaxLength + 1));
        builder.Property<uint>(Version).IsRowVersion();
        builder.Ignore(setting => setting.Audience);
        builder.Ignore(setting => setting.DomainEvents);
    }
}

internal sealed class FlagChangeConfiguration : IEntityTypeConfiguration<FlagChange>
{
    public void Configure(EntityTypeBuilder<FlagChange> builder)
    {
        builder.ToTable("Changes");
        builder.HasKey(change => change.Id);
        builder.Property(change => change.Id).ValueGeneratedNever();
        builder.Property(change => change.Key).HasMaxLength(FlagKey.MaxLength);
        builder.Property(change => change.By).HasMaxLength(ChangedBy.MaxLength);
        builder.Property(change => change.From).HasColumnType("jsonb");
        builder.Property(change => change.To).HasColumnType("jsonb");
        builder.Ignore(change => change.DomainEvents);
        builder.HasIndex(change => new { change.Key, change.At });
    }
}
