@echo off
setlocal
cd /d "%~dp0"
if exist ".venv\Scripts\python.exe" (
  ".venv\Scripts\python.exe" -B -s "desktop\ohc.py" %*
) else (
  py -3.11 -B -s "desktop\ohc.py" %*
)
exit /b %errorlevel%
