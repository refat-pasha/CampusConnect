using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<Domain.Entities.System.AuditLog>
{
    public void Configure(EntityTypeBuilder<Domain.Entities.System.AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntityName).IsRequired().HasMaxLength(120);
        builder.Property(x => x.ActorName).HasMaxLength(150);
        builder.Property(x => x.CorrelationId).HasMaxLength(64);
        builder.Property(x => x.Summary).HasMaxLength(500);

        // Free text, but bounded so a pathological entity name cannot produce an unbounded column.
        builder.Property(x => x.ChangedFields).HasMaxLength(1000);

        // An IP is at most 45 characters (a full IPv6 with scope form).
        builder.Property(x => x.IpAddress).HasMaxLength(45);

        // Stored as a string rather than the enum int so a report written later still reads
        // "Published" even if the enum is renumbered by a later migration.
        builder.Property(x => x.Action).HasConversion<string>().HasMaxLength(20);

        // The viewer filters by time and then narrows by entity or actor, newest first.
        // Ids are time-ordered, so OccurredAt is the only useful ordering key here.
        builder.HasIndex(x => x.OccurredAt);
        builder.HasIndex(x => new { x.EntityName, x.EntityId });
        builder.HasIndex(x => x.ActorId);
        builder.HasIndex(x => x.CorrelationId);
    }
}