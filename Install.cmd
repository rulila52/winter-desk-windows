@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" -Launch
set "result=%errorlevel%"
if not "%result%"=="0" echo Installation failed. See the message above.
pause
exit /b %result%
