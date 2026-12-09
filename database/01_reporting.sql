/* =====================================================================================
   SNMClaimTrack: reporting objects (used by the SSRS reports, see docs/ssrs-reports.md)

   Run this AFTER the API has created the database (first `dotnet run` does that).
   Safe to re-run: every object uses CREATE OR ALTER.
   Requires SQL Server 2016 SP1 or later.
   ===================================================================================== */
USE SNMClaimTrack;
GO

IF SCHEMA_ID(N'rpt') IS NULL EXEC (N'CREATE SCHEMA rpt AUTHORIZATION dbo;');
GO

/* -------------------------------------------------------------------------------------
   One row per claim with its policy and client: the base for ad-hoc claims reporting.
   ------------------------------------------------------------------------------------- */
CREATE OR ALTER VIEW rpt.vw_ClaimDetail
AS
SELECT
    c.Id                                  AS ClaimId,
    c.ClaimNumber,
    c.Status,
    c.IncidentDate,
    c.AmountClaimed,
    c.AmountApproved,
    c.SubmittedAtUtc,
    c.LastUpdatedAtUtc,
    c.PaidAtUtc,
    p.PolicyNumber,
    p.ProductType,
    p.RiskArea,
    p.SumInsured,
    cl.FirstName + N' ' + cl.LastName     AS ClientName,
    cl.Suburb,
    -- How long the claim has been (or was) open, in days.
    DATEDIFF(DAY, c.SubmittedAtUtc,
        CASE
            WHEN c.Status = N'Paid'     THEN c.PaidAtUtc
            WHEN c.Status = N'Rejected' THEN c.LastUpdatedAtUtc
            ELSE SYSUTCDATETIME()
        END)                              AS DaysOpen
FROM dbo.Claims   AS c
JOIN dbo.Policies AS p  ON p.Id  = c.PolicyId
JOIN dbo.Clients  AS cl ON cl.Id = p.ClientId;
GO

/* -------------------------------------------------------------------------------------
   Claims by status for an incident-date range, optionally for one product.
   Statuses come back in workflow order (Submitted → Paid), not alphabetically.
   ------------------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE rpt.usp_ClaimsByStatus
    @FromDate    date         = NULL,
    @ToDate      date         = NULL,
    @ProductType nvarchar(20) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        d.Status,
        COUNT(*)                                AS ClaimCount,
        SUM(d.AmountClaimed)                    AS TotalClaimed,
        SUM(COALESCE(d.AmountApproved, 0))      AS TotalApproved,
        AVG(CAST(d.DaysOpen AS decimal(9, 1)))  AS AvgDaysOpen
    FROM rpt.vw_ClaimDetail AS d
    WHERE (@FromDate    IS NULL OR d.IncidentDate >= @FromDate)
      AND (@ToDate      IS NULL OR d.IncidentDate <= @ToDate)
      AND (@ProductType IS NULL OR d.ProductType  =  @ProductType)
    GROUP BY d.Status
    ORDER BY CASE d.Status
                WHEN N'Submitted'       THEN 1
                WHEN N'UnderAssessment' THEN 2
                WHEN N'Approved'        THEN 3
                WHEN N'Rejected'        THEN 4
                WHEN N'Paid'            THEN 5
             END;
END;
GO

/* -------------------------------------------------------------------------------------
   Loss ratio by product for a period: claims PAID in the period ÷ premiums COLLECTED for
   months in the period. Simplified cash-basis ratio (not earned premium / incurred claims).
   ------------------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE rpt.usp_LossRatioByProduct
    @FromMonth date,
    @ToMonth   date
AS
BEGIN
    SET NOCOUNT ON;

    -- Normalise to whole months.
    DECLARE @From date = DATEFROMPARTS(YEAR(@FromMonth), MONTH(@FromMonth), 1);
    DECLARE @To   date = EOMONTH(@ToMonth);

    WITH Premiums AS (
        SELECT p.ProductType, SUM(pp.Amount) AS PremiumsCollected
        FROM dbo.PremiumPayments AS pp
        JOIN dbo.Policies        AS p ON p.Id = pp.PolicyId
        WHERE pp.PeriodMonth BETWEEN @From AND @To
        GROUP BY p.ProductType
    ),
    Paid AS (
        SELECT p.ProductType, SUM(c.AmountApproved) AS ClaimsPaid, COUNT(*) AS ClaimsPaidCount
        FROM dbo.Claims   AS c
        JOIN dbo.Policies AS p ON p.Id = c.PolicyId
        WHERE c.Status = N'Paid'
          AND c.PaidAtUtc >= CAST(@From AS datetime2)
          AND c.PaidAtUtc <  DATEADD(DAY, 1, CAST(@To AS datetime2))
        GROUP BY p.ProductType
    ),
    Products AS (
        SELECT ProductType FROM Premiums
        UNION
        SELECT ProductType FROM Paid
    )
    SELECT
        pr.ProductType,
        COALESCE(pm.PremiumsCollected, 0)                                  AS PremiumsCollected,
        COALESCE(pd.ClaimsPaid, 0)                                         AS ClaimsPaid,
        COALESCE(pd.ClaimsPaidCount, 0)                                    AS ClaimsPaidCount,
        CAST(COALESCE(pd.ClaimsPaid, 0) / NULLIF(pm.PremiumsCollected, 0)
             AS decimal(9, 4))                                             AS LossRatio
    FROM Products      AS pr
    LEFT JOIN Premiums AS pm ON pm.ProductType = pr.ProductType
    LEFT JOIN Paid     AS pd ON pd.ProductType = pr.ProductType
    ORDER BY pr.ProductType;
END;
GO

/* -------------------------------------------------------------------------------------
   SLA exceptions: open tickets past their due time, and tickets that were resolved late.
   @AsAtUtc defaults to now (UTC). All ticket times are stored in UTC (see RCA-001).
   ------------------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE rpt.usp_SlaBreaches
    @AsAtUtc datetime2 = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET @AsAtUtc = COALESCE(@AsAtUtc, SYSUTCDATETIME());

    SELECT
        t.TicketNumber,
        t.Subject,
        t.Priority,
        t.Status,
        cl.FirstName + N' ' + cl.LastName                          AS ClientName,
        t.CreatedAtUtc,
        t.DueAtUtc,
        t.ResolvedAtUtc,
        CASE WHEN t.Status = N'Resolved' THEN N'Resolved late' ELSE N'Open and overdue' END AS BreachType,
        CAST(DATEDIFF(MINUTE, t.DueAtUtc,
             COALESCE(t.ResolvedAtUtc, @AsAtUtc)) / 60.0 AS decimal(9, 1))                AS HoursOverdue
    FROM dbo.SupportTickets AS t
    LEFT JOIN dbo.Clients   AS cl ON cl.Id = t.ClientId
    WHERE (t.Status <> N'Resolved' AND t.DueAtUtc < @AsAtUtc)
       OR (t.Status =  N'Resolved' AND t.ResolvedAtUtc > t.DueAtUtc)
    ORDER BY HoursOverdue DESC;
END;
GO

/* -------------------------------------------------------------------------------------
   Premiums collected per month and product for a year (good for a column chart).
   ------------------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE rpt.usp_MonthlyPremiumSummary
    @Year int
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        pp.PeriodMonth,
        DATENAME(MONTH, pp.PeriodMonth)  AS MonthName,
        p.ProductType,
        COUNT(DISTINCT pp.PolicyId)      AS PoliciesPaid,
        SUM(pp.Amount)                   AS PremiumsCollected
    FROM dbo.PremiumPayments AS pp
    JOIN dbo.Policies        AS p ON p.Id = pp.PolicyId
    WHERE YEAR(pp.PeriodMonth) = @Year
    GROUP BY pp.PeriodMonth, p.ProductType
    ORDER BY pp.PeriodMonth, p.ProductType;
END;
GO

/* Quick check:
EXEC rpt.usp_ClaimsByStatus;
EXEC rpt.usp_LossRatioByProduct @FromMonth = '2026-01-01', @ToMonth = '2026-12-01';
EXEC rpt.usp_SlaBreaches;
EXEC rpt.usp_MonthlyPremiumSummary @Year = 2026;
*/
