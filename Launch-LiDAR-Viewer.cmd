@echo off
setlocal
set "CHICKEN_LIDAR_DIR=%~dp0"
powershell.exe -NoLogo -NoProfile -STA -Command "$ErrorActionPreference = 'Stop'; Add-Type -AssemblyName System.Windows.Forms, System.Drawing; Add-Type -Path (Join-Path $env:CHICKEN_LIDAR_DIR 'desktop\LidarViewer.cs') -ReferencedAssemblies System.dll, System.Core.dll, System.Windows.Forms.dll, System.Drawing.dll; [System.Windows.Forms.Application]::EnableVisualStyles(); $viewer = New-Object LidarViewer; try { [System.Windows.Forms.Application]::Run($viewer) } finally { $viewer.Dispose() }"
if errorlevel 1 pause
