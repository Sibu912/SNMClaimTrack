/* =====================================================================================
   SNMClaimTrack: run the claims CSV import WITHOUT SSIS (from SSMS, or VS Code with the
   "SQL Server (mssql)" extension).

   It does the same two steps the SSIS package does (see docs/ssis-claims-import.md):
     1. load the raw CSV into stg.ClaimsImport   (BULK INSERT instead of an SSIS Data Flow)
     2. EXEC etl.usp_ImportClaimsFromStaging      (identical validation and import)

   Before running:
     - run 02_claims_import.sql once
     - set @CsvPath below to where the CSV is on YOUR PC

   Permissions: BULK INSERT reads the file as the SQL Server service account. With a full
   SQL Server instance, a file under C:\Users\... often gives "Operating system error 5
   (Access is denied)". If so, copy the CSV to C:\Temp\ and point @CsvPath there.
   LocalDB runs as you, so any folder works.
   ===================================================================================== */
USE SNMClaimTrack;
GO

-- BULK INSERT can't skip table columns, so it loads through a view of the six raw columns.
-- The other staging columns (StagingId, LoadedAtUtc, ImportStatus...) take their defaults.
CREATE OR ALTER VIEW stg.vw_ClaimsImport_Load
AS
SELECT ExternalReference, PolicyNumber, IncidentDate, Description, AmountClaimed, SubmittedBy
FROM stg.ClaimsImport;
GO

DECLARE @CsvPath nvarchar(400) = N'C:\Temp\claims_import.csv';   -- <== change this

DECLARE @Sql nvarchar(max) = N'
BULK INSERT stg.vw_ClaimsImport_Load
FROM ''' + REPLACE(@CsvPath, N'''', N'''''') + N'''
WITH (
    FORMAT = ''CSV'',        -- understands "quoted, values"
    FIRSTROW = 2,            -- skip the header row
    FIELDTERMINATOR = '','',
    ROWTERMINATOR = ''0x0a'', -- works for Windows (CRLF) and Unix (LF) files
    CODEPAGE = ''65001'',    -- UTF-8
    TABLOCK
);';

EXEC sys.sp_executesql @Sql;

-- If the file had Windows line endings, the last column keeps a stray carriage return.
UPDATE stg.ClaimsImport
   SET SubmittedBy = REPLACE(SubmittedBy, CHAR(13), N'')
 WHERE ImportStatus = N'Pending' AND SubmittedBy LIKE N'%' + CHAR(13) + N'%';

-- Same procedure the SSIS package calls: validates every row, imports the good ones.
EXEC etl.usp_ImportClaimsFromStaging;
GO
