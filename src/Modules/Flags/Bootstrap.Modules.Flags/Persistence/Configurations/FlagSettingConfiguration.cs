using Bootstrap.Modules.Flags.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bootstrap.Modules.Flags.Persistence.Configurations;

internal sealed class FlagSettingConfiguration : IEntityTypeConfiguration<FlagSetting>
{
    /// <summary>The setting's rowversion: an admin's If-Match is checked against it, and every save moves it on.</summary>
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
        builder.Property<byte[]>(Version).IsRowVersion();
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
        builder.Ignore(change => change.DomainEvents);
        builder.HasIndex(change => new { change.Key, change.At });
    }
}
