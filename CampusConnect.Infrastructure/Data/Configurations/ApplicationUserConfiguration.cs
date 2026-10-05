using CampusConnect.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusConnect.Infrastructure.Data.Configurations;

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("AspNetUsers");

        builder.Property(x => x.FullName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.AvatarPath).HasMaxLength(260);
        builder.Property(x => x.IsDemoAccount).HasDefaultValue(false);
        builder.Property(x => x.IsActive).HasDefaultValue(true);

        // Enforces one account per email address in the database, not just in application
        // code. Identity has no built-in unique-email option, so the index is what makes
        // a duplicate signup impossible under concurrent requests.
        builder.HasIndex(x => x.NormalizedEmail)
            .IsUnique()
            .HasDatabaseName("IX_AspNetUsers_NormalizedEmail")
            .HasFilter("[NormalizedEmail] IS NOT NULL");
    }
}