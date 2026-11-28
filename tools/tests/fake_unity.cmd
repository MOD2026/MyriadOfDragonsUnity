@echo off
rem Launcher so Start-Process can run the fake Unity like an .exe and get a REAL process exit code.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0fake_unity.ps1" %*
exit /b %ERRORLEVEL%
