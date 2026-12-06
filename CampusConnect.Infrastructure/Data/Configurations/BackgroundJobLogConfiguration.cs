using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class BackgroundJobLogConfiguration : IEntityTypeConfiguration<Domain.Entities.System.BackgroundJobLog>
{
    public void Configure(EntityTypeBuilder<Domain.Entities.System.BackgroundJobLog> builder)
    {
        builder.ToTable("BackgroundJobLogs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.JobName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Status).IsRequired().HasMaxLength(30);
        builder.Property(x => x.ErrorMessage).HasMaxLength(4000);

        builder.HasIndex(x => x.JobId);
        builder.HasIndex(x => x.StartedAt);
    }
}