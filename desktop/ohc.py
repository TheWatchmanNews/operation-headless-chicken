"""Portable Operation Headless Chicken receiver, setup and firmware tooling."""
import argparse
from contextlib import ExitStack, contextmanager
import getpass
import ipaddress
import json
import math
import os
from pathlib import Path
import select
import socket
import struct
import subprocess
import sys
import tempfile
import time

ROOT = Path(__file__).resolve().parent.parent
HERE = ROOT / "desktop"
LOCAL = "127.0.0.1"
POSE = struct.Struct("<6d")
VISUAL = struct.Struct("<8d")
LIDAR = struct.Struct("<3d")
FQBN = "esp32:esp32:esp32s3:FlashSize=16M,PSRAM=opi,CDCOnBoot=cdc"


def private_ip(value):
    ip = ipaddress.IPv4Address(value)
    if not any(ip in ipaddress.IPv4Network(net) for net in ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16")):
        raise ValueError("Use a private IPv4 address on the tracker LAN.")
    return str(ip)


def ports():
    from serial.tools import list_ports
    return list(list_ports.comports())


def native_port(name):
    matches = [p for p in ports() if (p.vid, p.pid) == (0x303A, 0x1001)]
    if name:
        matches = [p for p in matches if p.device.casefold() == name.casefold()]
    if len(matches) != 1:
        raise ValueError("Connect the intended native ESP32 USB Serial/JTAG port. Run OHC.cmd devices, then specify --port.")
    return matches[0].device


@contextmanager
def serial_connection(name):
    import serial
    with serial.Serial(port=None, baudrate=115200, timeout=.02, write_timeout=1) as device:
        device.dtr = device.rts = False
        device.port = native_port(name)
        device.open()
        device.reset_input_buffer()
        yield device


def read_line(device, deadline):
    while time.monotonic() < deadline:
        line = device.readline().decode("ascii", errors="ignore").strip()
        if line:
            yield line


def status(device):
    device.write(b"STATUS\n")
    for line in read_line(device, time.monotonic() + 4):
        if line.startswith("ready="):
            return line
    raise RuntimeError("The selected port did not answer STATUS. Check the native USB jack and close other serial tools.")


def setup(args):
    with serial_connection(args.port) as device:
        print(status(device))
        if args.action == "status":
            return
        if args.action == "calibrate":
            device.write(b"CAL\n")
            started = False
            for line in read_line(device, time.monotonic() + 30):
                if line.startswith("CALIBRATING"):
                    started = True
                    print(line)
                if started and line == "READY":
                    print("READY")
                    return
            raise RuntimeError("CAL did not report a complete calibration. Keep the board still and check STATUS.")
        host = private_ip(args.pc_ip)
        ssid = input("2.4 GHz Wi-Fi SSID: ").encode()
        password = getpass.getpass("Wi-Fi passphrase (hidden): ").encode()
        if not 1 <= len(ssid) <= 32 or not 8 <= len(password) <= 64:
            raise ValueError("SSID or passphrase is outside the firmware's supported byte length.")
        if any(c in ssid + password for c in b"\t\r\n\x00"):
            raise ValueError("SSID and passphrase cannot contain tabs, newlines or NUL.")
        device.write(b"SET\t" + ssid + b"\t" + password + b"\t" + host.encode() + b"\t" +
                     str(args.imu_port).encode() + b"\n")
        for line in read_line(device, time.monotonic() + 10):
            if line == "SET OK":
                print("Wi-Fi destination saved on the board.")
                return
            if line in ("SET INVALID", "SAVE FAILED"):
                raise RuntimeError(line)
        raise RuntimeError("The tracker did not acknowledge provisioning.")


def firmware(args):
    sketch = ROOT / "firmware" / args.sketch
    output = ROOT / "build" / args.sketch
    cli = args.cli
    if args.action == "build":
        subprocess.run([cli, "compile", "--fqbn", FQBN, "--output-dir", str(output), str(sketch)], check=True)
        return
    port = native_port(args.port)
    for name in [args.sketch + ".ino" + ext for ext in (".bin", ".bootloader.bin", ".partitions.bin")]:
        if not (output / name).is_file():
            raise RuntimeError("Build this sketch first. The expected output is missing " + name)
    if input(f"Type {port} to confirm it is your ESP32-S3-N16R8 headset board: ").strip().upper() != port.upper():
        raise RuntimeError("Upload cancelled.")
    subprocess.run([cli, "upload", "--fqbn", FQBN, "--port", port, "--input-dir", str(output), str(sketch)], check=True)


def datagram(data, layout):
    if len(data) != layout.size:
        return None
    values = layout.unpack(data)
    return values if all(map(math.isfinite, values)) else None


def orientation(values, layout):
    yaw, pitch, roll = values
    return (yaw, roll + 90, -pitch) if layout == "prototype" else (yaw, pitch, roll)


def imu_readiness(line):
    value = dict(field.split("=", 1) for field in line.split() if "=" in field).get("ready")
    return {"0": False, "1": True}.get(value)


class Combiner:
    def __init__(self, mode, layout, delay=.12, yaw_sign=-1):
        self.layout = layout
        self.position = (0.0, 0.0, 0.0)
        self.fusion = None
        if mode == "webcam":
            from fusion import Fusion
            self.fusion = Fusion(delay, yaw_sign)

    def lidar(self, position):
        self.position = (position[0] / 10, position[1] / 10, -position[2] / 10)

    def webcam(self, packet, now):
        pose, acquired, confidence = packet[:6], packet[6], packet[7]
        if confidence < .85 or not 0 <= now - acquired < .20:
            self.fusion.lost()
            self.fusion.last_good = None
        else:
            self.fusion.visual(acquired, pose)

    def imu(self, rotation, now):
        if self.fusion is None:
            return POSE.pack(*self.position, *orientation(rotation, self.layout))
        x, y, z, *angles = self.fusion.imu(now, rotation)
        return POSE.pack(x, y, -z, *orientation(angles, self.layout))


def bind(stack, host, port):
    sock = stack.enter_context(socket.socket(socket.AF_INET, socket.SOCK_DGRAM))
    if hasattr(socket, "SO_EXCLUSIVEADDRUSE"):
        sock.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
    sock.bind((host, port))
    return sock


def launch_sensor(mode, cfg, directory, stop):
    if mode == "webcam":
        if not cfg.get("camera") or not cfg.get("models"):
            raise ValueError("Set the DirectShow camera name and local OpenTrack models directory in settings.json.")
        cfg["models"] = str((ROOT / cfg["models"]).resolve())
        binary = cfg.get("ffmpeg", "ffmpeg")
        cfg["ffmpeg"] = str((ROOT / binary).resolve()) if Path(binary).parent != Path(".") else binary
        for name in ("head-localizer.onnx", "head-pose-0.4-small-f32.onnx"):
            if not (Path(cfg["models"]) / name).is_file():
                raise ValueError("The installed OpenTrack models directory is missing " + name)
        settings = directory / "camera.json"
        settings.write_text(json.dumps(cfg), encoding="utf-8")
        return subprocess.Popen([sys.executable, "-B", str(HERE / "visual.py"), "--settings",
                                 str(settings), "--stop-file", str(stop)], cwd=ROOT,
                                creationflags=subprocess.CREATE_NEW_PROCESS_GROUP)
    env = dict(os.environ, CHICKEN_LIDAR_DIR=str(ROOT), OHC_SOURCE=str(HERE), OHC_STOP=str(stop),
               OHC_LIDAR_PORT=str(cfg["visual_port"]))
    script = (HERE / "Flight-Viewer.ps1").read_text(encoding="utf-8-sig")
    return subprocess.Popen(["powershell.exe", "-NoProfile", "-STA", "-Command", script], env=env, cwd=ROOT,
                            creationflags=subprocess.CREATE_NEW_PROCESS_GROUP)


def run(args, mode):
    config_path = ROOT / "settings.json"
    cfg = json.loads(config_path.read_text(encoding="utf-8-sig"))
    layout = args.layout or cfg.get("rotation_layout", "native")
    if layout not in ("native", "prototype"):
        raise ValueError("rotation_layout must be native or prototype.")
    print(f"Rotation layout: {layout}. Set --layout prototype or --layout native to override.", flush=True)
    print("Set the headset on a firm surface and keep it still until MPU6050 input is active.", flush=True)
    combined = Combiner(mode, layout, cfg.get("camera_delay_ms", 120) / 1000, cfg.get("camera_yaw_sign", -1))
    peer = private_ip(args.tracker_ip) if args.tracker_ip else None
    serial_buffer = bytearray()
    with ExitStack() as stack:
        out = stack.enter_context(socket.socket(socket.AF_INET, socket.SOCK_DGRAM))
        imu = board = secondary = process = None
        if args.wired:
            board = stack.enter_context(serial_connection(args.port))
            initial_status = status(board)
            print(initial_status, flush=True)
            if imu_readiness(initial_status) is False:
                print("The wired IMU reports ready=0. Leave the headset stationary while it initializes.", flush=True)
            board.write(b"USB\n")
        else:
            imu = bind(stack, "0.0.0.0", cfg["imu_port"])
        if mode != "3dof":
            secondary = bind(stack, LOCAL, cfg["visual_port"])
        temp = Path(stack.enter_context(tempfile.TemporaryDirectory(prefix="ohc-")))
        stop = temp / "stop"
        sockets = [sock for sock in (imu, secondary) if sock is not None]
        first_pose = first_position = False
        startup_deadline = time.monotonic() + 30
        startup_warning = False
        try:
            if secondary:
                process = launch_sensor(mode, cfg, temp, stop)
            if mode == "lidar":
                print("In the LiDAR viewer, place the reflector within Marker min/max before Center / Calibrate.", flush=True)
            print(f"{mode} bridge waiting. Start OpenTrack UDP input on {cfg['output_port']}.", flush=True)
            while True:
                if process and process.poll() is not None:
                    print(f"Position viewer exited ({process.returncode}). Rotation continues with held translation.", flush=True)
                    process = None
                newest = None
                if board:
                    serial_buffer.extend(board.read(board.in_waiting or 1))
                    while b"\n" in serial_buffer:
                        raw, _, rest = serial_buffer.partition(b"\n")
                        serial_buffer = bytearray(rest)
                        fields = raw.strip().split(b",")
                        if len(fields) == 4 and fields[0] == b"P":
                            try:
                                sample = tuple(map(float, fields[1:]))
                            except ValueError:
                                continue
                            if all(map(math.isfinite, sample)):
                                out.sendto(combined.imu(sample, time.monotonic()), (LOCAL, cfg["output_port"]))
                                newest = sample
                    if len(serial_buffer) > 1024:
                        serial_buffer.clear()
                ready = select.select(sockets, [], [], 0 if board else .1)[0] if sockets else []
                for sock in ready:
                    data, sender = sock.recvfrom(512)
                    now = time.monotonic()
                    if sock is secondary:
                        values = datagram(data, LIDAR if mode == "lidar" else VISUAL)
                        if values is None:
                            continue
                        if mode == "lidar":
                            combined.lidar(values)
                        else:
                            combined.webcam(values, now)
                            if not combined.fusion.visual_valid:
                                continue
                        if not first_position:
                            first_position = True
                            print("Position input active. Recenter in OpenTrack at your neutral pose.", flush=True)
                        continue
                    values = datagram(data, POSE)
                    if values is None or values[:3] != (0, 0, 0):
                        continue
                    try:
                        address = private_ip(sender[0])
                    except ValueError:
                        continue
                    if peer is None:
                        peer = address
                    if address != peer:
                        continue
                    newest = values[3:]
                    out.sendto(combined.imu(newest, now), (LOCAL, cfg["output_port"]))
                if newest is not None and not first_pose:
                    first_pose = True
                    print(f"MPU6050 input active ({peer or 'USB'}).", flush=True)
                if not first_pose and not startup_warning and time.monotonic() >= startup_deadline:
                    startup_warning = True
                    if board:
                        print("No wired IMU poses after 30 seconds. Stop the bridge, disconnect headset power, "
                              "reconnect with the headset stationary, wait about 30 seconds, then restart. "
                              "If it still fails, check STATUS, the native USB jack, and MPU6050 wiring.", flush=True)
                    else:
                        print("No Wi-Fi IMU poses after 30 seconds. Check stationary startup, the tracker LAN "
                              "and the configured receiver address and port. Wi-Fi poses do not report readiness.", flush=True)
        finally:
            if board:
                try:
                    board.write(b"WIFI\n")
                    board.flush()
                except OSError:
                    pass
            stop.touch()
            if process:
                try:
                    process.wait(timeout=6)
                except subprocess.TimeoutExpired:
                    process.terminate()
                    process.wait(timeout=3)


def self_test():
    assert POSE.size == 48 and datagram(b"short", POSE) is None
    assert datagram(POSE.pack(0, 0, 0, math.nan, 0, 0), POSE) is None
    assert orientation((12, -3, -82), "native") == (12, -3, -82)
    assert imu_readiness("ready=0 cal=0 n=0") is False
    assert imu_readiness("ready=1 cal=400 n=500") is True
    assert imu_readiness("ready=unknown cal=0") is None
    model = Combiner("lidar", "prototype")
    assert POSE.unpack(model.imu((12, -3, -82), 0)) == (0, 0, 0, 12, 8, 3)
    model.lidar((40, 25, 60))
    assert POSE.unpack(model.imu((12, -3, -82), .01)) == (4, 2.5, -6, 12, 8, 3)
    assert POSE.unpack(model.imu((-9, -8, -84), .02)) == (4, 2.5, -6, -9, 6, 8)
    model = Combiner("webcam", "native")
    for index in range(180):
        now = index * .01
        model.imu((0, 0, 0), now)
        if index % 6 == 0:
            model.webcam((10, 20, -50, 0, 0, 0, now, .98), now)
    for index in range(180, 300):
        now = index * .01
        model.imu((0, 0, 0), now)
        if index % 6 == 0:
            model.webcam((13, 23, -46, 0, 0, 0, now, .98), now)
    pose = POSE.unpack(model.imu((0, 0, 0), 3.01))
    assert pose[0] > 2.9 and pose[1] > 2.9 and pose[2] < -3.9
    assert POSE.unpack(model.imu((10, 2, 3), 3.4))[:3] == pose[:3]
    print("Synthetic pose layout, mappings, webcam acquisition and held translation passed.")


def main():
    parser = argparse.ArgumentParser()
    sub = parser.add_subparsers(dest="action", required=True)
    sub.add_parser("devices")
    sub.add_parser("self-test")
    live = sub.add_parser("run")
    live.add_argument("--mode", choices=["3dof", "webcam", "lidar"])
    live.add_argument("--layout", choices=["native", "prototype"])
    live.add_argument("--tracker-ip")
    live.add_argument("--wired", action="store_true")
    live.add_argument("--port")
    for command in ("status", "calibrate", "provision"):
        settings = sub.add_parser(command)
        settings.add_argument("--port")
        if command == "provision":
            settings.add_argument("--pc-ip", required=True)
            settings.add_argument("--imu-port", type=int, default=4243, choices=range(1, 65536), metavar="PORT")
    for command in ("build", "upload"):
        builder = sub.add_parser(command)
        builder.add_argument("--sketch", choices=["Tracker", "Diagnostic"], default="Tracker")
        builder.add_argument("--cli", default="arduino-cli")
        if command == "upload":
            builder.add_argument("--port", required=True)
    args = parser.parse_args()
    if args.action == "devices":
        for port in ports():
            native = " [ESP native USB family]" if (port.vid, port.pid) == (0x303A, 0x1001) else ""
            print(f"{port.device}: {port.description}{native}")
    elif args.action in ("status", "calibrate", "provision"):
        setup(args)
    elif args.action in ("build", "upload"):
        firmware(args)
    elif args.action == "self-test":
        self_test()
    else:
        mode = args.mode or (ROOT / "mode.txt").read_text(encoding="utf-8-sig").strip()
        run(args, mode)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        print("Tracking stopped.")
    except (ValueError, OSError, RuntimeError, ImportError, subprocess.SubprocessError) as error:
        sys.exit(str(error))
