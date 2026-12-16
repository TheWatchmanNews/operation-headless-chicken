@echo off
setlocal
cd /d "%~dp0"
where py >nul 2>&1
if errorlevel 1 (
    python -B "%~dp0build_packages.py" %*
) else (
    py -3 -B "%~dp0build_packages.py" %*
)
if errorlevel 1 exit /b 1
