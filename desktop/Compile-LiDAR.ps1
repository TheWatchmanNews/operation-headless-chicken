$ErrorActionPreference = 'Stop'
$output = Join-Path $PSScriptRoot '..\build\LiDAR'
New-Item -ItemType Directory -Path $output -Force | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$sources = @((Join-Path $PSScriptRoot 'LidarViewer.cs'), (Join-Path $PSScriptRoot 'FlightViewer.cs'))
$assembly = Join-Path $output 'OHC.Lidar.dll'
if (Test-Path -LiteralPath $assembly) { throw "Remove or move the previous build before compiling: $assembly" }
Add-Type -Path $sources -OutputAssembly $assembly -ReferencedAssemblies System.dll, System.Core.dll, System.Windows.Forms.dll, System.Drawing.dll
Get-FileHash -LiteralPath $assembly -Algorithm SHA256
