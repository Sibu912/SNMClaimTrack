namespace SNMClaimTrack.Domain.Exceptions;

/// <summary>A business rule was broken. The API returns this as HTTP 400.</summary>
public class DomainException(string message) : Exception(message);

/// <summary>The requested record does not exist. The API returns this as HTTP 404.</summary>
public sealed class NotFoundException(string entity, object key)
    : Exception($"{entity} '{key}' was not found.");

/// <summary>
/// Someone else changed the record after it was loaded. The API returns this as HTTP 409,
/// so the user reloads instead of silently overwriting another person's work.
/// </summary>
public sealed class ConcurrencyConflictException(string message) : Exception(message);
