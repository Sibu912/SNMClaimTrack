using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Domain.Exceptions;

namespace SNMClaimTrack.Infrastructure.Persistence;

/// <summary>Wraps SaveChanges and turns database errors into exceptions the API understands.</summary>
public sealed class UnitOfWork(AppDbContext db) : IUnitOfWork
{
    private const int UniqueConstraintViolation = 2627;
    private const int UniqueIndexViolation = 2601;

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException(
                "This record was changed by someone else while you were working on it. Reload it and try again.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: UniqueConstraintViolation or UniqueIndexViolation })
        {
            throw new DomainException("A record with the same unique value already exists.");
        }
    }
}
