@echo off
cd /d "%~dp0"
dotnet Preview\Survey.dll
if errorlevel 1 (
  pause
  exit /b 1
)
start "" "Chart.html"
