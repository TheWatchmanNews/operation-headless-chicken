# Verification record

## Original hardware evidence

- Standalone tracker. ESP32-S3 16 MB flash and 8 MB embedded PSRAM were verified before flashing. The MPU6050 read WHO_AM_I 0x68, with valid six-axis data and explicit GPIO8/9. The original sketch was compiled with Arduino-ESP32 3.3.12. The original bench observed about 99.57 Wi-Fi poses per second over 180 seconds and a short wired test about 99.85 Hz. These are arrival rates, not tracking latency.
- Webcam hybrid. Live webcam translation and inertial rotation were previously verified on the original Windows machine. Lighting, occlusion and exact pose tuning remain variable. The portable launcher and proposed Python dependency pins have not been exercised on hardware.
- LiDAR hybrid. The above-monitor configuration logged 998 live frames over 65.48 seconds at about 15.24 FPS with no loss in that run. A separate observed combined-mode check confirmed that moving the LiDAR target changed translation without observable interference with inertial rotation. Physical accuracy and the generality of this result were not established.
- Warm calibration. Reports on the same prototype included 19° stationary drift over three minutes, 1° following a warm restart and 0° observable in another warm run. A combined LiDAR run reported 2° raw and no observable game-output yaw change. Since serial attempts on the new port received no acknowledgement, the improvements cannot be attributed to a successful serial CAL command.

The release staging changes were made on copies. These observations establish prototype behavior rather than testing the new installers, packaging logic or dependency versions.

## Review validation

| Verification | Status and evidence |
| --- | --- |
| Existing source inventory | Read Tracker, Diagnostic and Types.h, the Wi-Fi/USB workflow and profile files, webcam capture/fusion, LiDAR viewer and its UDP bridge. The candidate retains the tracker firmware, with the Windows host and installers ported in a separate staging tree. |
| Device configuration and privacy | Targeted scan of 12 code/profile files passed for the recorded private IP, COM numbers, hardware and controller IDs and development path. The ZIP builder admits only named files and screens text source for machine-specific strings. The owner and Toaster One visually approved all seven prepared prototype photographs. The monitor image retains the bracket and USB connection and obscures the private screen content. |
| UDP layout and fallback | Independently simulated the saved mapping expressions and confirmed 48-byte little-endian packet layout, X/Y/Z mm-to-cm conversion, and retained translation while rotation changes. The Python runtime self-test could not start. No release copy was connected to a physical device or OpenTrack. |
| Hardware docs | Verified wiring cross-checked with the firmware and bench history. Vendor specs and public price references recorded separately from the measured head-tracking volume. |
| Firmware compilation | Owner-reported pass on the staging PC with Arduino CLI 1.6.0 and Arduino-ESP32 3.3.12. Tracker used 912,803 bytes of program storage (69%) and 48,836 bytes of dynamic memory (14%). Diagnostic used 326,920 bytes (24%) and 24,216 bytes (7%). No device was flashed. |
| Desktop compilation and startup | The owner reported that the local compile script emitted ten SHA-256 entries. Individual artifact filenames and hashes were omitted from the returned summary. Release LiDAR launcher operation, camera and LiDAR USB input, and the installed desktop pipeline remain pending. |
| Package ZIP files and checksums | Owner-reported pass in `dist-v0.1.0-review` for the staging-source comparisons, ZIP integrity and independent PowerShell SHA-256 checks of all four archives. The 3DOF, webcam 6DOF, LiDAR 6DOF and complete-source ZIPs contain 32, 33, 37 and 47 members respectively, plus one checksum manifest in each. The outer `SHA256SUMS.txt` is distributed alongside the four ZIPs. |
| Installation, dependency loading and offline operation | Verify installation in a fresh Windows environment, including local cached Python wheels, Arduino tools, profile import and USB paths. No clean install, offline install or simulator launch was performed for these candidates. |
| Licensing and naming | MIT is approved for original work and included in the staged source. Review of linked firmware binaries and upstream asset terms remains outstanding. TrackLiDAR is provisional. |

## Additional review checks

- Public package listings confirm Windows x64 wheels for the pinned OpenCV release and for NumPy 1.26.4 on Python 3.11. Availability of a wheel does not establish a successful installation or webcam run.
- Seven photo files were generated using Pillow 13.0.0 in an isolated Python environment. The owner inspected the actual JPEG output. The photo workflow worked on the staging PC.
- These compilation and archive results were supplied by the owner from the staging PC. A fresh Windows installation, ordinary release launcher testing, and disconnected operation require separate tests.

## Final review preparation

The verified ZIPs represent the snapshot tested before this record was updated. The repository copy of this record carries the later results. Compare the ZIPs against their distributed manifest to reproduce the archive hash check. [Manual verification commands and expected results](MANUAL-VERIFICATION.md).
