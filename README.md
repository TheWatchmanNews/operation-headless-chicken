# Operation Headless Chicken

> Peace through mutually assured head tracking.

Build an affordable head tracker for flight simulation with an ESP32-S3 and MPU6050. Start with rotation. Add a webcam or a fixed LiDAR sensor and headset reflector when you want the cockpit view to move as you lean.

Developed collaboratively by **The Watchman News and ChatGPT** so the flight simulation community can freely build, improve and share it. The original work is [MIT licensed](LICENSE). The first release in preparation is **v0.1.0 — Working Prototype**. This repository is for private review.

| Build | Tracking | Hardware |
| --- | --- | --- |
| Inertial 3DOF | Yaw, pitch and roll | ESP32-S3 and MPU6050 |
| Webcam 6DOF | Rotation and position | ESP32-S3, MPU6050 and webcam |
| Reflective-marker LiDAR 6DOF | Rotation and position | ESP32-S3, MPU6050, DFRobot Matrix LiDAR and curved bicycle spoke reflector |

All three builds send tracking to OpenTrack. Archive checks, fresh Windows installation and offline operation are pending release verification.
