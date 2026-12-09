using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SNMClaimTrack.Domain.Entities;

namespace SNMClaimTrack.Infrastructure.Persistence.Configurations;

public sealed class PolicyConfiguration : IEntityTypeConfiguration<Policy>
{
    public void Configure(EntityTypeBuilder<Policy> builder)
    {
        builder.ToTable("Policies", t =>
        {
            t.HasCheckConstraint("CK_Policies_SumInsured_Positive", "[SumInsured] > 0");
            t.HasCheckConstraint("CK_Policies_Premium_Positive", "[MonthlyPremium] > 0");
            t.HasCheckConstraint("CK_Policies_Dates", "[EndDate] > [StartDate]");
        });
        builder.HasKey(p => p.Id);

        builder.Property(p => p.PolicyNumber).HasMaxLength(Policy.PolicyNumberMaxLength).IsRequired();
        builder.HasIndex(p => p.PolicyNumber).IsUnique();

        // Enums stored as text so SQL reports (SSRS) are readable without lookup tables.
        builder.Property(p => p.ProductType).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.RiskArea).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(p => p.Status);

        builder.Property(p => p.SumInsured).HasPrecision(18, 2);
        builder.Property(p => p.MonthlyPremium).HasPrecision(18, 2);

        builder.HasOne(p => p.Client)
            .WithMany()
            .HasForeignKey(p => p.ClientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(p => p.Payments)
            .WithOne(pp => pp.Policy)
            .HasForeignKey(pp => pp.PolicyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
