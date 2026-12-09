@echo off
title SNMClaimTrack Angular
cd /d "%~dp0..\client"
if exist node_modules goto serve
echo Installing npm packages. First run only, this takes a few minutes...
call npm install
if errorlevel 1 goto failed
:serve
echo Starting the Angular app on http://localhost:4200 ...
set NG_CLI_ANALYTICS=false
call npm start
echo.
echo The Angular app has stopped. Press a key to close this window.
pause >nul
goto :eof
:failed
echo.
echo npm install failed. Check your internet connection and the messages above.
pause >nul
