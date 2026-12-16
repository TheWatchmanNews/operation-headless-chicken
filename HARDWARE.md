# Hardware and mounting

<!-- ohc-prototype-photos -->
[See all seven prototype photos](PROTOTYPE-PHOTOS.md).


Operation Headless Chicken is a collaborative development effort between The Watchman News and ChatGPT.

## Bill of materials

| Modes | Tested hardware | What to check | Approximate reference cost |
| --- | --- | --- | --- |
| All | ESP32-S3-N16R8 development board with dual USB-C connectors, PCB antenna, 16 MB flash and 8 MB octal PSRAM | The chip and memory configuration were verified. The prototype board's exact supplier and PCB revision were not recorded. Confirm your board's native USB jack and accessible GPIO8/GPIO9. Espressif's DevKitC-1-N16R8 is a documented reference, not the verified brand of the prototype. | Comparable Espressif board about US$13.24 from Mouser. |
| All | Generic GY-521 breakout with InvenSense MPU6050 and right-angle header | Six-axis accelerometer and gyro, I²C, breakout wired at 3.3 V. Probe 0x68 first. Firmware also probes 0x69 and requires WHO_AM_I 0x68. Clone board layouts and regulators vary. | Exact purchase price unverified. |
| All | Four female jumper leads or soldered harness, cable strain relief, insulating enclosure or nonconductive mount, headset | Secure the PCB against rotation without blocking the antenna or shorting the exposed board. Use a USB data cable for setup or wired operation. An adapter and a power-only cable can power the headset wirelessly after provisioning. | Varies. |
| Webcam | USB UVC-type webcam, stable monitor/desk mount | The tested camera was enumerated by Windows as a generic webcam. Exact model, intrinsics and serial number were not recorded. DirectShow 640×480 at 30 fps is the current capture request. | Reuse an existing camera if supported. |
| LiDAR | DFRobot Gravity Matrix 3D ToF sensor, SKU SEN0628, VL53L7CX and RP2040 | USB data output in 8×8 row-text format at the tested 115200 8N1 settings. The module runs its own firmware. It connects to the PC, independently of headset wiring. | US$22 at DFRobot and DigiKey when checked. |
| LiDAR | Curved bicycle spoke reflector, insulating tape or secure bracket, fixed sensor mount, USB data cable | The prototype used the curved reflector from a bicycle wheel, with a headset mounting point near its front. Exact make and optical properties were not recorded. Reflector geometry and aim affect returns. | Unverified. |

Reference listings: [Espressif board guide](https://documentation.espressif.com/esp-dev-kits/en/latest/esp32s3/esp32-s3-devkitc-1/user_guide_v1.1.html), [Mouser N16R8](https://www.mouser.com/en/c/semiconductors/?q=ESP32+Board), [DFRobot SEN0628](https://www.dfrobot.com/product-2999.html), [DigiKey SEN0628](https://www.digikey.com/en/products/detail/dfrobot/SEN0628/28531125). Prices exclude applicable shipping and taxes.

## Verified wiring

| ESP32-S3 silkscreen / GPIO | GY-521 header | Notes |
| --- | --- | --- |
| 3V3 | VCC | Verified supply connection. Use the breakout header, not a bare MPU6050. |
| GND | GND | Common ground. |
| GPIO8 | SDA | Firmware sets this pin explicitly. |
| GPIO9 | SCL | Firmware sets this pin explicitly. |
| Unconnected | AD0, INT, XDA and XCL | The test breakout defaulted to I²C address 0x68. |

```mermaid
flowchart LR
  esp["ESP32-S3-N16R8"] -->|"3V3 → VCC, GND → GND"| imu["GY-521 MPU6050"]
  esp <-->|"GPIO8 SDA, GPIO9 SCL"| imu
  usb["PC USB or USB power adapter"] -->|"ESP32 board USB power"| esp
  pc["Windows PC"] <-->|"Independent USB data cable"| tof["SEN0628 LiDAR"]
```

Use the native USB Serial/JTAG port for programming and serial commands. The tested USB device reported vendor/product ID 303A:1001. Jack labels such as USB and COM vary. Use the vendor's pinout and Windows hardware IDs to distinguish native USB from a separate USB-to-UART bridge. The sketch's USB serial is built for native Hardware CDC/JTAG. Plugging into the other jack can supply power without reaching the command parser. Verify wiring and disconnect power before rewiring.

## Prototype arrangement

- The ESP32 and MPU6050 were secured to an over-ear headset with the IMU near the crown. The exact rotation relative to the board silk matters. Mount rigidly, keep the cable slack and repeat individual yaw, pitch and roll checks. Use the native or prototype rotation layout described in INSTALL.md and adjust the profile for your own mount.
- The webcam was stationary and aimed at the operator's face. Stable frontal lighting helps.
- The LiDAR was initially below the display. The best documented baseline moved it **above** the display, fixed in place and aimed slightly down at the headset reflector. The neutral distance was about **580 mm** and the working depth window was **400–700 mm**. These values describe the prototype, not universal settings. The detector only reports ranges. Aim the reflector to give consistent returns, avoid foreground clutter, and verify both ends of the head travel.
- Leave the SEN0628 optics and enclosure unmodified and follow its manufacturer handling instructions. Direct sun and other strong infrared sources can reduce reliable range. The manufacturer quotes a nominal 60° horizontal × 60° vertical field of view and a maximum range up to 3.5 m under suitable conditions. The useful reflector tracking volume is much smaller and depends on the setup.

References: [DFRobot USB output and firmware notes](https://wiki.dfrobot.com/sen0628/docs/21564), [ST VL53L7CX datasheet](https://www.st.com/resource/en/datasheet/vl53l7cx.pdf).
