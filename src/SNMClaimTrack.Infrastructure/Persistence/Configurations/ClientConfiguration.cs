using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SNMClaimTrack.Domain.Entities;

namespace SNMClaimTrack.Infrastructure.Persistence.Configurations;

public sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> builder)
    {
        builder.ToTable("Clients");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.FirstName).HasMaxLength(Client.NameMaxLength).IsRequired();
        builder.Property(c => c.LastName).HasMaxLength(Client.NameMaxLength).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(Client.EmailMaxLength).IsRequired();
        builder.Property(c => c.Phone).HasMaxLength(Client.PhoneMaxLength).IsRequired();
        builder.Property(c => c.Suburb).HasMaxLength(Client.SuburbMaxLength).IsRequired();

        builder.Ignore(c => c.FullName);

        // The database enforces uniqueness too, in case two requests race past the service check.
        builder.HasIndex(c => c.Email).IsUnique();
        builder.HasIndex(c => new { c.LastName, c.FirstName });
    }
}
