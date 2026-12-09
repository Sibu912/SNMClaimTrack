@echo off
rem Double-click to start SNMClaimTrack (API + Angular app). See scripts\start.ps1.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\start.ps1" %*
echo.
pause
