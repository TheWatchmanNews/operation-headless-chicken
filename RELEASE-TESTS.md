# Optional regression tests and future coverage

The owner completed the revised installer checks with Python 3.13 alone and then Python 3.11 alongside it, plus native USB 3DOF and archive checksum checks. See VERIFICATION.md. This page is a repeatable test recipe for future changes and community reports.

Use a fresh Windows x64 VM or spare PC with its own OpenTrack configuration. Use a disposable test environment for the offline checks. Complete the tests for one tracking configuration at a time.

## Revised launcher regression

From the folder containing the verified LiDAR ZIP, extract the ZIP into a new test directory.

```powershell
Expand-Archive -LiteralPath '.\OHC-LiDAR-6DOF-Review.zip' -DestinationPath '.\ohc-lidar-launcher-test'
```

```powershell
Set-Location -LiteralPath '.\ohc-lidar-launcher-test\OHC-LiDAR-6DOF-Review'
```

```powershell
cmd /c Launch-LiDAR-Viewer.cmd
```

Confirm the viewer opens, responds and closes. If Windows can see the LiDAR, select its COM port and verify that frames arrive. Report whether the device was present.

## Revised dependency installer

In disposable Windows before installing Python, double-click the installer and confirm the prerequisite message stays visible. Then run the unattended check from an extracted mode folder.

```powershell
cmd /c Install-Python-Dependencies.cmd --unattended
```

```powershell
$LASTEXITCODE
```

Expect exit 3 without compatible Python and exit 0 after a successful install. If offline mode cannot find its wheelhouse or use its contents, expect exit 1. Repeat with only an incompatible Python version available if practical. With Python 3.11 x64 installed, check that the interactive success message stays visible.

## Fresh installation with internet access disabled

On a connected PC with a compatible Python 3.11 x64 installation, run the following from each freshly extracted mode package. Keep its wheelhouse with that mode.

```powershell
py -3.11 -m pip download --only-binary=:all: -r requirements.txt --dest wheelhouse
```

Copy the extracted packages, their wheelhouses and the required installers to the fresh test environment. Install Python and OpenTrack, then disable internet access in that environment. Keep a local network available for Wi-Fi device tests. From each mode's package directory, run the following commands separately.

```powershell
cmd /c Install-Python-Dependencies.cmd --offline --unattended
```

```powershell
& .\.venv\Scripts\python.exe -m pip check
```

```powershell
& .\.venv\Scripts\python.exe -B .\desktop\ohc.py self-test
```

Follow that mode's [installation guide](INSTALL.md) to configure its USB device or local network endpoint and import its OpenTrack profile. Once OpenTrack and the selected input are ready, launch tracking from that mode's package.

```powershell
cmd /c Start-Tracking.cmd
```

Record the Windows version, mode, dependency and self-test output, and whether the OpenTrack preview moved while internet access was off. Verify rotation in all modes and X/Y/Z in both 6DOF modes. In LiDAR mode, briefly cover the reflector and confirm translation holds while rotation continues. A VM without USB device access can verify launch and dependency installation only.
