@echo off
rem AniGame Battle Log Analyzer: starts the local web API + UI and opens it in the browser.
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo The .NET SDK was not found. Install the .NET 8 SDK or newer from https://dotnet.microsoft.com/download
  pause
  exit /b 1
)
echo Starting the AniGame Battle Log Analyzer...
echo   UI:      http://localhost:5080/
echo   Swagger: http://localhost:5080/swagger
echo Close this window (or press Ctrl+C) to stop it.
start "" /b cmd /c "timeout /t 8 >nul & start http://localhost:5080/"
dotnet run --urls http://localhost:5080
pause
