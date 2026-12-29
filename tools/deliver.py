"""Validate the Quest APK and assemble a single EvacAI lab delivery."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import zipfile

ROOT = Path(__file__).resolve().parents[1]


def require(condition, message):
    if not condition:
        raise SystemExit(message)


def prepare(apk, output, revision, tag, sdk):
    require(re.fullmatch(r"[0-9a-f]{40}", revision), "Expected full Git SHA")
    require(apk.is_file(), "Quest APK missing")
    badging = subprocess.check_output(
        [str(sdk / ("aapt.exe" if os.name == "nt" else "aapt")), "dump", "badging", str(apk)],
        text=True, encoding="utf-8", errors="replace")
    package = re.search(r"package: name='com\.evacai\.lab\.ev40quest2' versionCode='(\d+)' versionName='(\d+\.\d+(?:\.\d+)?)'", badging)
    require(package and "android.hardware.vr.headtracking" in badging, "Wrong app or missing VR support")
    code, version = package.groups()
    if tag:
        require(re.fullmatch("v" + re.escape(version) + (r"(?:\.0)?" if version.count(".") == 1 else "") +
                             r"(?:-rc\.[1-9][0-9]*)?", tag), "Release tag does not match APK version")
    with zipfile.ZipFile(apk) as archive:
        for lib in ("libUnityOpenXR.so", "libil2cpp.so"):
            require("lib/arm64-v8a/" + lib in archive.namelist(), "Missing ARM64 " + lib)
    signer = subprocess.check_output(
        ["java", "-jar", str(sdk / "lib/apksigner.jar"), "verify", "--print-certs", str(apk)],
        text=True)
    certificate = re.search(r"certificate SHA-256 digest: ([0-9a-fA-F]{64})", signer)
    require(certificate, "No signing certificate")
    output.mkdir(parents=True, exist_ok=True)
    require(not any(output.iterdir()), "Use a fresh delivery directory")
    shutil.copyfile(apk, output / "EvacAI-Quest2.apk")
    with zipfile.ZipFile(output / "EvacAI-Analytics.zip", "w", zipfile.ZIP_DEFLATED) as archive:
        for name in ("requirements.txt", "pyproject.toml"):
            archive.write(ROOT / "analytics" / name, name)
        for name in ("__init__", "api", "dataset", "trials", "cli", "loader", "metrics", "report"):
            path = Path("src/evacai_analytics") / (name + ".py")
            source = ROOT / "analytics" / path
            compile(source.read_bytes(), str(path), "exec")
            archive.write(source, str(path))
        archive.write(ROOT / "docs/EV-40-integration.md", "INSTRUCTIONS.md")
    shutil.copyfile(ROOT / "docs/quest-setup.md", output / "Quest-setup.md")
    (output / "delivery.json").write_text(json.dumps(dict(
        commit=revision, version=version, versionCode=int(code), tag=tag or None,
        certificateSHA256=certificate.group(1)), indent=2) + "\n", encoding="utf-8")
    lines = [hashlib.sha256(path.read_bytes()).hexdigest() + "  " + path.name
             for path in sorted(output.iterdir())]
    (output / "SHA256SUMS").write_bytes(("\n".join(lines) + "\n").encode())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("revision")
    parser.add_argument("--tag", default="")
    parser.add_argument("--sdk", type=Path, required=True)
    args = parser.parse_args()
    prepare(args.apk, args.destination, args.revision, args.tag, args.sdk)
