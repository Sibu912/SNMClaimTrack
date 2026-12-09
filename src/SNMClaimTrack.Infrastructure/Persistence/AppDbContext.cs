using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SNMClaimTrack.Domain.Entities;

namespace SNMClaimTrack.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<PremiumPayment> PremiumPayments => Set<PremiumPayment>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ClaimStatusChange> ClaimStatusChanges => Set<ClaimStatusChange>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();

    // SQL Server's datetime2 has no time zone, so EF reads values back with Kind = Unspecified.
    // Serialised to JSON they then have no "Z", and the browser treats them as local (SAST) time.
    // These converters stamp every DateTime read from the database as UTC. See RCA-001.
    private static readonly ValueConverter<DateTime, DateTime> UtcConverter =
        new(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private static readonly ValueConverter<DateTime?, DateTime?> NullableUtcConverter =
        new(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTime))
                    property.SetValueConverter(UtcConverter);
                else if (property.ClrType == typeof(DateTime?))
                    property.SetValueConverter(NullableUtcConverter);
            }
        }
    }
}
