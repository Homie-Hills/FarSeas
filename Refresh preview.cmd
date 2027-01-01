@echo off
cd /d "%~dp0"
pwsh -NoProfile -File ".\New-Map.ps1"
if errorlevel 1 (
  pause
  exit /b 1
)
start "" "Preview\Procedural\Overview.png"
