using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SNMClaimTrack.Domain.Entities;

namespace SNMClaimTrack.Infrastructure.Persistence.Configurations;

public sealed class PremiumPaymentConfiguration : IEntityTypeConfiguration<PremiumPayment>
{
    public void Configure(EntityTypeBuilder<PremiumPayment> builder)
    {
        builder.ToTable("PremiumPayments", t =>
            t.HasCheckConstraint("CK_PremiumPayments_Amount_Positive", "[Amount] > 0"));
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Amount).HasPrecision(18, 2);

        // One premium per policy per month, enforced by the database as well as the domain.
        builder.HasIndex(p => new { p.PolicyId, p.PeriodMonth }).IsUnique();
    }
}
