@echo off
setlocal
set "result=0"
set "unattended="
set "offline="
set "probe=import sys,sysconfig; sys.exit(0 if sys.version_info[:2] == (3, 11) and sysconfig.get_platform() == 'win-amd64' else 1)"

:parse
if "%~1"=="" goto install
if /i "%~1"=="--offline" (
    set "offline=1"
    shift
    goto parse
)
if /i "%~1"=="--unattended" (
    set "unattended=1"
    shift
    goto parse
)
echo ERROR: Unknown option "%~1".
echo Usage: Install-Python-Dependencies.cmd [--offline] [--unattended]
exit /b 2

:install
cd /d "%~dp0" || goto failed
echo Operation Headless Chicken - Install Python dependencies
if not exist "requirements.txt" (
    echo ERROR: requirements.txt is missing. Extract the entire mode ZIP first.
    goto failed
)
if defined offline if not exist "wheelhouse\" (
    echo ERROR: The wheelhouse folder is missing. See "Preparing an offline installation" in INSTALL.md.
    goto failed
)
if exist ".venv\Scripts\python.exe" goto check_venv
py -3.11 -c "%probe%" >nul 2>&1
if errorlevel 1 (
    echo ERROR: Python 3.11 for 64-bit Windows and its py launcher are required.
    echo Install the Windows 64-bit Python 3.11 installer from python.org.
    echo Include the Python launcher and select Add Python to PATH during setup.
    echo Open a new Command Prompt and run this installer again. See INSTALL.md.
    set "result=3"
    goto finish
)
py -3.11 -m venv .venv
if errorlevel 1 goto failed

:check_venv
".venv\Scripts\python.exe" -c "%probe%" >nul 2>&1
if errorlevel 1 (
    echo ERROR: This package's .venv cannot run 64-bit Python 3.11.
    echo Rename the .venv folder to .venv-backup, then run this installer again.
    set "result=3"
    goto finish
)
if defined offline (
    ".venv\Scripts\python.exe" -m pip --disable-pip-version-check install --no-index --find-links wheelhouse -r requirements.txt
) else (
    ".venv\Scripts\python.exe" -m pip --disable-pip-version-check install -r requirements.txt
)
if errorlevel 1 goto failed
".venv\Scripts\python.exe" -m pip --disable-pip-version-check check
if errorlevel 1 goto failed
echo SUCCESS: Dependencies are installed in this package's .venv. Continue with INSTALL.md.
goto finish

:failed
set "result=1"
echo FAILED: Dependencies could not be installed. Read the details above and see INSTALL.md.

:finish
if not defined unattended pause
exit /b %result%
