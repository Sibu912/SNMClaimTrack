# SSRS: operational reports

Three paginated reports built on the stored procedures in `database/01_reporting.sql`. Reports call
stored procedures, never raw tables, so the SQL can be tuned or changed without editing the reports.

| Report | Stored procedure | Parameters | Visual |
|--------|------------------|------------|--------|
| Claims by Status | `rpt.usp_ClaimsByStatus` | `@FromDate`, `@ToDate`, `@ProductType` (all optional) | Table + bar chart |
| Loss Ratio by Product | `rpt.usp_LossRatioByProduct` | `@FromMonth`, `@ToMonth` | Table with red/green ratio |
| SLA Breaches | `rpt.usp_SlaBreaches` | `@AsAtUtc` (optional) | Table with conditional formatting |
| *(bonus)* Monthly Premiums | `rpt.usp_MonthlyPremiumSummary` | `@Year` | Column chart by product |

## What you need

- SQL Server Developer edition with **Reporting Services** (or Power BI Report Server), *or* just
  **Report Builder** to design and preview locally
- Visual Studio 2022 with the **Microsoft Reporting Services Projects** extension (optional; Report Builder is enough)
- `database/01_reporting.sql` run against the `SNMClaimTrack` database

## 1. Shared data source

Report Server Project (or Report Builder) → **Data Sources** → *New*:

- Name `SNMClaimTrack`, type *Microsoft SQL Server*
- Connection string `Data Source=localhost;Initial Catalog=SNMClaimTrack`
- Credentials: Windows authentication

## 2. Report: Claims by Status

1. Add a report → **Dataset** `ClaimsByStatus` → *Query type: Stored Procedure* → `rpt.usp_ClaimsByStatus`.
   SSRS creates the three report parameters automatically.
2. For each parameter tick **Allow null value** so the report runs unfiltered by default.
3. `@ProductType`: *Available values* → specify `Motor` and `Home` (plus "(Null)" for all).
4. Add a **Table**: Status · ClaimCount · TotalClaimed · TotalApproved · AvgDaysOpen.
   Format the money columns with `R #,##0.00`.
5. Add a **Bar chart**: Category group = `Status`, Value = `Sum(ClaimCount)`.

## 3. Report: Loss Ratio by Product

1. Dataset → `rpt.usp_LossRatioByProduct`. Set default values for the parameters:
   - `@FromMonth`: `=DateSerial(Year(Today()), 1, 1)`
   - `@ToMonth`: `=Today()`
2. Table: ProductType · PremiumsCollected · ClaimsPaid · ClaimsPaidCount · LossRatio.
3. Format `LossRatio` as a percentage (`0.0%`) and set its **Color** property to an expression:

   ```vb
   =IIF(IsNothing(Fields!LossRatio.Value), "Gray",
        IIF(Fields!LossRatio.Value > 1, "Red",
        IIF(Fields!LossRatio.Value > 0.7, "DarkOrange", "Green")))
   ```

4. Footer row: totals with `=Sum(Fields!PremiumsCollected.Value)` and so on. For the overall ratio use
   `=Sum(Fields!ClaimsPaid.Value) / IIF(Sum(Fields!PremiumsCollected.Value) = 0, Nothing, Sum(Fields!PremiumsCollected.Value))`.
   Don't average the per-product ratios: that gives the wrong answer.

## 4. Report: SLA Breaches

1. Dataset → `rpt.usp_SlaBreaches`, `@AsAtUtc` allow null (null means "now").
2. Table: TicketNumber · Subject · Priority · ClientName · DueAtUtc · BreachType · HoursOverdue.
3. Times are stored in **UTC**. Show them in South African time with an expression:
   `=DateAdd("h", 2, Fields!DueAtUtc.Value)` (SAST has no daylight saving, so +2 is always right).
   Label the column "Due (SAST)". This is the same UTC lesson as [RCA-001](root-cause-analysis/RCA-001-sla-timezone.md).
4. Row **BackgroundColor**:

   ```vb
   =IIF(Fields!Priority.Value = "Critical", "MistyRose", "White")
   ```

5. Sort by `HoursOverdue` descending. Add a report header showing the run time: `="As at " & Format(Now(), "dd MMM yyyy HH:mm")`.

## 5. Deploy (optional)

Project properties → *TargetServerURL* = `http://localhost/ReportServer` → right-click the project →
**Deploy**. Then browse to `http://localhost/Reports`. You can add an email subscription to the SLA report
so the support manager gets it every morning at 08:00.

## Talking points for an interview

- **Why stored procedures behind reports?** One place to optimise. Permissions can be granted on
  `EXECUTE` only, and the API, SSRS and any future Power BI report all read the same numbers.
- **Enums stored as text** (`'UnderAssessment'`), so reports are readable without lookup joins.
- **UTC storage, local display**: convert at the edge (the report or the browser), never in the data.
