using SNMClaimTrack.Domain.Rules;

namespace SNMClaimTrack.Domain.Entities;

public class Client
{
    public const int NameMaxLength = 50;
    public const int EmailMaxLength = 120;
    public const int PhoneMaxLength = 20;
    public const int SuburbMaxLength = 60;

    public int Id { get; private set; }
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string Phone { get; private set; } = string.Empty;
    public DateOnly DateOfBirth { get; private set; }
    public string Suburb { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public string FullName => $"{FirstName} {LastName}";

    private Client() { } // for EF Core

    public static Client Create(
        string firstName, string lastName, string email, string phone,
        DateOnly dateOfBirth, string suburb, DateTime nowUtc)
    {
        SlaPolicy.EnsureUtc(nowUtc, nameof(nowUtc));

        var client = new Client
        {
            FirstName = Guard.Required(firstName, "First name", NameMaxLength),
            LastName = Guard.Required(lastName, "Last name", NameMaxLength),
            Email = Guard.Required(email, "Email", EmailMaxLength).ToLowerInvariant(),
            Phone = Guard.Required(phone, "Phone", PhoneMaxLength),
            Suburb = Guard.Required(suburb, "Suburb", SuburbMaxLength),
            DateOfBirth = dateOfBirth,
            CreatedAtUtc = nowUtc
        };

        var age = client.AgeOn(DateOnly.FromDateTime(nowUtc));
        if (age is < 18 or > 100)
            throw new Exceptions.DomainException("Client must be between 18 and 100 years old.");

        return client;
    }

    /// <summary>Age in whole years on a given date (handles birthdays later in the year).</summary>
    public int AgeOn(DateOnly date)
    {
        var age = date.Year - DateOfBirth.Year;
        if (DateOfBirth > date.AddYears(-age)) age--;
        return age;
    }
}
