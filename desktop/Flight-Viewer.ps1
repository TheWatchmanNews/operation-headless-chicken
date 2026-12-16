$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$sources = @((Join-Path $env:OHC_SOURCE 'LidarViewer.cs'), (Join-Path $env:OHC_SOURCE 'FlightViewer.cs'))
Add-Type -Path $sources -ReferencedAssemblies System.dll, System.Core.dll, System.Windows.Forms.dll, System.Drawing.dll
[System.Windows.Forms.Application]::EnableVisualStyles()
[FlightViewer]::Run($env:OHC_STOP, [int]$env:OHC_LIDAR_PORT)
