"""Build the Windows x64 offline workshop with the .NET Framework compiler."""
import argparse
import os
from pathlib import Path
import subprocess


root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--out", type=Path, required=True)
mode = parser.add_mutually_exclusive_group(required=True)
mode.add_argument("--library",action="store_true",help="Build the managed desktop component for the local app")
mode.add_argument("--standalone",action="store_true",help="Build the self-contained workshop payload for Setup")
parser.add_argument("--publisher",type=Path,help="Existing public publisher for builds that do not sign or release a package")
args = parser.parse_args()
expected = 'ZhiHuo.Workshop.dll' if args.library else 'ZhiHuo.exe'
if not args.publisher or args.out.name != expected:
    parser.error("Specify --publisher and an output named " + expected)
target = args.out.resolve()
if args.standalone and target.exists():
    parser.error("The standalone payload requires a fresh destination")
target.parent.mkdir(parents=True, exist_ok=True)
fx = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319"
ui = root / "desktop"
vendor = root / "vendor"
libs = sorted(vendor.glob("*.dll"))
refs = [fx / name for name in ("System.dll", "System.Core.dll", "System.Numerics.dll", "System.Xaml.dll", "System.Xml.dll", "System.Web.Extensions.dll")]
refs += [fx / "WPF" / name for name in ("PresentationCore.dll", "PresentationFramework.dll", "WindowsBase.dll", "UIAutomationTypes.dll", "UIAutomationProvider.dll")]
refs += [vendor / name for name in ("Jint.dll","Esprima.dll","ICSharpCode.AvalonEdit.dll","System.Memory.dll")]
publisher=target.parent/"ZhiHuo.publisher"
if args.publisher:
    from cryptography.hazmat.primitives.asymmetric.rsa import RSAPublicNumbers
    encoded=args.publisher.resolve(strict=True).read_bytes()
    if len(encoded)!=384 or RSAPublicNumbers(65537,int.from_bytes(encoded,"big")).public_key().key_size!=3072:
        raise ValueError("Invalid publisher")
    publisher.write_bytes(encoded)

resources = [(p,"sdk."+p.name) for p in libs]
resources.append((publisher,"workshop.publisher"))
resources += [(root/"course"/name, "course."+name)
              for name in ("board.json", "course.json", "runner.js", "video-preview.json")]
resources += [(ui/"app.ico","app.ico"),(vendor/"NOTICES.txt","notices")]
resources += [(p,"art."+p.name) for p in ui.glob("*.png")]
resources += [(p,"style."+p.name) for p in ui.glob("*.xshd")]
cmd = [str(fx/"csc.exe"),"/nologo","/optimize+","/target:winexe","/platform:x64","/utf8output","/codepage:65001",
       "/out:"+str(target),"/win32icon:"+str(ui/"app.ico"),"/win32manifest:"+str(ui/"app.manifest")]
if args.library:
    cmd=[arg.replace("/target:winexe","/target:library") for arg in cmd if not arg.startswith("/win32manifest:") and not arg.startswith("/win32icon:")]
cmd += ["/reference:"+str(p) for p in refs]
cmd += ["/resource:"+str(p)+","+name for p,name in resources]
cmd += [str(p) for p in sorted(ui.glob("*.cs"))]
cmd.append(str(root/"installer/LocalChannel.cs"))
subprocess.run(cmd,check=True)
print(target, target.stat().st_size, "bytes")
