using CampusConnect.Domain.Entities.Communication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class NoticeConfiguration : IEntityTypeConfiguration<Notice>
{
    public void Configure(EntityTypeBuilder<Notice> builder)
    {
        builder.ToTable("Notices");

        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Body).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.TargetRole).HasMaxLength(50);
        builder.Property(x => x.ActionUrl).HasMaxLength(300);
        builder.Property(x => x.Audience).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(20);

        // The feed always filters live notices by expiry and orders by publish time, so the
        // index is on (ExpiresAt, CreatedAt) rather than on each column separately.
        builder.HasIndex(x => new { x.ExpiresAt, x.CreatedAt });
        builder.HasIndex(x => x.Audience);
    }
}

internal sealed class NoticeReadConfiguration : IEntityTypeConfiguration<NoticeRead>
{
    public void Configure(EntityTypeBuilder<NoticeRead> builder)
    {
        builder.ToTable("NoticeReads");

        // One read receipt per user per notice. Without this a double-submitted mark-read
        // would leave two rows and an inflated unread count.
        builder.HasIndex(x => new { x.NoticeId, x.UserId }).IsUnique();

        // The unread badge counts "notices this user has not read", so this is the hot path.
        builder.HasIndex(x => x.UserId);

        // WithMany must name the existing Reads collection. A bare WithMany() tells EF there is no
// inverse, so it invents a shadow navigation, and because Notice also declares a Reads
// property EF creates a *second* foreign key (NoticeId1) alongside the real one. Rows then land
// in the shadow column while every read-state query filters on NoticeId, so a notice could
// never be marked read and the unread count would never fall.
builder.HasOne(x => x.Notice)
            .WithMany(x => x.Reads)
            .HasForeignKey(x => x.NoticeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");

        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Message).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.ActionUrl).HasMaxLength(300);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);

        // Drives the bell: unread-for-this-user, newest first.
        builder.HasIndex(x => new { x.UserId, x.ReadAt, x.CreatedAt });
    }
}