@echo off
title SNMClaimTrack API
cd /d "%~dp0..\src\SNMClaimTrack.Api"
echo Starting the API on http://localhost:5080 ...
echo The first run restores NuGet packages and creates the database. Please wait.
echo.
dotnet run --launch-profile http
echo.
echo The API has stopped. Read any error above, then press a key to close this window.
pause >nul
