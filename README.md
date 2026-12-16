# Operation Headless Chicken

<!-- ohc-prototype-photos -->
![Over-ear headset with a clear reflector on its headband beside the DFRobot LiDAR on a separate bracket.](assets/prototype/prototype-overview.jpg)

[See all seven prototype photos](PROTOTYPE-PHOTOS.md).


> Peace through mutually assured head tracking.

Build an affordable head tracker for flight simulation with an ESP32-S3 and MPU6050. Start with rotation. Add a webcam or a fixed LiDAR sensor and headset reflector when you want the cockpit view to move as you lean.

Developed collaboratively by **The Watchman News and ChatGPT** so the flight simulation community can freely build, improve and share it. The original work is [MIT licensed](LICENSE). The proposed first release is **v0.1.0 — Working Prototype**. This copy is for private review.

1. [Start here if this is your first tracker](START-HERE.md). Pick a build from the [shopping lists](SHOPPING.md) and check the [pin-by-pin wiring](HARDWARE.md#verified-wiring).
2. [Install, flash, configure and calibrate](INSTALL.md).
3. [Understand the technology and limitations](TECHNOLOGY.md).
4. [Review dependencies and proposed licensing](THIRD-PARTY.md).

Each mode works from its own folder with the listed local prerequisites. Start OpenTrack separately with that package's profile. Take a stationary, warm calibration before adjusting OpenTrack curves or judging angular drift. Pick only one active mode at a time.

Read the [version history](CHANGELOG.md) and [contribution guide](CONTRIBUTING.md). The [technology guide](TECHNOLOGY.md) covers yaw drift, the LiDAR tracking volume, and future hardware experiments.
