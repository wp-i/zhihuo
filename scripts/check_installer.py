"""Exercise the real Setup in a NEW, DISPOSABLE Windows user account only."""
import argparse
import ctypes
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time
import winreg

from check_payload import ROOT, check, run, version, windows_only
from installer import check_metadata, sha256, wrap
from release_common import FX, link_target
from verify_ui import compile_verifier


LOCAL = Path(os.environ["LOCALAPPDATA"])
HOME = LOCAL / "Programs/ZhiHuo"
APP = HOME / "ZhiHuo.exe"
REMOVE = HOME / "Uninstall.exe"
PROFILE = LOCAL / "Zhihuo/Workshop"
KEY = r"Software\Microsoft\Windows\CurrentVersion\Uninstall\ZhiHuoWorkshop"


def link(folder_id):
    path = ctypes.create_unicode_buffer(260)
    if ctypes.windll.shell32.SHGetFolderPathW(None, folder_id, None, 0, path) or not path.value:
        raise OSError("Windows shell folder not found")
    return Path(path.value) / "枝火.lnk"


def registration():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, KEY, 0, winreg.KEY_READ | winreg.KEY_WOW64_64KEY) as key:
            return {name: winreg.QueryValueEx(key, name)[0] for name in (
                "DisplayVersion", "InstallLocation", "UninstallString", "QuietUninstallString", "PackageSha256"
            )}
    except FileNotFoundError:
        return None


def setup(path, success=True):
    result = subprocess.run([path, "/S"], env=windows_only(), cwd=path.parent, timeout=75)
    if (result.returncode == 0) != success:
        raise RuntimeError(f"{path.name} returned {result.returncode}, expected success={success}")


def interactive_setup(installer, scratch):
    """Start the real default installer, then drive only its own accessible controls."""
    driver = scratch / "FirstUse.exe"
    subprocess.run([
        FX / "csc.exe", "/nologo", "/target:exe", "/platform:x64", "/codepage:65001",
        "/out:" + str(driver), "/warnaserror+", "/r:System.dll", "/r:System.Core.dll",
        *("/r:" + str(FX / "WPF" / name) for name in (
            "UIAutomationClient.dll", "UIAutomationTypes.dll", "WindowsBase.dll")),
        ROOT / "tests/installation/FirstUse.cs",
    ], check=True)
    subprocess.run([driver, installer], cwd=scratch, timeout=330, check=True,
                   env=dict(windows_only(), ZHIHUO_DISPOSABLE_USER="1"))


def uninstall(*owned_links, keep=()):
    setup(REMOVE)
    # NSIS relaunches from a temporary directory. The helper drops its
    # registration before removing the owned links and the staging folder.
    # Wait for the full postcondition, including any unrelated files we kept.
    deadline = time.monotonic() + 20
    while True:
        pending = [p for p in (APP, REMOVE, *owned_links) if p.exists()]
        registered = registration() is not None
        try:
            contents_ok = set(HOME.iterdir()) == set(keep) if keep else not HOME.exists()
        except FileNotFoundError:
            contents_ok = False
        if not pending and not registered and contents_ok:
            return
        if time.monotonic() >= deadline:
            raise RuntimeError(f"Uninstall incomplete: {pending=}, {registered=}, {contents_ok=}")
        time.sleep(0.1)


def older_build(directory):
    """Compile a lower-version fixture in a throwaway copy. Never ship this file."""
    for name in ("desktop", "course", "vendor", "installer"):
        shutil.copytree(ROOT / name, directory / name)
    (directory / "scripts").mkdir()
    shutil.copyfile(ROOT / "scripts/build.py", directory / "scripts/build.py")
    for name in ("desktop/app.manifest", "desktop/Program.cs"):
        path = directory / name
        versioned = path.read_text(encoding="utf-8").replace(version() + ".0", "0.0.1.0")
        path.write_text(versioned, encoding="utf-8")
    exe = directory / "ZhiHuo.exe"
    subprocess.run([
        sys.executable, "-X", "utf8", directory / "scripts/build.py", "--standalone",
        "--out", exe, "--publisher", directory / "installer/ZhiHuo.publisher",
    ], check=True)
    wrapper = directory / "ZhiHuo-Older-Test.exe"
    wrap(exe, wrapper)
    return wrapper


def verify_install(desktop, menu):
    key = registration()
    assert key and key["DisplayVersion"] == version(), key
    assert Path(key["InstallLocation"]) == HOME
    assert key["UninstallString"] == f'"{REMOVE}"'
    assert key["QuietUninstallString"] == f'"{REMOVE}" /S'
    assert key["PackageSha256"] == sha256(APP) and REMOVE.is_file()
    check_metadata([APP, REMOVE], version())
    assert (HOME / "LICENSE.txt").read_bytes() == (ROOT / "LICENSE").read_bytes()
    assert (HOME / "THIRD-PARTY-NOTICES.txt").read_bytes() == (ROOT / "vendor/NOTICES.txt").read_bytes()
    for shortcut in (menu, desktop):
        assert Path(link_target(shortcut) or "") == APP, shortcut
        assert not int.from_bytes(shortcut.read_bytes()[20:24], "little") & 0x20
    print("PASS per-user registration, Start menu, desktop, executable hash and licenses", flush=True)


def lifecycle(packages, upgrade):
    if not __debug__:
        raise RuntimeError("Run checks without -O")
    desktop, menu = link(0x10), link(0x02)
    if registration() is not None or any(p.exists() for p in (HOME, PROFILE, desktop, menu)):
        raise RuntimeError("Test account is not empty. Nothing was installed.")
    release = packages / f"ZhiHuo-Setup-{version()}-x64.exe"
    digest = sha256(release)
    if (packages / "SHA256SUMS.txt").read_text(encoding="ascii") != f"{digest}  {release.name}\n":
        raise RuntimeError("Installer checksum mismatch")
    print("Testing SHA-256", digest, flush=True)

    with tempfile.TemporaryDirectory(prefix="枝火 安装验收 ") as tmp:
        scratch = Path(tmp)
        installer = scratch / release.name
        shutil.copyfile(release, installer)
        assert sha256(installer) == digest
        verifier = compile_verifier(scratch)

        def exercise(mode):
            env = dict(windows_only(), ZHIHUO_DISPOSABLE_USER="1")
            subprocess.run([verifier, mode, "--installed"], env=env, cwd=scratch, timeout=120, check=True)

        interactive_setup(installer, scratch)
        verify_install(desktop, menu)
        save = PROFILE / "progress-v1.json"
        assert save.is_file()
        cut = json.loads(save.read_text(encoding="utf-8"))["firstCut"]
        assert cut["expression"] == cut["applied"] == "23 - 8" and cut["seconds"] == 15 and not cut["resume"]
        saved = sha256(save)
        check(APP)
        assert sha256(save) == saved, "Probing must not change the learner profile"
        initial = run(APP, "--local-status", scratch)
        assert initial["completed"] == 0 and initial["drafts"] == 0
        exercise("delivery")
        assert save.is_file()
        saved = sha256(save)
        setup(installer)
        assert sha256(save) == saved
        exercise("delivery-restore")
        status = run(APP, "--local-status", scratch)
        assert status["completed"] >= 1 and status["drafts"] >= 1
        saved = sha256(save)
        print("PASS installed UI, reinstall and draft recovery", flush=True)

        # Hold a real application process open waiting for its evaluate request.
        with subprocess.Popen([APP, "--evaluate"], env=windows_only(), stdin=subprocess.PIPE,
                              stdout=subprocess.PIPE, cwd=scratch) as child:
            try:
                setup(installer, success=False)
                assert child.poll() is None
            finally:
                child.communicate(b"{}", timeout=15)
        verify_install(desktop, menu)
        assert sha256(save) == saved
        print("PASS running instance protected", flush=True)

        unrelated = HOME / "personal-note.txt"
        unrelated.write_bytes(b"keep")
        uninstall(desktop, menu, keep=(unrelated,))
        assert not desktop.exists() and not menu.exists() and sha256(save) == saved
        assert unrelated.read_bytes() == b"keep"
        assert sorted(HOME.iterdir()) == [unrelated]
        unrelated.unlink()
        HOME.rmdir()
        print("PASS uninstall preserves progress and unrelated files", flush=True)

        if upgrade:
            older = older_build(scratch / "fixture")
            setup(older)
            assert registration()["DisplayVersion"] == "0.0.1"
            setup(installer)
            verify_install(desktop, menu)
            setup(older, success=False)
            verify_install(desktop, menu)
            assert sha256(save) == saved
            assert run(APP, "--local-status", scratch)["completed"] == status["completed"]
            uninstall(desktop, menu)
            print("PASS upgrade from lower-version fixture, downgrade rejected", flush=True)

        desktop.write_bytes(b"existing file")
        setup(installer)
        assert desktop.read_bytes() == b"existing file"
        assert Path(link_target(menu) or "") == APP
        assert run(APP, "--local-status", scratch)["drafts"] == status["drafts"]
        uninstall(menu)
        assert desktop.read_bytes() == b"existing file" and not menu.exists()
        assert sha256(save) == saved and not HOME.exists()
        desktop.unlink()
        print("PASS shortcut collision, progress after reinstall and final cleanup", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--disposable-user", action="store_true", required=True,
                        help="Install/uninstall in this disposable test account and leave sample progress")
    parser.add_argument("--upgrade", action="store_true", help="Also compile and install a downgrade fixture")
    parser.add_argument("--packages", type=Path, default=ROOT / "dist")
    args = parser.parse_args()
    lifecycle(args.packages.resolve(), args.upgrade)
