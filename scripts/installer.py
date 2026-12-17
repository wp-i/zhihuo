"""Build the NSIS wrapper for a tested standalone Windows workshop."""
import hashlib
import os
from pathlib import Path
import re
import shutil
import subprocess

from check_payload import ROOT
from release_common import FX, inspect_app, version_text


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def compiler():
    path = (os.environ.get("MAKENSIS") or shutil.which("makensis")
            or str(Path(os.environ["ProgramFiles(x86)"]) / "NSIS/makensis.exe"))
    tool = Path(path).resolve(strict=True)
    number = subprocess.check_output([tool, "/VERSION"], text=True).strip()
    match = re.match(r"v(\d+)\.(\d+)", number)
    if not match or tuple(map(int, match.groups())) < (3, 12):
        raise RuntimeError("NSIS 3.12 or later is required to build the installer")
    print("NSIS", number, flush=True)
    return tool


def wrap(exe, destination):
    helper = exe.parent / "InstallFile.exe"
    if helper.exists() or destination.exists():
        raise FileExistsError("Use a new staging directory")
    version = version_text(inspect_app(exe))
    subprocess.run([
        FX / "csc.exe", "/nologo", "/target:winexe", "/platform:x64", "/optimize+",
        "/codepage:65001", "/utf8output", "/warnaserror+", "/out:" + str(helper),
        ROOT / "installer/InstallFile.cs", ROOT / "desktop/DesktopEntry.cs",
    ], check=True)
    fields = {
        "VERSION": version, "DELIVERY": destination, "WORKSHOP_ICON": ROOT / "desktop/app.ico",
        "WORKSHOP": exe, "HELPER": helper, "SHA256": sha256(exe),
    }
    subprocess.run([
        compiler(), "/V2", "/WX", "/INPUTCHARSET", "UTF8",
        *(f"/D{key}={value}" for key, value in fields.items()), ROOT / "installer/Setup.nsi",
    ], check=True)
    if not destination.is_file() or destination.stat().st_size < 100_000:
        raise RuntimeError("Missing or incomplete setup executable")
