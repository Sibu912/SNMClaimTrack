/* =====================================================================================
   SNMClaimTrack: bulk claims import (used by the SSIS package, see docs/ssis-claims-import.md)

   Pattern: "land raw, validate in SQL".
     1. SSIS loads the CSV as-is into stg.ClaimsImport (every column is text).
     2. etl.usp_ImportClaimsFromStaging validates each row with the same rules as the API,
        inserts the good rows as Submitted claims (with an audit-trail row), and marks the
        bad rows Rejected with a reason. Nothing is ever silently dropped.

   Run this AFTER the API has created the database. Safe to re-run.
   ===================================================================================== */
USE SNMClaimTrack;
GO

IF SCHEMA_ID(N'stg') IS NULL EXEC (N'CREATE SCHEMA stg AUTHORIZATION dbo;');
IF SCHEMA_ID(N'etl') IS NULL EXEC (N'CREATE SCHEMA etl AUTHORIZATION dbo;');
GO

IF OBJECT_ID(N'stg.ClaimsImport', N'U') IS NULL
BEGIN
    CREATE TABLE stg.ClaimsImport
    (
        StagingId          int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_ClaimsImport PRIMARY KEY,
        -- Raw values exactly as they arrived in the file.
        ExternalReference  nvarchar(50)   NULL,
        PolicyNumber       nvarchar(30)   NULL,
        IncidentDate       nvarchar(30)   NULL,
        Description        nvarchar(1000) NULL,
        AmountClaimed      nvarchar(30)   NULL,
        SubmittedBy        nvarchar(80)   NULL,
        -- Processing results.
        LoadedAtUtc        datetime2      NOT NULL CONSTRAINT DF_ClaimsImport_LoadedAtUtc DEFAULT (SYSUTCDATETIME()),
        ImportStatus       nvarchar(20)   NOT NULL CONSTRAINT DF_ClaimsImport_Status DEFAULT (N'Pending'), -- Pending | Imported | Rejected
        ImportMessage      nvarchar(400)  NULL,
        ProcessedAtUtc     datetime2      NULL,
        ClaimId            int            NULL
    );

    CREATE INDEX IX_ClaimsImport_Status ON stg.ClaimsImport (ImportStatus);
    CREATE INDEX IX_ClaimsImport_ExternalReference ON stg.ClaimsImport (ExternalReference);
END;
GO

CREATE OR ALTER PROCEDURE etl.usp_ImportClaimsFromStaging
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON; -- any runtime error rolls back the whole batch

    DECLARE @Now   datetime2 = SYSUTCDATETIME();
    DECLARE @Today date      = CAST(@Now AS date);

    BEGIN TRY
        BEGIN TRANSACTION;

        /* ---- 1. Validate. Each rule only looks at rows that are still Pending, so a row
                   gets the FIRST reason it fails on. Order matters. -------------------- */

        UPDATE stg.ClaimsImport
           SET ImportStatus = N'Rejected', ImportMessage = N'Missing required field'
         WHERE ImportStatus = N'Pending'
           AND (NULLIF(LTRIM(RTRIM(ExternalReference)), N'') IS NULL
             OR NULLIF(LTRIM(RTRIM(PolicyNumber)), N'')      IS NULL
             OR NULLIF(LTRIM(RTRIM(Description)), N'')       IS NULL
             OR NULLIF(LTRIM(RTRIM(SubmittedBy)), N'')       IS NULL);

        UPDATE stg.ClaimsImport
           SET ImportStatus = N'Rejected', ImportMessage = N'Incident date is not a valid date (use yyyy-MM-dd)'
         WHERE ImportStatus = N'Pending'
           AND TRY_CONVERT(date, IncidentDate, 23) IS NULL;

        UPDATE stg.ClaimsImport
           SET ImportStatus = N'Rejected', ImportMessage = N'Incident date is in the future'
         WHERE ImportStatus = N'Pending'
           AND TRY_CONVERT(date, IncidentDate, 23) > @Today;

        UPDATE stg.ClaimsImport
           SET ImportStatus = N'Rejected', ImportMessage = N'Amount claimed must be a number greater than zero'
         WHERE ImportStatus = N'Pending'
           AND COALESCE(TRY_CONVERT(decimal(18, 2), AmountClaimed), 0) <= 0;

        -- Already imported in an earlier run (idempotency: re-running the same file is safe).
        UPDATE s
           SET ImportStatus = N'Rejected', ImportMessage = N'Duplicate: this reference was already imported'
          FROM stg.ClaimsImport AS s
         WHERE s.ImportStatus = N'Pending'
           AND EXISTS (SELECT 1 FROM stg.ClaimsImport AS prev
                       WHERE prev.ImportStatus = N'Imported'
                         AND prev.ExternalReference = LTRIM(RTRIM(s.ExternalReference)));

        -- Same reference twice in this batch: keep the first row only.
        WITH Ranked AS (
            SELECT ImportStatus, ImportMessage,
                   ROW_NUMBER() OVER (PARTITION BY LTRIM(RTRIM(ExternalReference)) ORDER BY StagingId) AS rn
            FROM stg.ClaimsImport
            WHERE ImportStatus = N'Pending'
        )
        UPDATE Ranked
           SET ImportStatus = N'Rejected', ImportMessage = N'Duplicate reference within the file'
         WHERE rn > 1;

        UPDATE s
           SET ImportStatus = N'Rejected', ImportMessage = N'Unknown policy number'
          FROM stg.ClaimsImport AS s
         WHERE s.ImportStatus = N'Pending'
           AND NOT EXISTS (SELECT 1 FROM dbo.Policies AS p WHERE p.PolicyNumber = LTRIM(RTRIM(s.PolicyNumber)));

        UPDATE s
           SET ImportStatus = N'Rejected',
               ImportMessage = CONCAT(N'Policy not in force on the incident date (status ', p.Status,
                                      N', cover ', CONVERT(nvarchar(10), p.StartDate, 23),
                                      N' to ', CONVERT(nvarchar(10), p.EndDate, 23), N')')
          FROM stg.ClaimsImport AS s
          JOIN dbo.Policies     AS p ON p.PolicyNumber = LTRIM(RTRIM(s.PolicyNumber))
         WHERE s.ImportStatus = N'Pending'
           AND (p.Status <> N'Active'
             OR TRY_CONVERT(date, s.IncidentDate, 23) NOT BETWEEN p.StartDate AND p.EndDate);

        UPDATE s
           SET ImportStatus = N'Rejected', ImportMessage = N'Amount claimed exceeds the sum insured'
          FROM stg.ClaimsImport AS s
          JOIN dbo.Policies     AS p ON p.PolicyNumber = LTRIM(RTRIM(s.PolicyNumber))
         WHERE s.ImportStatus = N'Pending'
           AND TRY_CONVERT(decimal(18, 2), s.AmountClaimed) > p.SumInsured;

        /* ---- 2. Insert the valid rows as Submitted claims. MERGE ... ON 1 = 0 is used
                   (instead of INSERT) because its OUTPUT clause can return the staging id
                   next to the new claim id. ----------------------------------------------- */
        DECLARE @Inserted TABLE (StagingId int NOT NULL, ClaimId int NOT NULL, SubmittedBy nvarchar(80) NOT NULL, ExternalReference nvarchar(50) NOT NULL);

        MERGE dbo.Claims AS target
        USING (
            SELECT s.StagingId,
                   p.Id                                              AS PolicyId,
                   TRY_CONVERT(date, s.IncidentDate, 23)             AS IncidentDate,
                   LTRIM(RTRIM(s.Description))                       AS Description,
                   TRY_CONVERT(decimal(18, 2), s.AmountClaimed)      AS AmountClaimed,
                   LTRIM(RTRIM(s.SubmittedBy))                       AS SubmittedBy,
                   LTRIM(RTRIM(s.ExternalReference))                 AS ExternalReference
            FROM stg.ClaimsImport AS s
            JOIN dbo.Policies     AS p ON p.PolicyNumber = LTRIM(RTRIM(s.PolicyNumber))
            WHERE s.ImportStatus = N'Pending'
        ) AS src
        ON 1 = 0
        WHEN NOT MATCHED THEN
            INSERT (ClaimNumber, PolicyId, IncidentDate, Description, AmountClaimed, AmountApproved,
                    Status, SubmittedAtUtc, LastUpdatedAtUtc, PaidAtUtc, Version)
            VALUES (CONCAT(N'IMP-', CONVERT(char(6), @Now, 12), N'-', RIGHT(CONCAT(N'000000', src.StagingId), 6)),
                    src.PolicyId, src.IncidentDate, src.Description, src.AmountClaimed, NULL,
                    N'Submitted', @Now, @Now, NULL, NEWID())
        OUTPUT src.StagingId, inserted.Id, src.SubmittedBy, src.ExternalReference
          INTO @Inserted (StagingId, ClaimId, SubmittedBy, ExternalReference);

        -- Every claim gets its first audit-trail entry, exactly like the API does.
        INSERT INTO dbo.ClaimStatusChanges (ClaimId, FromStatus, ToStatus, ChangedBy, Note, ChangedAtUtc)
        SELECT i.ClaimId, NULL, N'Submitted', i.SubmittedBy,
               CONCAT(N'Imported from CSV (ref ', i.ExternalReference, N')'), @Now
        FROM @Inserted AS i;

        UPDATE s
           SET ImportStatus = N'Imported', ImportMessage = NULL, ClaimId = i.ClaimId,
               ExternalReference = i.ExternalReference
          FROM stg.ClaimsImport AS s
          JOIN @Inserted        AS i ON i.StagingId = s.StagingId;

        UPDATE stg.ClaimsImport
           SET ProcessedAtUtc = @Now
         WHERE ProcessedAtUtc IS NULL AND ImportStatus <> N'Pending';

        COMMIT TRANSACTION;

        /* ---- 3. Summary for the SSIS log / the person running it. ------------------------- */
        SELECT ImportStatus, COUNT(*) AS RowsProcessed
        FROM stg.ClaimsImport
        WHERE ProcessedAtUtc = @Now
        GROUP BY ImportStatus;

        SELECT StagingId, ExternalReference, PolicyNumber, ImportStatus, ImportMessage, ClaimId
        FROM stg.ClaimsImport
        WHERE ProcessedAtUtc = @Now
        ORDER BY StagingId;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW; -- let SSIS mark the task as failed, with the original error
    END CATCH;
END;
GO

/* Try it without SSIS:

INSERT INTO stg.ClaimsImport (ExternalReference, PolicyNumber, IncidentDate, Description, AmountClaimed, SubmittedBy)
VALUES (N'TEST-1', N'POL-100001', N'2026-11-20', N'Hail dented the bonnet', N'14500.00', N'Broker portal'),
       (N'TEST-2', N'POL-999999', N'2026-11-20', N'Unknown policy',         N'1000',     N'Broker portal');

EXEC etl.usp_ImportClaimsFromStaging;
*/
