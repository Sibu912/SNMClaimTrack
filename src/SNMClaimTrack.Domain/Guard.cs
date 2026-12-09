using SNMClaimTrack.Domain.Exceptions;

namespace SNMClaimTrack.Domain;

internal static class Guard
{
    public static string Required(string? value, string fieldName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"{fieldName} is required.");

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException($"{fieldName} cannot be longer than {maxLength} characters.");

        return trimmed;
    }

    public static string? Optional(string? value, string fieldName, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : Required(value, fieldName, maxLength);

    public static decimal Positive(decimal value, string fieldName)
    {
        if (value <= 0)
            throw new DomainException($"{fieldName} must be greater than zero.");
        return value;
    }
}
