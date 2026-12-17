"""Run both courses with the packaged Jint engine, with only Windows on PATH."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import tempfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]


def version():
    identity = ET.parse(ROOT / "desktop/app.manifest").getroot().find(
        "{urn:schemas-microsoft-com:asm.v1}assemblyIdentity"
    )
    major, minor, patch, revision = map(int, identity.attrib["version"].split("."))
    if revision != 0:
        raise ValueError("The installer expects a three-part release version")
    return f"{major}.{minor}.{patch}"


def windows_only():
    system = Path(os.environ["SystemRoot"])
    env = {k: v for k, v in os.environ.items() if k.upper() in {
        "SYSTEMROOT", "WINDIR", "SYSTEMDRIVE", "COMSPEC", "OS", "PROGRAMDATA",
        "APPDATA", "LOCALAPPDATA", "USERPROFILE", "TEMP", "TMP", "PROGRAMFILES",
        "PROGRAMFILES(X86)", "PROGRAMW6432", "PROCESSOR_ARCHITECTURE", "NUMBER_OF_PROCESSORS",
    }}
    env["PATH"] = os.pathsep.join([str(system / "System32"), str(system)])
    return env


def run(exe, flag, cwd, request=None):
    result = subprocess.run(
        [exe, flag], input=json.dumps(request).encode() if request is not None else b"",
        capture_output=True, check=True, cwd=cwd, env=windows_only(), timeout=25,
    )
    return json.loads(result.stdout)


def check(exe):
    exe = exe.resolve(strict=True)
    total = 0
    lessons = 0
    with tempfile.TemporaryDirectory(prefix="枝火 测试 ") as isolated:
        status = run(exe, "--local-status", isolated)
        if (status["appId"] != "Zhihuo.Workshop" or status["version"] != version()
                or status["nextLaunchVersion"] != version()
                or Path(status["binary"]) != exe or Path(status["module"]) != exe
                or Path(status["profileDirectory"]) != Path(os.environ["LOCALAPPDATA"]) / "Zhihuo/Workshop"):
            raise RuntimeError("Unexpected standalone build, version or profile")

        def load(name):
            return json.loads((ROOT / "course" / name).read_text(encoding="utf-8"))

        sample = load("video-preview.json")
        for course in ("course.json", "board.json"):
            units, names = [], {}
            for lesson in load(course)["lessons"]:
                deps = lesson["deps"] + (["duration"] if lesson["id"] == "chapters" else [])
                units.append({
                    "name": lesson["fn"], "legacyName": lesson.get("legacyName"),
                    "code": lesson.get("reference") or sample[lesson["id"]],
                    "helpers": [names[dep] for dep in deps],
                })
                names[lesson["id"]] = lesson["fn"]
                cases = lesson["cases"]
                answer = run(exe, "--evaluate", isolated,
                             {"program": units, "cases": cases, "verify": True})
                rows = answer.get("rows") or []
                if not cases or len(rows) != len(cases) or not all(r.get("pass") for r in rows):
                    raise RuntimeError(f"{lesson['id']}: {answer}")
                total += len(rows)
                lessons += 1
        if lessons < 12 or total < 61:
            raise RuntimeError("Incomplete exercise set")
    print(f"PASS ZhiHuo {version()} with Windows-only PATH: {lessons} exercises, {total} cases")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("exe", type=Path)
    check(parser.parse_args().exe)
