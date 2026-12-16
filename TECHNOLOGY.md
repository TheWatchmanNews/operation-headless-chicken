# How Operation Headless Chicken works

Operation Headless Chicken is a collaborative development effort between **The Watchman News and ChatGPT**. The intended release is free community software. These three approaches share one firmware and use independent rotational and positional inputs.

| Mode | Rotation | Translation | Windows components |
| --- | --- | --- | --- |
| 3DOF | ESP32-S3 with MPU6050 | Zero on all three axes | Python bridge and OpenTrack. |
| Webcam 6DOF | Same IMU, with optional slow visual yaw correction implemented in the fusion code | Windows webcam detects the face and estimates X/Y/Z from its location and apparent size | Python, NumPy, OpenCV, upstream OpenTrack ONNX models, DirectShow-capable FFmpeg and OpenTrack. |
| LiDAR 6DOF | Same IMU directly | Stationary SEN0628 aimed at a small headset reflector | Python bridge, C# WinForms viewer and OpenTrack. No camera needed. |

## Rotation and protocol

The MPU6050 measures angular rate on three axes. At startup the ESP32 averages 400 stationary readings to estimate an offset, then subtracts that offset from the gyro. A quaternion accumulates rotation from the corrected rate. Gravity helps stabilize pitch and roll. It supplies no absolute yaw reference, so a little uncorrected gyro bias steadily changes heading. The current firmware keeps bias fixed during normal tracking, which preserves deliberate slow turns. Warm startup calibration helped the prototype and remains sensitive to mount and temperature.

The firmware samples at nominal 100 Hz. It sends a UDP packet with exactly six little-endian 64-bit floats (X, Y, Z in centimeters, yaw, pitch, roll in degrees). Inertial packets put zero in the translation fields. The desktop bridge adds position, when available, and forwards the same packet format to OpenTrack on the local computer. OpenTrack applies user-controlled centering, per-axis mapping and smoothing and passes the resulting pose to the simulator. USB mode sends serial angle lines instead of Wi-Fi packets and the bridge parses those lines into the same output format. [OpenTrack protocol reference](https://github.com/opentrack/opentrack/wiki/UDP-Protocol)

## Webcam

The desktop uses two face-pose models. The localizer finds a candidate face, and a second model estimates its position, apparent size and orientation. Estimated depth from face size is approximate. Confidence, face motion and frame timing gate accepted updates. The system estimates a neutral position, limits translation corrections and smooths them. The hybrid also uses confident, settled visual yaw as a slow correction to the inertial heading. It keeps the inertial response during rapid motion. Low light, backlight, occlusion, camera modes, lens geometry and compute load affect the result. No video is uploaded.

## LiDAR and marker association

The VL53L7CX estimates distance using near-infrared time of flight. The RP2040 on the SEN0628 emits an 8×8 depth map over USB. It does not label the reflector in that map. The PC viewer parses complete frames, rejects invalid depth, and associates one or two plausible adjacent returns based on depth, proximity and continuity. During calibration it records the neutral footprint. Additional nearby depth-consistent returns support X and Y. A short median history and adjustable smoothing reduce jitter. Z is based on the primary depth. The bridge converts mm to cm before sending it. The prototype achieved roughly 15 frames/s in the USB mode used here.

On a temporary marker loss, the bridge holds the last valid translation and still forwards incoming IMU rotation. The viewer waits for coherent returns to reacquire. A stable-looking readout does not establish fine spatial accuracy. With 64 zones, a reflector changing zones or angle can create discontinuities, missed movements and cross-axis errors. Rotation can move the reflector because it is offset from the head's rotation center. Reflective clutter and ambient IR or sunlight can worsen association. No 3D accuracy claim or comparison with TrackIR has been established.

## Future work

BNO085 may be worth evaluating as a separate IMU configuration. Its firmware, wiring, compatibility, calibration and heading behavior are outside these packages. Neither BNO085 operation nor resistance to magnetic interference has been validated here. Movement-induced heading error after turns also remains open on the current MPU6050 tracker.
