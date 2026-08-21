@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0ExedraProfileSwitcherCLI_with_notice.ps1"
if errorlevel 1 pause
