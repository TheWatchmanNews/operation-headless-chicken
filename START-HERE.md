# Build your first Operation Headless Chicken tracker

<!-- ohc-prototype-photos -->
[See all seven prototype photos](PROTOTYPE-PHOTOS.md).


Pick **3DOF** to look around by turning, nodding and tilting your head. Pick **webcam 6DOF** or **LiDAR 6DOF** if you also want the cockpit view to move as you lean. All three builds use the same headset electronics. You can start with 3DOF and add translation later. [Separate shopping lists](SHOPPING.md)

## 1. Wire the headset with power disconnected

Find the labels printed on the ESP32-S3 board and GY-521 breakout. Wire **3V3 to VCC**, **GND to GND**, **GPIO8 to SDA** and **GPIO9 to SCL**. Leave the remaining GY-521 pins open. Check each wire against the table before connecting power. The offline [wiring diagram](WIRING.html) opens directly in a browser. The [hardware guide](HARDWARE.md#verified-wiring) shows the connections directly in GitHub.

Use a data-capable USB cable for flashing and setup. On boards with two USB connectors, identify the native **USB Serial/JTAG** jack using the board maker's diagram. Labels vary. On the tested board, Windows reported `VID_303A&PID_1001` for the native interface. With only this tracker connected, look for the new COM entry in Device Manager after plugging it in. A jack that powers the board can still be the wrong jack for this firmware.

## 2. Load the tracker firmware

Install Arduino IDE, add Espressif's board package using the link in the [installation guide](INSTALL.md#2-build-and-upload-firmware), and select **ESP32S3 Dev Module**. Use **16 MB flash**, **OPI PSRAM**, **Hardware CDC and JTAG**, and **USB CDC On Boot Enabled** for the documented N16R8 build. Open `firmware/Tracker/Tracker.ino`, select your tracker’s native COM port, and click **Upload**. Keep the headset still while the tracker starts. These review packages use the source build. The same guide gives Arduino CLI commands.

## 3. Get rotation working

Install Python 3.11 x64 with the Python Launcher, and install OpenTrack. Extract the entire ZIP and double-click `Install-Python-Dependencies.cmd`. Read the result before closing the window. **Set the headset on a firm surface before powering it on.** Choose the connection below and keep the headset still until the bridge reports IMU input is active.

- **Wired:** Keep the headset connected to the computer. Open a command prompt in the package and run `OHC.cmd run --wired --port COMx`, replacing COMx with the headset's port.
- **Wi-Fi:** Use `OHC.cmd provision --port COMx --pc-ip YOUR_PC_LAN_IP` with the headset connected by USB. Use your PC's private LAN IPv4 address and your own 2.4 GHz network. Run `Start-Tracking.cmd` after provisioning. A USB power adapter can power the headset wirelessly.

In OpenTrack, open the profile configuration directory, copy in the supplied profile from `profiles`, and select it. Confirm **UDP over network** input, port **4245**, and **freetrack 2.0 Enhanced** output. Assign **Center** to a convenient shortcut, click **Start**, sit in neutral, and center. Check yaw, pitch and roll one at a time before starting the simulator.

**Match your mount.** The default `prototype` layout matches the headset shown in the photos. Select your package's standard profile. The revised 3DOF profile already inverts pitch in OpenTrack. For other mounts, see [rotation layout and signs](INSTALL.md#rotation-layout-and-signs) and test each axis in the preview.

## 4. Set up translation if your build uses it

- **Webcam:** Fix the webcam near the display and aim it at your face. Configure the exact Windows camera name and local model/FFmpeg paths as described in [Webcam mode](INSTALL.md#webcam-mode). Use even frontal lighting. Sit still in good view until position is active, then center OpenTrack.
- **LiDAR:** Mount the SEN0628 on a stable support facing a curved bicycle spoke reflector on the headset. Select the sensor's USB COM port and connect in the viewer. In neutral, find the reflector's distance in the live depth grid and put it between **Marker min** and **Marker max** before clicking **Center / Calibrate**. The prototype was near **580 mm (23 in)** with a **400–700 mm (16–28 in)** window. Hold still until the marker tracks, then center in OpenTrack. If frames arrive but calibration stalls, see [LiDAR mode](INSTALL.md#lidar-mode).

## 5. Calibrate and diagnose

Mount the IMU firmly near the crown of the headset. Keep the cable slack and the sensor at rest during calibration. The MPU6050 can drift in yaw. If it drifts after warming up, set it on a firm surface, press the board's **RST** button with power connected, and hold it still until poses resume. Serial calibration is still unverified in the latest hardware setup.

| What you see | What to check |
| --- | --- |
| No COM port | Try a verified data cable and check the native USB jack. |
| The bridge runs but OpenTrack does not move | Check the active profile and UDP input port 4245. For Wi-Fi also confirm the headset’s configured PC LAN address and bridge input port 4243. |
| Wired bridge reports ready=0 or no IMU poses | Stop the bridge, disconnect headset power, set the headset down, reconnect and leave it still for about 30 seconds. Start the bridge again. |
| Rotation goes the wrong way | Check one axis at a time. Use the documented rotation layout and OpenTrack inversions for your mount. |
| Webcam translation jumps or disappears | Keep the face in view, improve lighting, and confirm the camera and model configuration. |
| LiDAR loses the reflector | Check aim, fresh frames, search window and sunlight. During loss, rotation continues while translation holds its last valid position. |

The [technology guide](TECHNOLOGY.md) explains the limits of all three modes. The [install reference](INSTALL.md) covers detailed setup, calibration and removal.
