@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1"
set "result=%errorlevel%"
if not "%result%"=="0" echo Removal failed. See the message above.
pause
exit /b %result%
