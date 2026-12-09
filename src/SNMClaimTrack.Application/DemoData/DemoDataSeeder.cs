using Microsoft.Extensions.Logging;
using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Rules;

namespace SNMClaimTrack.Application.DemoData;

/// <summary>
/// Fills an empty database with realistic demo data. Everything is created through the domain
/// methods (Claim.Submit, TransitionTo, RecordPayment...) so the data always obeys the business rules.
/// Dates are relative to "now", so the dashboard always shows a mix of on-time and breached tickets.
/// Fixed reference numbers (POL-100001...) are used so the sample CSV in /database can refer to them.
/// All people are fictional.
/// </summary>
public sealed class DemoDataSeeder(
    IClientRepository clients,
    IPolicyRepository policies,
    IClaimRepository claims,
    ISupportTicketRepository tickets,
    IUnitOfWork unitOfWork,
    TimeProvider time,
    ILogger<DemoDataSeeder> logger)
{
    public async Task<bool> SeedAsync(CancellationToken ct = default)
    {
        if (await clients.AnyAsync(ct))
        {
            logger.LogInformation("Demo data skipped: database already has clients");
            return false;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var created = now.AddMonths(-11);

        // --- Clients -------------------------------------------------------------------------
        Client NewClient(string first, string last, string phone, DateOnly dob, string suburb)
        {
            var email = $"{first}.{last.Replace(" ", "")}@example.com".ToLowerInvariant();
            var client = Client.Create(first, last, email, phone, dob, suburb, created);
            clients.Add(client);
            return client;
        }

        var thabo = NewClient("Thabo", "Nkosi", "082 555 0101", new DateOnly(2003, 4, 12), "Soweto");
        var lerato = NewClient("Lerato", "Mokoena", "083 555 0102", new DateOnly(1997, 8, 30), "Sandton");
        var pieter = NewClient("Pieter", "van der Merwe", "084 555 0103", new DateOnly(1981, 2, 15), "Centurion");
        var ayesha = NewClient("Ayesha", "Patel", "072 555 0104", new DateOnly(1990, 11, 3), "Fordsburg");
        var sipho = NewClient("Sipho", "Dlamini", "073 555 0105", new DateOnly(1962, 6, 21), "Randburg");
        var nomvula = NewClient("Nomvula", "Khumalo", "076 555 0106", new DateOnly(1988, 1, 9), "Midrand");
        var johan = NewClient("Johan", "Botha", "079 555 0107", new DateOnly(1975, 9, 27), "Roodepoort");
        var zanele = NewClient("Zanele", "Mthembu", "081 555 0108", new DateOnly(1994, 5, 18), "Bryanston");

        // --- Policies + monthly premiums -----------------------------------------------------
        var policyNo = 100000;
        Policy NewPolicy(Client client, ProductType product, RiskArea area, decimal sumInsured, int monthsAgo, bool missLatestPayment = false)
        {
            var firstOfThisMonth = new DateOnly(today.Year, today.Month, 1);
            var start = firstOfThisMonth.AddMonths(-monthsAgo);
            var issuedAt = Utc(start.AddDays(-3), 10);

            var quote = QuoteCalculator.Calculate(
                new QuoteInput(product, sumInsured, client.AgeOn(start), area, PriorClaimsLast3Years: 0));

            var policy = Policy.Create(client, $"POL-{++policyNo}", product, area, sumInsured,
                quote.MonthlyPremium, start, issuedAt);
            policies.Add(policy);

            for (var period = start; period <= firstOfThisMonth; period = period.AddMonths(1))
            {
                if (missLatestPayment && period == firstOfThisMonth) break;
                var paidAt = Min(Utc(period.AddDays(1), 8), now.AddHours(-1));
                policy.RecordPayment(policy.MonthlyPremium, period, paidAt);
            }

            return policy;
        }

        var p1 = NewPolicy(thabo, ProductType.Motor, RiskArea.High, 180_000m, 10);
        var p2 = NewPolicy(lerato, ProductType.Motor, RiskArea.Low, 450_000m, 9);
        var p3 = NewPolicy(lerato, ProductType.Home, RiskArea.Low, 2_800_000m, 9);
        var p4 = NewPolicy(pieter, ProductType.Home, RiskArea.Medium, 1_650_000m, 8);
        var p5 = NewPolicy(ayesha, ProductType.Motor, RiskArea.Medium, 260_000m, 7);
        var p6 = NewPolicy(sipho, ProductType.Motor, RiskArea.Medium, 320_000m, 6);
        var p7 = NewPolicy(nomvula, ProductType.Home, RiskArea.Medium, 1_200_000m, 5);
        var p8 = NewPolicy(johan, ProductType.Motor, RiskArea.High, 210_000m, 4, missLatestPayment: true);
        _ = NewPolicy(zanele, ProductType.Home, RiskArea.Low, 3_500_000m, 3);
        _ = NewPolicy(zanele, ProductType.Motor, RiskArea.Low, 380_000m, 2);

        // --- Claims with full audit history ----------------------------------------------------
        var claimNo = 200000;
        const string callCentre = "Call centre: K. Naidoo";
        const string assessor = "Assessor: M. Venter";
        const string manager = "Claims manager: R. Govender";
        const string finance = "Finance: P. Mahlangu";

        Claim NewClaim(Policy policy, int daysAgo, string description, decimal amount)
        {
            var incident = today.AddDays(-daysAgo);
            var submittedAt = Min(Utc(incident.AddDays(1), 9), now.AddHours(-2));
            var claim = Claim.Submit(policy, $"CLM-{++claimNo}", incident, description, amount, callCentre, submittedAt);
            claims.Add(claim);
            return claim;
        }

        void Move(Claim claim, ClaimStatus to, string actor, int daysAfterIncident, string? note = null, decimal? approved = null)
        {
            var at = Min(Utc(claim.IncidentDate.AddDays(daysAfterIncident), 14), now.AddHours(-1));
            claim.TransitionTo(to, actor, note, approved, at);
        }

        var c1 = NewClaim(p1, 150, "Rear-ended at traffic lights on Jan Smuts Avenue. Bumper and boot damaged.", 38_500m);
        Move(c1, ClaimStatus.UnderAssessment, assessor, 2, "Vehicle booked at approved panel beater");
        Move(c1, ClaimStatus.Approved, manager, 7, "Approved per panel beater quote", 35_200m);
        Move(c1, ClaimStatus.Paid, finance, 12, "EFT to panel beater");

        var c2 = NewClaim(p4, 120, "Burst geyser flooded the ceiling and damaged the passage floor.", 46_000m);
        Move(c2, ClaimStatus.UnderAssessment, assessor, 1);
        Move(c2, ClaimStatus.Approved, manager, 6, "Excess of R4,250 deducted", 41_750m);
        Move(c2, ClaimStatus.Paid, finance, 9);

        var c3 = NewClaim(p2, 25, "Windscreen cracked by a stone on the N1 near Midrand.", 6_800m);
        Move(c3, ClaimStatus.UnderAssessment, assessor, 3);
        Move(c3, ClaimStatus.Approved, manager, 8, "Glass claim, no excess", 6_800m);

        var c4 = NewClaim(p7, 10, "Hail damage to roof tiles and gutters.", 72_000m);
        Move(c4, ClaimStatus.UnderAssessment, assessor, 3, "Roof inspection scheduled");

        _ = NewClaim(p5, 3, "Vehicle stolen from a shopping centre parking lot. Police case opened.", 255_000m);

        var c6 = NewClaim(p6, 60, "Side mirror and door scratched in a parking lot. No third-party details.", 9_400m);
        Move(c6, ClaimStatus.UnderAssessment, assessor, 2);
        Move(c6, ClaimStatus.Rejected, manager, 5, "Inspection found long-term wear and tear, which the policy excludes.");

        _ = NewClaim(p8, 2, "Hit a pothole on Main Reef Road. Two tyres and a rim damaged.", 12_600m);

        var c8 = NewClaim(p3, 75, "Lightning strike damaged the gate motor and electrical wiring.", 18_900m);
        Move(c8, ClaimStatus.UnderAssessment, assessor, 1);
        Move(c8, ClaimStatus.Approved, manager, 4, "Electrician's report confirms lightning surge", 16_400m);
        Move(c8, ClaimStatus.Paid, finance, 6);

        // --- Support tickets: a mix of on-time, at-risk and breached --------------------------
        var ticketNo = 300000;
        SupportTicket NewTicket(Client? client, TicketPriority priority, double hoursAgo, string subject, string description)
        {
            var ticket = SupportTicket.Open($"TKT-{++ticketNo}", subject, description, priority, client, now.AddHours(-hoursAgo));
            tickets.Add(ticket);
            return ticket;
        }

        NewTicket(thabo, TicketPriority.Critical, 6, "Cannot log in to the client portal",
            "Client gets 'account locked' after one attempt and cannot track his claim.").StartWork();

        NewTicket(ayesha, TicketPriority.High, 3, "Needs claim number for police case",
            "Vehicle theft claim. The police station needs our claim reference today.");

        NewTicket(lerato, TicketPriority.Medium, 30, "Premium debited twice this month",
            "Bank statement shows two debit orders for the Motor policy premium.");

        NewTicket(pieter, TicketPriority.Low, 20, "Request updated policy schedule",
            "Bond holder needs a current policy schedule for the Home policy.");

        var t5 = NewTicket(nomvula, TicketPriority.High, 48, "Assessor has not made contact",
            "Hail claim submitted, no call from an assessor yet.");
        t5.Resolve("Assessor called the client and booked a roof inspection.", now.AddHours(-43));

        var t6 = NewTicket(sipho, TicketPriority.Medium, 96, "Disputes rejected claim",
            "Client disagrees with the wear-and-tear finding on his parking lot claim.");
        t6.StartWork();
        t6.Resolve("Claims manager reviewed the photos and upheld the decision. Explained the exclusion to the client.", now.AddHours(-66));

        var t7 = NewTicket(null, TicketPriority.Low, 144, "Broker request: Motor product brochure",
            "Broker asked for the latest Motor product brochure and rating guide.");
        t7.Resolve("Brochure emailed to the broker.", now.AddHours(-134));

        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Demo data seeded: 8 clients, 10 policies, 8 claims, 7 tickets");
        return true;
    }

    private static DateTime Utc(DateOnly date, int hour) =>
        date.ToDateTime(new TimeOnly(hour, 0), DateTimeKind.Utc);

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
