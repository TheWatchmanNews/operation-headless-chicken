@echo off
setlocal
cd /d "%~dp0"
if not exist ".venv\Scripts\python.exe" (
  py -3.11 -m venv .venv
  if errorlevel 1 exit /b 1
)
if /i "%~1"=="--offline" (
  if not exist "wheelhouse\" (
    echo Missing wheelhouse. See INSTALL.md.
    exit /b 1
  )
  ".venv\Scripts\python.exe" -m pip install --no-index --find-links wheelhouse -r requirements.txt
) else (
  ".venv\Scripts\python.exe" -m pip install -r requirements.txt
)
exit /b %errorlevel%
