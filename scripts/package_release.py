"""Build and validate ZhiHuo Setup. Never run Setup on the build machine."""
import argparse
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

from check_payload import ROOT, check, version
from installer import sha256, wrap


def build(output):
    output.mkdir(parents=True, exist_ok=True)
    name = f"ZhiHuo-Setup-{version()}-x64.exe"
    if (output / name).exists() or (output / "SHA256SUMS.txt").exists():
        raise FileExistsError("Choose a fresh --out directory to keep earlier builds intact")
    with tempfile.TemporaryDirectory(prefix="zhihuo-build-") as tmp:
        folder = Path(tmp)
        binary = folder / "ZhiHuo.exe"
        subprocess.run([
            sys.executable, "-X", "utf8", ROOT / "scripts/build.py", "--standalone",
            "--publisher", ROOT / "installer/ZhiHuo.publisher", "--out", binary,
        ], check=True)
        before = sha256(binary)
        check(binary)
        subprocess.run([
            sys.executable, "-X", "utf8", ROOT / "scripts/smoke.py", "--exe", binary,
        ], check=True)
        if sha256(binary) != before:
            raise RuntimeError("Workshop changed during the tests")
        setup = folder / name
        wrap(binary, setup)
        digest = sha256(setup)
        shutil.copyfile(setup, output / name)
        if sha256(output / name) != digest:
            raise RuntimeError("Installer changed while copying")
        (output / "SHA256SUMS.txt").write_bytes(f"{digest}  {name}\n".encode("ascii"))
        print(f"PASS {name}  {setup.stat().st_size} bytes\nSHA-256 {digest}\nPayload {before}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=ROOT / "dist")
    build(parser.parse_args().out.resolve())
