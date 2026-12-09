# SSIS: bulk claims import from CSV

Brokers send claims in bulk as CSV files. An SSIS package loads the file into a staging table, and a
stored procedure validates every row with the same rules the API uses. Good rows become `Submitted`
claims, each with an audit-trail entry. Bad rows are kept and marked `Rejected` with a reason.

```
claims_import.csv ──► [SSIS Data Flow] ──► stg.ClaimsImport ──► [Execute SQL] etl.usp_ImportClaimsFromStaging
                                                                     ├─► dbo.Claims (+ dbo.ClaimStatusChanges)
                                                                     └─► rejected rows keep a reason
```

**Why "land raw, validate in SQL"?** Every staging column is text, so a badly formatted value
(e.g. `28/11/2026`) never makes the package crash halfway. The row is rejected with a clear message instead.
Re-running the same file is safe because references that were already imported are rejected as duplicates.

> **No Visual Studio yet?** `database/03_import_csv_without_ssis.sql` does the same import from SSMS or
> VS Code: BULK INSERT loads the staging table, then the same validation procedure runs.
> Build the SSIS package below when you have Visual Studio, because that's what the job asks for.

## What you need

- SQL Server 2019/2022 **Developer** edition (free) with the database created by the API
- Visual Studio Community 2022 or 2026 with the **SQL Server Integration Services Projects 2022+** extension
  (Extensions → Manage Extensions → search "Integration Services"). VS Code can't design SSIS packages.

## 1. Create the staging table and procedure

Open `database/02_claims_import.sql` in SSMS and run it.

## 2. Create the SSIS project

1. Visual Studio → **New Project** → *Integration Services Project* → name it `SNMClaimTrack.ETL`.
2. Rename `Package.dtsx` to `ImportClaims.dtsx`.

## 3. Connection managers

1. **OLE DB connection**: right-click *Connection Managers* → *New OLE DB Connection* → server `localhost`
   (or `.`), database `SNMClaimTrack`, Windows authentication.
2. **Flat File connection** → browse to `database/sample-data/claims_import.csv`:
   - Tick **Unicode**, so every column is `DT_WSTR` and matches the `nvarchar` staging columns. This avoids
     needing a Data Conversion step.
   - Format *Delimited*, header row delimiter `{CR}{LF}`, tick *Column names in the first data row*.
   - On *Advanced*, set `Description` **OutputColumnWidth = 1000**. Leave the other columns at 50.
   - Tick *Retain null values from the source as null values* in the Flat File Source later.

> Tip: create a package parameter `CsvPath` and use it as the Flat File connection's `ConnectionString`
> expression. Then you can point the same package at any file.

## 4. Control Flow

Add three tasks and connect them with green (success) arrows:

| # | Task | Settings |
|---|------|----------|
| 1 | **Data Flow Task**: "Load CSV to staging" | see step 5 |
| 2 | **Execute SQL Task**: "Validate and import" | Connection: SNMClaimTrack · SQLStatement: `EXEC etl.usp_ImportClaimsFromStaging;` · ResultSet: None |
| 3 | *(optional)* **Execute SQL Task**: "Log summary" | `SELECT ImportStatus, COUNT(*) FROM stg.ClaimsImport GROUP BY ImportStatus;` |

## 5. Data Flow

1. **Flat File Source** → the Flat File connection.
2. **OLE DB Destination** → table `[stg].[ClaimsImport]`, *Table or view - fast load*.
3. *Mappings*: map the six CSV columns to the staging columns of the same name. Leave the other staging
   columns (`StagingId`, `LoadedAtUtc`, `ImportStatus`...) unmapped: their defaults fill them in.

## 6. Run it

Press **F5**. With the demo data (seeded by the API) you should get:

| Reference | Result | Reason |
|-----------|--------|--------|
| BRK-24001 | Imported | |
| BRK-24002 | Imported | |
| BRK-24003 | Imported | |
| BRK-24004 | Rejected | Unknown policy number |
| BRK-24005 | Rejected | Amount claimed exceeds the sum insured |
| BRK-24006 | Rejected | Incident date is not a valid date (`28/11/2026`) |
| BRK-24007 | Rejected | Missing required field (no description) |
| BRK-24001 (2nd) | Rejected | Duplicate reference within the file |

Check the results:

```sql
SELECT StagingId, ExternalReference, ImportStatus, ImportMessage, ClaimId FROM stg.ClaimsImport ORDER BY StagingId;
SELECT * FROM rpt.vw_ClaimDetail WHERE ClaimNumber LIKE 'IMP-%';
```

The imported claims also appear on the **Claims** page in the Angular app, with
"Imported from CSV (ref BRK-24001)" in their audit trail.

Run the package a second time: the three good rows are now rejected as *"already imported"*. That shows
the import is idempotent.

> **If valid rows are rejected with "Policy not in force"**: the demo policies start 2 to 10 months before
> the day you first ran the API. If you seeded the data long after November 2026, change the
> `IncidentDate` values in the CSV to recent dates.

## Talking points for an interview

- **Why staging?** It separates loading from business validation, keeps an audit of every row received,
  and makes re-runs safe.
- **Set-based validation.** Each rule is one `UPDATE` over all pending rows, not a row-by-row loop.
- **Transaction + `XACT_ABORT`.** Either the whole batch is processed or nothing is.
- **`MERGE ... ON 1 = 0` with `OUTPUT`.** This captures which staging row produced which new claim id,
  which a plain `INSERT ... OUTPUT` cannot do.
- **Next steps.** Schedule with a SQL Agent job, add an SSIS event handler that logs failures, and move
  processed files to an archive folder with a File System Task.
