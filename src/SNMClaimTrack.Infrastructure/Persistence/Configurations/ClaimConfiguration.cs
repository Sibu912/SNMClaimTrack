using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SNMClaimTrack.Domain.Entities;

namespace SNMClaimTrack.Infrastructure.Persistence.Configurations;

public sealed class ClaimConfiguration : IEntityTypeConfiguration<Claim>
{
    public void Configure(EntityTypeBuilder<Claim> builder)
    {
        builder.ToTable("Claims", t =>
        {
            t.HasCheckConstraint("CK_Claims_AmountClaimed_Positive", "[AmountClaimed] > 0");
            t.HasCheckConstraint("CK_Claims_Approved_NotAboveClaimed",
                "[AmountApproved] IS NULL OR ([AmountApproved] > 0 AND [AmountApproved] <= [AmountClaimed])");
        });
        builder.HasKey(c => c.Id);

        builder.Property(c => c.ClaimNumber).HasMaxLength(Claim.ClaimNumberMaxLength).IsRequired();
        builder.HasIndex(c => c.ClaimNumber).IsUnique();

        builder.Property(c => c.Description).HasMaxLength(Claim.DescriptionMaxLength).IsRequired();
        builder.Property(c => c.AmountClaimed).HasPrecision(18, 2);
        builder.Property(c => c.AmountApproved).HasPrecision(18, 2);

        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(c => c.Status);

        // Optimistic concurrency: UPDATE ... WHERE Id = @id AND Version = @originalVersion.
        // If another user saved first, no row matches and EF throws DbUpdateConcurrencyException.
        builder.Property(c => c.Version).IsConcurrencyToken();

        builder.HasOne(c => c.Policy)
            .WithMany()
            .HasForeignKey(c => c.PolicyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.History)
            .WithOne(h => h.Claim)
            .HasForeignKey(h => h.ClaimId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
