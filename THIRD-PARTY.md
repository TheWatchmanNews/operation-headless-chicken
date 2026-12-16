# Third-party dependencies and provisional licensing

The owner approved [MIT](LICENSE) for the original work. Third-party code, models, firmware and installed tools remain under their upstream terms. Public distribution is awaiting release approval.

Operation Headless Chicken was developed collaboratively by **The Watchman News and ChatGPT**. The original-work copyright notice uses the public project attribution, The Watchman News.

| Component | Use and source | Redistribution disposition for this review |
| --- | --- | --- |
| Arduino CLI, Arduino-ESP32 3.3.12, ESP32 SDK libraries, Xtensa tools and esptool | Local build and upload. Arduino-ESP32's core is LGPL-2.1 with file-specific terms. ESP-IDF includes additional components. | Builders obtain their own official platform. The original offline kit is excluded. Before shipping ESP32 binaries, audit the actual linked libraries, licenses, corresponding source, relinking requirements and Espressif redistributable binary conditions. A local compile recipe alone is insufficient evidence of compliance. |
| OpenTrack 2026.1.0 | UDP receiver, filtering and FreeTrack output. Upstream reports mostly ISC code and exceptions. | Obtain the official installer. An installed tree can contain Qt, runtime DLLs, plugins and other assets under separate terms. Do not copy the private OpenTrack builds or installation directories. |
| head-localizer.onnx and head-pose-0.4-small-f32.onnx | Webcam pose inference. Load from an official local OpenTrack installation. | The models' file-specific redistribution terms and training-data provenance were not verified. Keep them outside the package and preserve upstream terms. Do not infer model rights from the OpenTrack repository's general license. |
| FFmpeg (DirectShow-capable Windows build) | Webcam capture process. LGPL/GPL terms depend on configuration. | User obtains the executable from the upstream download pointers. To redistribute later, identify the exact build, configuration and corresponding source obligations. |
| Python 3.11; pyserial 3.5 | Host runtime and native USB device enumeration and I/O. Python uses PSF and other license notices and pyserial uses BSD terms. | Upstream installer and user-prepared wheels. Keep notices with wheels and any later embedded Python distribution. |
| OpenCV Python wheel and NumPy | Webcam numerical and DNN operations. | Pinned proposed dependencies in the webcam package. The OpenCV wrapper and core have distinct terms and wheels may include FFmpeg and other components. Use upstream wheels for private offline installs; audit the exact wheel notices before mirroring or shipping them. |
| Windows PowerShell 5.1 and .NET Framework | LiDAR desktop compilation and GUI. | Uses Windows components already installed. Their installers are not part of this project. |
| DFRobot SEN0628 and its RP2040 firmware | Independent USB LiDAR module. | Link to vendor update and format documentation. No vendor firmware, ST driver binary or vendor design files are included. |

Upstream attribution and notices: [Arduino-ESP32](https://github.com/espressif/arduino-esp32), [ESP-IDF licensing](https://docs.espressif.com/projects/esp-idf/en/latest/esp32/COPYRIGHT.html), [Arduino CLI](https://github.com/arduino/arduino-cli), [esptool](https://github.com/espressif/esptool), [OpenTrack and its per-file notices](https://github.com/opentrack/opentrack), [FFmpeg legal](https://ffmpeg.org/legal.html), [Python licenses](https://docs.python.org/3/license.html), [pyserial](https://pypi.org/project/pyserial/3.5/), [OpenCV binary wheel notices](https://pypi.org/project/opencv-python/4.11.0.86/), [NumPy license](https://numpy.org/doc/stable/license.html), [DFRobot SEN0628](https://wiki.dfrobot.com/sen0628/).

OpenTrack profiles in the candidate were derived from the working profiles and retain settings for connecting with upstream OpenTrack; the package does not reproduce OpenTrack binaries or its game list. The firmware sources use platform APIs rather than including Espressif code files. The viewer and bridges use their local dependencies via the OS or package manager.

## Name and distribution review

Use **Operation Headless Chicken LiDAR** on packages and profiles. **TrackLiDAR** is a working name only. An initial exact-string web search did not establish a conflict or clear the mark. Search registered, pending and common-law uses of TrackLiDAR, Track LiDAR, similar spellings and related hardware/software in the intended markets before adoption. [USPTO clearance guidance](https://www.uspto.gov/trademarks/search/comprehensive-clearance-search-similar-trademarks)

Use the same sanitized files on the approved website or GitHub release. Keep public links, release approval, license insertion, and executable mirroring at the owner's review checkpoint.
