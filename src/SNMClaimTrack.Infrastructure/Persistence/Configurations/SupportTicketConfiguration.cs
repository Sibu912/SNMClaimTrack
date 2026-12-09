using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SNMClaimTrack.Domain.Entities;

namespace SNMClaimTrack.Infrastructure.Persistence.Configurations;

public sealed class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> builder)
    {
        builder.ToTable("SupportTickets");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.TicketNumber).HasMaxLength(SupportTicket.TicketNumberMaxLength).IsRequired();
        builder.HasIndex(t => t.TicketNumber).IsUnique();

        builder.Property(t => t.Subject).HasMaxLength(SupportTicket.SubjectMaxLength).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(SupportTicket.DescriptionMaxLength).IsRequired();
        builder.Property(t => t.ResolutionNotes).HasMaxLength(SupportTicket.ResolutionMaxLength);

        builder.Property(t => t.Priority).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);

        // Supports the "open and past due" query used by the dashboard and the SLA report.
        builder.HasIndex(t => new { t.Status, t.DueAtUtc });

        builder.HasOne(t => t.Client)
            .WithMany()
            .HasForeignKey(t => t.ClientId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
