using GelyxLabs.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GelyxLabs.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(notification => notification.Id);
        builder.Property(notification => notification.Type).HasMaxLength(100).IsRequired();
        builder.Property(notification => notification.DataJson).HasColumnType("jsonb");
        builder.Property(notification => notification.Link).HasMaxLength(300);
        builder.Property(notification => notification.Permission).HasMaxLength(100);
        builder.Property(notification => notification.CreatedAt).IsRequired();
        builder.HasIndex(notification => notification.CreatedAt);
        builder.HasIndex(notification => notification.Permission);
    }
}

public sealed class NotificationReadConfiguration : IEntityTypeConfiguration<NotificationRead>
{
    public void Configure(EntityTypeBuilder<NotificationRead> builder)
    {
        builder.ToTable("notification_reads");
        builder.HasKey(read => new { read.NotificationId, read.UserId });
        builder.Property(read => read.ReadAt).IsRequired();
        builder.HasIndex(read => read.UserId);
        builder.HasOne<Notification>()
            .WithMany()
            .HasForeignKey(read => read.NotificationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
