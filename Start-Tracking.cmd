@echo off
setlocal
cd /d "%~dp0"
call OHC.cmd run %*
if errorlevel 1 pause
