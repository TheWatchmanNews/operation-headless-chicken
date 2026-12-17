# Windows installation and first run

<!-- ohc-prototype-photos -->
[See all seven prototype photos](PROTOTYPE-PHOTOS.md).


**Private review candidate.** Choose one package using the [shopping lists](SHOPPING.md). Each package contains the firmware source, an OpenTrack profile and desktop files. Extract the whole ZIP to a folder before running a script. You can assign Center to a keyboard shortcut.

The desktop installation uses Python 3.11 x64 on Windows. On a second computer running Windows 10 Pro 22H2, Python 3.11.9 x64, pyserial 3.5 and OpenTrack 2026.1.0 supported wired 3DOF and wired LiDAR 6DOF. Installed operation worked with internet access disabled. Fully offline installation remains to be tested. Python 3.13 has been used to build the ZIPs on the staging PC.

## 1. Install prerequisites

- Install [Python 3.11 x64](https://www.python.org/downloads/) with the Windows launcher, and [OpenTrack 2026.1.0](https://github.com/opentrack/opentrack/releases/tag/opentrack-2026.1.0). OpenTrack supplies the simulator output. Only install one head-tracking mode as an active input at a time.
- Double-click `Install-Python-Dependencies.cmd` in the unpacked folder. It creates a local `.venv` and leaves the result visible until you press a key. For automation pass `--unattended` to skip the pause. Exit codes are 0 for success, 1 for an installation or dependency failure, 2 for invalid options and 3 for missing or incompatible Python. If `py -3.11` is unavailable, install Python 3.11 x64 with the launcher and open a new command prompt.
- Webcam mode also needs a Windows [FFmpeg build](https://ffmpeg.org/download.html) with DirectShow input and the official OpenTrack installer files `head-localizer.onnx` and `head-pose-0.4-small-f32.onnx`. Point `models` at the local folder containing both (commonly the installation's `modules/models`). The optional ONNX assets and the FFmpeg executable are obtained separately. There is no bundled webcam binary.
- LiDAR mode uses Windows PowerShell 5.1 and the installed .NET Framework WinForms compiler. The viewer compiles its C# sources at launch. `desktop/Compile-LiDAR.ps1` is an optional local build/check for a DLL; the launcher does not require the DLL.

### Preparing an offline installation

On an internet-connected Windows x64 PC using Python 3.11, run `py -3.11 -m pip download --only-binary=:all: -r requirements.txt --dest wheelhouse`. Carry that folder and the official Python, OpenTrack and applicable FFmpeg installers to the offline PC. After Python is installed, run `Install-Python-Dependencies.cmd --offline`. The Arduino platform must be installed in advance or prepared using an Arduino CLI cache for the exact target. No application needs an internet service once installed. Full clean offline setup remains to be verified.

## 2. Build and upload firmware

[Wire the headset](HARDWARE.md) before connecting. If this is your first microcontroller, use [Arduino IDE](https://www.arduino.cc/en/software). In Preferences, add `https://espressif.github.io/arduino-esp32/package_esp32_index.json` as a Board Manager URL. In Boards Manager install **esp32 by Espressif Systems**, version **3.3.12**. Open the Tracker sketch and follow the IDE settings in the paragraph below the command examples. Use a USB data cable on the native USB jack. The COM port that appears when the board is connected is the one to check before Upload. These review candidates carry the source build recipe. A distributable precompiled image awaits a verified build and review of the linked dependencies.

For the command-line alternative, install [Arduino CLI](https://arduino.github.io/arduino-cli/latest/installation/). These commands download the compiler and tools:

```text
arduino-cli core update-index --additional-urls https://espressif.github.io/arduino-esp32/package_esp32_index.json
arduino-cli core install esp32:esp32@3.3.12 --additional-urls https://espressif.github.io/arduino-esp32/package_esp32_index.json
OHC.cmd build
OHC.cmd devices
```

`OHC.cmd build` targets ESP32-S3, 16 MB flash, OPI PSRAM, Hardware CDC/JTAG on boot. The generated app, bootloader and partition binaries are placed in `build/Tracker`. Identify the intended ESP32 by unplug/replug before uploading. When you are sure of the board and port, upload by replacing COMx with the listed native ESP32 port:

```text
OHC.cmd upload --port COMx
OHC.cmd status --port COMx
```

The upload script checks the native Espressif device family and asks you to confirm the port. It cannot identify your board's memory size or wiring. To use Arduino IDE instead, open `firmware/Tracker/Tracker.ino`, choose **ESP32S3 Dev Module**, set Flash Size to **16 MB**, PSRAM to **OPI**, USB Mode to **Hardware CDC and JTAG**, and USB CDC On Boot to **Enabled**. Use the native serial port and the platform defaults for the other settings unless your board vendor specifies otherwise. Never use Upload on unrelated hardware. An optional diagnostic sketch (`OHC.cmd build --sketch Diagnostic`) checks sensor readings; uploading it replaces the tracker sketch until Tracker is uploaded again.

## 3. Configure tracking

**Wireless.** Find the PC LAN IPv4 address with `ipconfig`. The board uses a 2.4 GHz Wi-Fi network and must be able to reach that PC on the same LAN, including when the PC is wired. Use `OHC.cmd provision --port COMx --pc-ip YOUR_PC_LAN_IP` and enter your own SSID and passphrase when prompted. The default tracker input port is UDP 4243. If changed in `settings.json`, also pass `--imu-port` to provision the matching destination. The firmware keeps its network credentials in device NVS, in ordinary unencrypted storage. A data cable is used for setup and can be replaced by a USB power adapter for flight. Do not run multiple receivers on the same port. Keep the listener on a trusted private LAN and avoid router port forwarding.

**Optional wired mode.** Run `OHC.cmd run --wired --port COMx`. Keep the headset still during mode changes. Ctrl+C releases the port and requests Wi-Fi mode again. If interrupted abruptly, use the board's reset button while it is stationary to boot back into Wi-Fi mode.

**OpenTrack.** Open the configuration directory through the profile menu, copy the supplied `profiles/*.ini` file into it, and select the new profile. Input is **UDP over network** on **4245**. Output is **freetrack 2.0 Enhanced** with the stock Accela-family filter. Use the *Shortcuts* settings to assign a keyboard **Center** shortcut. A joystick binding is optional. Run `Start-Tracking.cmd`, then click **Start** in OpenTrack. If Windows Firewall prompts for the local receiver, permit your private network only. On networks with multiple headsets, pass the ESP32's current IP to `OHC.cmd run --tracker-ip YOUR_TRACKER_IP`; otherwise the process latches the first valid private-LAN pose sender.

### Rotation layout and signs

**Photographed prototype.** The packages start with `prototype` for the photographed mount. The bridge applies the tested axis mapping (yaw, roll + 90°, −pitch). Select the standard OpenTrack profile for your mode. The revised 3DOF profile supplies the tested pitch inversion in OpenTrack. The LiDAR profile retains its existing per-axis signs.

**Other mounts.** Try `OHC.cmd run --wired --port COMx --layout native` or set `"rotation_layout": "native"` in `settings.json`. The bridge reports its layout at startup. For 3DOF, pair native layout with **Operation Headless Chicken 3DOF Native**, which preserves the original profile. For 6DOF, copy your profile before changing its axis settings.

**Check before flight.** Center in OpenTrack, then turn left/right for yaw, nod for pitch and tip an ear toward a shoulder for roll. If two axes are swapped, check the layout and mount first. If the correct axis moves backward, toggle only that axis's inversion in OpenTrack's output settings. Recenter and repeat. Verify translations separately for 6DOF.

Individual sign tuning is normal setup for head tracking. The supplied prototype 3DOF profile was verified for axis assignment in OpenTrack. Check signs for your view and simulator before flying.

### Webcam mode

Use `ffmpeg -list_devices true -f dshow -i dummy` from your FFmpeg installation to list the exact DirectShow video name. In `settings.json`, set `camera` to that name, `models` to the folder noted above and `ffmpeg` to the executable name or path. For Windows JSON paths, use forward slashes or doubled backslashes. Close competing webcam applications. Face the camera in neutral until position is active. Then center in OpenTrack. The default field of view (65°), effective head radius (10 cm) and yaw delay (120 ms) are estimates. Allow Windows camera access for desktop programs.

### LiDAR mode

Power the headset and connect the SEN0628 via USB. Start the bridge, select the LiDAR's COM port in the viewer and click **Connect**. The flight viewer starts in Reflective marker mode with a **400–700 mm (16–28 in)** window and both smoothing controls at **75%**. The prototype's neutral distance was about **580 mm (23 in)**.

**Check the window before calibration.** In the depth grid, look for a repeatable return that follows the reflector through a small side-to-side move. Set **Marker min** below the nearest intended reflector distance and **Marker max** above the farthest. Keep nearby clutter and background returns outside the window where practical. Hold still at neutral and click **Center / Calibrate** once the neutral return is inside the window. When marker tracking is live, center in OpenTrack.

**Frames arrive but calibration stalls.** Verify Reflective marker mode, check that the return is stable and inside the marker window, and aim the sensor toward the marker. Reduce glare or nearby clutter, adjust aim or range in small steps, then retry from a still neutral position. The display range and marker window are separate. `Launch-LiDAR-Viewer.cmd` opens the standalone viewer for diagnostics and CSV capture. Close one viewer before another opens the same port.

## 4. Calibration and troubleshooting

- **Startup gives ready=0 or no wired rotation.** Leave the headset stationary while it starts. If no poses arrive after about 30 seconds, stop the bridge, disconnect headset power completely, set it on a firm surface, reconnect power and keep it still for about 30 seconds. Start the bridge again and wait for the IMU input message. This restored wired LiDAR rotation on the Dell. If it persists, release the serial port, run `OHC.cmd status --port COMx`, and check native USB and MPU6050 wiring. The bridge reads readiness over wired serial. Wi-Fi reports valid pose arrival.

- **Yaw drifts while still.** The MPU6050 estimates heading by integrating rate and has no absolute yaw reference. Warm up the powered headset, set it still on a firm surface, and press the board's **RST** button while leaving power connected. Hold it still until Wi-Fi pose output returns. This renews the startup bias. The four-second sample period begins after sensor initialization and can repeat when the unit moves. Warm runs on the prototype greatly reduced drift. Long-term stability and heading accuracy after turns remain open.
- **Serial calibration.** `OHC.cmd calibrate --port COMx` sends uppercase CAL with LF and waits for CALIBRATING then READY. The source accepts it without leaving Wi-Fi mode. The last live attempt on a reassigned serial port did not return a response, so success is unverified. Run `OHC.cmd status` first. A silent Wi-Fi stream on serial is normal until a command is sent. No reply to STATUS means the command path is unconfirmed. Keep DTR/RTS disabled in manual serial tests. A console or USB bridge holding the port must release it.
- **Raw data missing.** Check OpenTrack input port **4245**, bridge receiver port **4243**, ESP32 destination IPv4, client isolation and whether a competing bridge is running. Connection status alone does not prove the PC received packets. COM numbers may change after changing jack or cable.
- **Webcam tracking intermittent.** Use even frontal light, keep the full face in frame, verify the exact device name, required model files and requested mode. After loss the position holds, while the IMU continues. A good face lock must recur before visual updates resume.
- **LiDAR unstable or off-center.** Confirm the sensor is sending complete y0–y7 text frames. Check the marker window and aim, reduce nearby clutter and direct sunlight, and watch the marker zone outlines. White zones show the selected one or two returns. Cyan zones show depth-consistent adjacent support for X/Y. Depth-map smoothing only affects the preview; positional smoothing affects the estimate. Tune those independently and recenter after remounting.
- **View stuck after recentering.** Verify the correct input is live and that a hold/zero shortcut did not latch. The viewer calibration and OpenTrack's game center are separate actions. Center OpenTrack again after recalibrating a position sensor.

## Removal

Stop the bridge with Ctrl+C and close the viewer and OpenTrack. Remove only the imported Operation Headless Chicken profile from your OpenTrack configuration directory. Copy out any LiDAR recordings you want to keep, then remove the unpacked project folder, including its local venv and generated builds. Leave Python, OpenTrack and Arduino installations in place if other projects use them. If you transfer the headset to someone else, remove its saved Wi-Fi credentials by reprovisioning it or wiping flash as a deliberate board-maintenance operation after backing up anything needed.
