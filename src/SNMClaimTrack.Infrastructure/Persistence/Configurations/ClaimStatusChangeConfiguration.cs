using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SNMClaimTrack.Domain.Entities;

namespace SNMClaimTrack.Infrastructure.Persistence.Configurations;

public sealed class ClaimStatusChangeConfiguration : IEntityTypeConfiguration<ClaimStatusChange>
{
    public void Configure(EntityTypeBuilder<ClaimStatusChange> builder)
    {
        builder.ToTable("ClaimStatusChanges");
        builder.HasKey(h => h.Id);

        builder.Property(h => h.FromStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(h => h.ToStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(h => h.ChangedBy).HasMaxLength(Claim.ActorMaxLength).IsRequired();
        builder.Property(h => h.Note).HasMaxLength(Claim.NoteMaxLength);

        builder.HasIndex(h => new { h.ClaimId, h.ChangedAtUtc });
    }
}
