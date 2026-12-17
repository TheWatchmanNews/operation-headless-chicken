"""Build and verify four allowlisted ZIPs for offline, private review."""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import tempfile
import zipfile


ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / "source" if (ROOT / "source").is_dir() else ROOT
DIST = ROOT / "dist"
PROTOTYPE_PHOTOS = ('assets/prototype/prototype-overview.jpg', 'assets/prototype/headset-reflector-front.jpg', 'assets/prototype/headset-electronics-rear.jpg', 'assets/prototype/mpu6050-headset-mount.jpg', 'assets/prototype/lidar-module-usb-front.jpg', 'assets/prototype/lidar-module-bracket-rear.jpg', 'assets/prototype/lidar-above-display.jpg')
COMMON = (
    "PROTOTYPE-PHOTOS.md", *PROTOTYPE_PHOTOS,
    "firmware/Tracker/Tracker.ino", "firmware/Tracker/Types.h", "firmware/Diagnostic/Diagnostic.ino",
    "desktop/ohc.py", "desktop/fusion.py", "OHC.cmd", "Start-Tracking.cmd", "Install-Python-Dependencies.cmd",
    "HARDWARE.md", "INSTALL.md", "TECHNOLOGY.md", "THIRD-PARTY.md", "README.md",
    "SHOPPING.md", "LICENSE", "CHANGELOG.md", "CONTRIBUTING.md", "START-HERE.md", "WIRING.html", ".gitignore",
)
VARIANTS = {
    "3DOF": ("3dof", "prototype", "3DOF", ("profiles/Operation Headless Chicken 3DOF Native.ini",)),
    "Webcam-6DOF": ("webcam", "prototype", "Webcam", ("desktop/visual.py",)),
    "LiDAR-6DOF": ("lidar", "prototype", "LiDAR", (
        "desktop/LidarViewer.cs", "desktop/FlightViewer.cs", "desktop/Flight-Viewer.ps1",
        "desktop/Compile-LiDAR.ps1", "Launch-LiDAR-Viewer.cmd",
    )),
}
ARCHIVES = {f"OHC-{key}-Review.zip" for key in VARIANTS} | {"OHC-Complete-Source-Review.zip"}


def digest(data):
    return hashlib.sha256(data).hexdigest()


def read_source(relative):
    data = (SOURCE / relative).read_bytes()
    if relative in PROTOTYPE_PHOTOS:
        if not data.startswith(b"\xff\xd8\xff") or not data.endswith(b"\xff\xd9"):
            raise ValueError(f"Invalid prototype JPEG: {relative}")
        return data
    return checked_text(relative, data)


def checked_text(relative, data):
    text = data.decode("utf-8-sig")
    machine_specific = (
        r"\b(?:192\.168|10\.\d{1,3}|172\.(?:1[6-9]|2\d|3[01]))\.\d{1,3}\.[1-9]\d{0,2}\b",
        r"(?:[0-9a-f]{2}:){5}[0-9a-f]{2}", r"\bguid-(?:center|zero)\s*=",
        r"[a-z]:[/\\](?:Users|Codex)[/\\]", r"\bCOM[0-9]+\b", r"GENERAL WEBCAM\s*\[",
        r"chatgpt\.com/library\?file_id=|oai-library:/[/]|file:/[/][/][a-z]:",
        r"\b(?:ghp_|github_pat_|sk-proj-)[a-z0-9_-]{16,}",
    )
    if any(re.search(pattern, text, flags=re.I) for pattern in machine_specific):
        raise ValueError(f"Review the candidate for machine-specific data: {relative}")
    if Path(relative).suffix == ".py":
        compile(text, relative, "exec")
    return data


PUBLIC_REPORTS = ("VERIFICATION.md", "RELEASE-TESTS.md")


def report_files():
    return {name: checked_text(name, (ROOT / name).read_bytes()) for name in PUBLIC_REPORTS}


def entries(key, variant):
    mode, layout, profile, extra = variant
    result = {name: read_source(name) for name in (*COMMON, *extra, f"profiles/Operation Headless Chicken {profile}.ini")}
    result.update(report_files())
    config = {"imu_port": 4243, "output_port": 4245, "visual_port": 4246, "rotation_layout": layout}
    if mode == "webcam":
        config.update(camera="", models="", ffmpeg="ffmpeg", horizontal_fov=65,
                      head_radius_cm=10, camera_yaw_sign=-1, camera_delay_ms=120)
    result.update({
        "mode.txt": (mode + "\n").encode(),
        "settings.json": (json.dumps(config, indent=2) + "\n").encode(),
        "requirements.txt": read_source("requirements-webcam.txt" if mode == "webcam" else "requirements.txt"),
    })
    return result


def source_entries():
    allowed = set(COMMON) | {"settings.json", "mode.txt", "requirements.txt", "requirements-webcam.txt"}
    for mode, layout, profile, extra in VARIANTS.values():
        allowed.update(extra)
        allowed.add(f"profiles/Operation Headless Chicken {profile}.ini")
    data = {"source/" + name: read_source(name) for name in allowed}
    data.update(report_files())
    for name in ("build_packages.py", "Build-Review-Packages.cmd", "MANUAL-VERIFICATION.md"):
        data[name] = checked_text(name, (ROOT / name).read_bytes())
    return data


def manifest(data):
    return "".join(f"{digest(body)}  {name}\n" for name, body in sorted(data.items())).encode()


def write_archive(path, folder, data):
    with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as bundle:
        for name, body in sorted({**data, "SHA256SUMS.txt": manifest(data)}.items()):
            entry = zipfile.ZipInfo(f"{folder}/{name}", date_time=(2026, 1, 1, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_DEFLATED
            bundle.writestr(entry, body)


def check_archive(path, expected=None):
    with zipfile.ZipFile(path) as bundle:
        names = bundle.namelist()
        if (not names or len(names) != len(set(names)) or bundle.testzip() is not None
                or any(".." in PurePosixPath(name).parts or "\\" in name for name in names)):
            raise ValueError(f"ZIP integrity check failed: {path.name}")
        roots = {PurePosixPath(name).parts[0] for name in names}
        if len(roots) != 1 or any(not name.startswith(path.stem + "/") for name in names):
            raise ValueError(f"Unexpected archive prefix: {path.name}")
        folder = roots.pop()
        prefix = folder + "/"
        actual = {name[len(prefix):]: bundle.read(name) for name in names}
        supplied = actual.pop("SHA256SUMS.txt", None)
        if not actual or (expected is not None and actual != expected) or supplied != manifest(actual):
            raise ValueError(f"File set, byte comparison or member checksum failed: {path.name}")


def package_set():
    data = {f"OHC-{key}-Review.zip": entries(key, variant) for key, variant in VARIANTS.items()}
    data["OHC-Complete-Source-Review.zip"] = source_entries()
    return data


def check_all(where, expected=None):
    if {f.name for f in where.glob("*.zip")} != ARCHIVES:
        raise ValueError("The output folder does not contain exactly the four review packages.")
    sums = manifest({name: (where / name).read_bytes() for name in ARCHIVES})
    if (where / "SHA256SUMS.txt").read_bytes() != sums:
        raise ValueError("Archive checksums differ.")
    for name in sorted(ARCHIVES):
        check_archive(where / name, None if expected is None else expected[name])
        print(f"Verified {name}")


def main():
    parser = argparse.ArgumentParser()
    actions = parser.add_mutually_exclusive_group()
    actions.add_argument("--verify", action="store_true", help="check existing ZIPs against their stored checksums")
    actions.add_argument("--verify-source", action="store_true", help="also compare ZIP contents to current sources")
    actions.add_argument("--plan", action="store_true", help="compile-check source and show package contents without writing")
    parser.add_argument("--output", choices=("dist", "dist-v0.1.0-review", "dist-v0.1.0-revised", "dist-v0.1.0-final"), default="dist")
    args = parser.parse_args()
    destination = ROOT / args.output
    if args.verify:
        check_all(destination)
        return
    expected = package_set()
    if args.plan:
        for name, data in expected.items():
            print(f"{name}: {len(data)} files plus its checksum manifest")
        return
    if args.verify_source:
        check_all(destination, expected)
    else:
        if destination.exists():
            raise SystemExit(f"{destination} already exists. Use --verify or the separate review output folder.")
        if destination != DIST and DIST.exists():
            check_all(DIST)
        with tempfile.TemporaryDirectory(prefix="ohc-package-", dir=ROOT) as temp:
            output = Path(temp) / "dist"
            output.mkdir()
            for name, data in expected.items():
                write_archive(output / name, Path(name).stem, data)
            (output / "SHA256SUMS.txt").write_bytes(manifest({name: (output / name).read_bytes() for name in ARCHIVES}))
            check_all(output, expected)
            output.rename(destination)
    for name in sorted(ARCHIVES):
        print(destination / name)
    print(destination / "SHA256SUMS.txt")


if __name__ == "__main__":
    main()
