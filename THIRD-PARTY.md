# Third-party notices and release licensing

[MIT](LICENSE) applies to original Operation Headless Chicken software and documentation by The Watchman News. Developed collaboratively by The Watchman News and ChatGPT. The approved prototype photographs come from The Watchman News and were prepared for this release.

## What v0.1.0 distributes

The packages contain project source, launch and installation scripts, OpenTrack configuration profiles, documentation, and the approved prototype photographs. They require upstream tools and dependencies obtained separately. The firmware is built locally from the sketches. The LiDAR viewer compiles locally using Windows components.

| Dependency | How this project uses it | Upstream terms and release treatment |
| --- | --- | --- |
| Arduino CLI, Arduino-ESP32 3.3.12, ESP-IDF, toolchains and esptool | Local compilation and upload | Obtain the official toolchain. Arduino-ESP32 includes LGPL-2.1 terms and ESP-IDF inventories multiple component licenses. No compiled firmware or SDK binaries are included. [Arduino-ESP32 license](https://github.com/espressif/arduino-esp32/blob/master/LICENSE.md) · [ESP-IDF notices](https://docs.espressif.com/projects/esp-idf/en/stable/esp32/COPYRIGHT.html) |
| OpenTrack 2026.1.0 | Receives pose data and supplies simulator output | The supplied project profiles configure OpenTrack. Upstream identifies most of its code as ISC and has other per-file terms. Obtain its official installer separately. [OpenTrack source and notices](https://github.com/opentrack/opentrack) |
| OpenTrack ONNX models | Webcam face localization and pose estimation | Use the two model files from your local upstream installation where permitted by its terms. The models are excluded from all ZIPs. No standalone model redistribution grant was established for this release. [OpenTrack releases](https://github.com/opentrack/opentrack/releases) |
| FFmpeg | DirectShow webcam capture | Obtain a DirectShow-capable build separately. LGPL or GPL terms depend on the build. [FFmpeg licensing](https://ffmpeg.org/legal.html) |
| Python 3.11 and pyserial 3.5 | Windows host runtime and USB serial communication | Obtain Python and the BSD-licensed pyserial separately. [Python notices](https://docs.python.org/3.11/license.html) · [pyserial 3.5](https://pypi.org/project/pyserial/3.5/) |
| OpenCV Python 4.11.0.86 and NumPy 1.26.4 | Webcam inference and numerical operations | The OpenCV wheel project uses MIT for its packaging scripts, identifies Apache-2.0 for OpenCV, and includes component notices such as FFmpeg LGPL-2.1. NumPy uses BSD terms and ships component notices as applicable. Wheels obtained through package installation are separate upstream distributions. [OpenCV wheel notices](https://pypi.org/project/opencv-python/4.11.0.86/#licensing) · [NumPy 1.26.4 license](https://github.com/numpy/numpy/blob/v1.26.4/LICENSE.txt) |
| Windows PowerShell 5.1 and .NET Framework | Build and run the LiDAR WinForms viewer | Use installed Windows components. |
| DFRobot SEN0628 and its RP2040 firmware | USB distance sensor | Use vendor-supplied device firmware. The ZIPs contain no DFRobot firmware, ST binaries or vendor design files. [DFRobot documentation](https://wiki.dfrobot.com/sen0628/) |

## Scope of this decision

The v0.1.0 source distribution excludes upstream installers, executable and linked firmware images, dependency wheels, model files, vendor firmware and private working installations. The MIT file and this notice are included in every mode archive and the complete source archive. Users building or installing dependencies keep their upstream notices. Any later redistribution of compiled firmware, third-party tools, wheels or model assets needs review of the exact artifacts and applicable notices, source and relinking conditions. This review covers the contents of v0.1.0.

The LiDAR variant is named **Operation Headless Chicken LiDAR**. TrackLiDAR remains provisional and is unused as a release name.
