# SNMClaimTrack: start the API and the Angular app on Windows.
# Run it by double-clicking start.cmd in the project folder (or: powershell -File scripts\start.ps1).
# It installs nothing on your PC. On the first run, dotnet and npm download the project's
# packages into the project folder, which needs internet and takes a few minutes.

param(
    # Force a SQL Server, e.g.  .\start.cmd -Server "(localdb)\MSSQLLocalDB"
    [string]$Server = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

function Say([string]$text, [string]$color = "Gray") { Write-Host $text -ForegroundColor $color }

Say ""
Say "=== SNMClaimTrack ===" "Cyan"

# --- 1. Check the tools ------------------------------------------------------------------
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Say "The .NET SDK was not found. Install the .NET 10 SDK from https://dotnet.microsoft.com/download" "Red"
    exit 1
}
$sdks = (& dotnet --list-sdks) -join "`n"
if ($sdks -notmatch "(?m)^10\.") {
    Say "The .NET 10 SDK was not found. Installed SDKs:`n$sdks" "Red"
    exit 1
}
if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    Say "Node.js / npm was not found. Install Node.js 24 LTS from https://nodejs.org" "Red"
    exit 1
}
Say ("Found .NET SDK 10 and Node.js " + (& node --version)) "Green"

# --- 2. Pick a SQL Server ------------------------------------------------------------------
# Default instance (MSSQLSERVER) -> "localhost"; a running named instance -> ".\NAME";
# otherwise LocalDB, which starts by itself when the app connects.
if ($Server -eq "") {
    $default = Get-Service -Name "MSSQLSERVER" -ErrorAction SilentlyContinue
    $named = Get-Service -Name 'MSSQL$*' -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq "Running" } | Select-Object -First 1

    if ($default -and $default.Status -eq "Running") {
        $Server = "localhost"
    }
    elseif ($named) {
        $Server = ".\" + $named.Name.Substring(6)   # "MSSQL$SQLEXPRESS" -> ".\SQLEXPRESS"
    }
    elseif (Get-Command sqllocaldb -ErrorAction SilentlyContinue) {
        $Server = "(localdb)\MSSQLLocalDB"
        if ($default) { Say "SQL Server (MSSQLSERVER) is installed but not running, so LocalDB will be used." "Yellow" }
    }
    else {
        Say "No running SQL Server and no LocalDB found. Start SQL Server (Services > SQL Server (MSSQLSERVER) > Start) and run this again." "Red"
        exit 1
    }
}

$connection = "Server=$Server;Database=SNMClaimTrack;Trusted_Connection=True;TrustServerCertificate=True"
$env:ConnectionStrings__DefaultConnection = $connection   # inherited by the API window
Say "Using SQL Server: $Server  (database SNMClaimTrack is created on first run)" "Green"

# --- 3. Check the ports are free -----------------------------------------------------------
foreach ($port in 5080, 4200) {
    $busy = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue
    if ($busy) {
        Say "Port $port is already in use. Is SNMClaimTrack already running? Close that window first." "Red"
        exit 1
    }
}

# --- 4. Start the API and the Angular app in their own windows ------------------------------
Say "Starting the API window..."
Start-Process -FilePath (Join-Path $PSScriptRoot "run-api.cmd")
Say "Starting the Angular window..."
Start-Process -FilePath (Join-Path $PSScriptRoot "run-client.cmd")

function Wait-ForUrl([string]$url, [int]$seconds, [string]$name) {
    Say "Waiting for the $name at $url (first run can take a few minutes)..."
    $deadline = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 5
            if ($response.StatusCode -eq 200) { Say "$name is up." "Green"; return $true }
        }
        catch { Start-Sleep -Seconds 3 }
    }
    Say "$name did not start in time. Check its window for errors." "Red"
    return $false
}

$apiUp = Wait-ForUrl "http://localhost:5080/health" 300 "API"
$clientUp = Wait-ForUrl "http://localhost:4200" 600 "Angular app"

if ($apiUp -and $clientUp) {
    Start-Process "http://localhost:4200"
    Start-Process "http://localhost:5080/swagger"
    Say ""
    Say "SNMClaimTrack is running:" "Cyan"
    Say "  App:     http://localhost:4200"
    Say "  Swagger: http://localhost:5080/swagger"
    Say "  SQL:     $Server, database SNMClaimTrack (open it in SSMS)"
    Say "To stop it, close the 'SNMClaimTrack API' and 'SNMClaimTrack Angular' windows."
}
