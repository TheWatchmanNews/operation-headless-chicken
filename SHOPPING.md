# Shopping lists

## Rotational 3DOF

- One ESP32-S3-N16R8 development board with 16 MB flash, 8 MB octal PSRAM, and native USB access. Confirm GPIO8 and GPIO9 are exposed.
- One GY-521 MPU6050 breakout and four insulated leads.
- One USB data cable, an insulated headset mount, and strain relief. For Wi-Fi tracking, a USB power adapter can power the headset after setup.

## Webcam 6DOF

- One ESP32-S3-N16R8, one GY-521 MPU6050 breakout, four insulated leads, a USB data cable, and an insulated headset mount.
- One Windows-compatible USB webcam and a stable mount in front of your face, near the display. Try a webcam you already own. Use even light on your face and check that Windows can see it before buying a replacement.

## Reflective-marker LiDAR 6DOF

- One ESP32-S3-N16R8, one GY-521 MPU6050 breakout, four insulated leads, a USB data cable, and an insulated headset mount.
- One DFRobot **SEN0628** Gravity 8×8 Matrix 3D ToF sensor with VL53L7CX and RP2040. Use a separate USB data cable to the PC and secure the sensor to the display or an adjacent mount.
- One inexpensive curved bicycle spoke reflector with a secure mount near the front of the headset. The prototype used a generic reflector. Any substitute needs a bench check for consistent depth returns as you turn and lean.
- Start with approximately **580 mm (23 in)** from sensor to reflector in your neutral pose. The tested **400–700 mm (16–28 in)** software window is a starting point. Trim it to exclude other objects after you check your travel.

See the [hardware guide](HARDWARE.md) for price references, jack identification and the verified pin map.
