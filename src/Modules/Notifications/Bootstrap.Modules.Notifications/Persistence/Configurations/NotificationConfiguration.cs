using Bootstrap.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bootstrap.Modules.Notifications.Persistence.Configurations;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(notification => notification.Id);
        builder.Property(notification => notification.Id).ValueGeneratedNever();
        builder.Property(notification => notification.Recipient).HasMaxLength(Notification.RecipientMaxLength);
        builder.Property(notification => notification.Subject).HasMaxLength(Notification.SubjectMaxLength);
        builder.HasIndex(notification => notification.MessageId);
        builder.HasIndex(notification => new { notification.Recipient, notification.SentAt });
    }
}
