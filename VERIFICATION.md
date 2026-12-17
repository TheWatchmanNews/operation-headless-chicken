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
| UDP layout and fallback | GitHub Windows verification passed the synthetic pose tests, including the 48-byte little-endian layout, X/Y/Z conversion and translation hold. The independent hardware runs exercised native USB and OpenTrack. |
| Hardware docs | Verified wiring cross-checked with the firmware and bench history. Vendor specs and public price references recorded separately from the measured head-tracking volume. |
| Firmware compilation | Owner-reported pass on the staging PC with Arduino CLI 1.6.0 and Arduino-ESP32 3.3.12. Tracker used 912,803 bytes of program storage (69%) and 48,836 bytes of dynamic memory (14%). Diagnostic used 326,920 bytes (24%) and 24,216 bytes (7%). No device was flashed. |
| Desktop launcher and wired tracking | The owner verified the previous packages on a second PC. The standalone LiDAR launcher and installed wired 3DOF and LiDAR 6DOF worked with internet access disabled. See the Dell results below. |
| Package ZIP files and checksums | Owner-reported pass in `dist-v0.1.0-review` for the staging-source comparisons, ZIP integrity and independent PowerShell SHA-256 checks of all four archives. The 3DOF, webcam 6DOF, LiDAR 6DOF and complete-source ZIPs contain 32, 33, 37 and 47 members respectively, plus one checksum manifest in each. The outer `SHA256SUMS.txt` is distributed alongside the four ZIPs. |
| Installation and prerequisites | Wired 3DOF and LiDAR installs worked after obtaining Python 3.11.9 x64, pyserial 3.5 and OpenTrack 2026.1.0 online. Fully disconnected installation from local bundles and a fresh Windows installation remain pending. |
| Licensing and naming | MIT applies to original project work. The release includes source, launcher scripts, configuration, documentation and approved photographs. See THIRD-PARTY.md for upstream dependencies obtained separately and the scope of the licensing review. |

## Additional review checks

- Public package listings confirm Windows x64 wheels for the pinned OpenCV release and for NumPy 1.26.4 on Python 3.11. Availability of a wheel does not establish a successful installation or webcam run.
- Seven photo files were generated using Pillow 13.0.0 in an isolated Python environment. The owner inspected the actual JPEG output. The photo workflow worked on the staging PC.
- The compilation and original archive results came from the staging PC. The Dell checks below used fresh extractions of those archives.

## Independent computer results

The owner and Toaster One tested fresh extractions on a Dell Latitude E6400 with a Core 2 Duo T9400 at 2.53 GHz, 4 GB RAM and Windows 10 Pro 22H2 x64 (build 19045). It was an existing Windows installation with Arduino IDE previously installed. The archives were transferred by USB.

| Test | Outcome |
| --- | --- |
| Standalone LiDAR viewer offline | Launched without extra software or drivers. With the wireless switch off, the viewer reported 16.0 FPS, 963 frames, 7,704 accepted rows and zero rejected rows. Reflective marker tracking, calibration and movement worked using a 400–700 mm window. Disconnect and exit worked normally. |
| Wired 3DOF installation and operation | The original installer closed immediately when Python was missing. After online prerequisite installation, the isolated environment installed pyserial 3.5 and OpenTrack 2026.1.0 imported the profile. Windows recognized the CH343 bridge and native Espressif Serial/JTAG without extra drivers. Tracking used the native USB interface. Selecting the prototype layout and applying pitch inversion in OpenTrack corrected the mapping. All three axes worked offline. |
| Combined wired LiDAR 6DOF | Isolated dependencies installed and the supplied OpenTrack profile imported. The ESP32 initially reported ready=0 and cal=0. A full headset power cycle followed by about 30 seconds of stationary initialization restored rotation. The existing LiDAR rotational settings worked and all six axes responded. |
| Combined restart offline | The owner unplugged and reconnected both devices with internet access disabled, restarted the tracker, connected and calibrated the LiDAR, and observed all six axes moving in OpenTrack. This verifies offline startup and use after installation. |

No firmware was modified or flashed. Webcam 6DOF, wireless tracking and simulator operation were not tested on the Dell. A factory-fresh OS setup and installation wholly from an offline bundle were outside the test.

## Revised package regression

The owner independently matched all four revised ZIPs to their SHA-256 manifest. On a PC with only Python 3.13 installed, the revised interactive installer rejected the environment, gave actionable Python 3.11 instructions, and waited for acknowledgement. With Python 3.11 installed alongside 3.13, dependency installation succeeded, the success message remained visible, and the installed requirements passed the dependency check.

The revised 3DOF package used the prototype layout and communicated through native USB using the supplied OpenTrack profile without modification. Yaw, pitch and roll mapped to their corresponding axes. The stock prototype profile applies pitch inversion once. Simulator-specific direction was outside the test. Inverting individual axes for a different mount, viewpoint or simulator is normal setup. See INSTALL.md for the axis check.

The final packaging pass refreshes the documentation and regenerates manifests. The application and firmware inputs retain the behavior exercised in the revised package regression. SHA-256 checks for each downloadable snapshot apply to that snapshot's own manifest.

## Deferred coverage

Fully disconnected installation from a prepared bundle and a factory-fresh Windows setup remain unverified. Installed operation without internet was verified on the Dell. The Dell test did not cover webcam 6DOF, Wi-Fi, fresh firmware flashing or simulator integration. Alternate mounts, individual simulator directions, and the standalone viewer and combined LiDAR hardware on the final documentation refresh were not retested. Project limitations include MPU6050 yaw drift, sensitivity to mounting orientation and startup motion, webcam lighting and occlusion, and LiDAR dependence on reflector distance, aim and field of view. See RELEASE-TESTS.md for future coverage.
