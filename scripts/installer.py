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
    metadata = helper.with_suffix(".version.cs")
    metadata.write_text(
        'using System.Reflection;\n[assembly: AssemblyProduct("枝火")]\n'
        '[assembly: AssemblyTitle("枝火安装助手")]\n'
        f'[assembly: AssemblyVersion("{version}.0")]\n'
        f'[assembly: AssemblyFileVersion("{version}.0")]\n',
        encoding="utf-8",
    )
    subprocess.run([
        FX / "csc.exe", "/nologo", "/target:winexe", "/platform:x64", "/optimize+",
        "/codepage:65001", "/utf8output", "/warnaserror+", "/out:" + str(helper),
        ROOT / "installer/InstallFile.cs", ROOT / "desktop/DesktopEntry.cs", metadata,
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
    check_metadata([exe, helper, destination], version)


def check_metadata(files, version):
    """Signing policies pin ProductName and both four-part version strings."""
    script = r"""
    $ErrorActionPreference = "Stop"
    foreach ($file in ($env:ZH_FILES -split '\|')) {
        $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($file)
        if ($info.ProductName -cne $env:ZH_PRODUCT -or
            $info.ProductVersion -cne $env:ZH_VERSION -or $info.FileVersion -cne $env:ZH_VERSION) {
            throw "Inconsistent product or version metadata in $file"
        }
    }
    """
    env = dict(os.environ, ZH_PRODUCT="枝火", ZH_VERSION=version + ".0")
    # Pass paths as data. Never splice a checkout path into PowerShell code.
    env["ZH_FILES"] = "|".join(str(p.resolve(strict=True)) for p in files)
    subprocess.run([
        Path(os.environ["SystemRoot"]) / "System32/WindowsPowerShell/v1.0/powershell.exe",
        "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script,
    ], check=True, env=env, creationflags=subprocess.CREATE_NO_WINDOW)
