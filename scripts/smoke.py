"""Exercise the packaged native UI in temporary profiles, including a process restart."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from course_text import export_text
from release_common import BASE

root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--exe", type=Path, default=BASE / "枝火" / "枝火.exe")
parser.add_argument("--results", type=Path, help="Parent directory for isolated test profiles and screenshots")
args = parser.parse_args()
binary = args.exe.resolve(strict=True)
def copy_app(target):
    shutil.copy2(binary,target/'ZhiHuo.exe')
    mark=binary.parent/'current.sha256'
    if mark.is_file():
        digest=mark.read_text('ascii')
        if len(digest)!=64 or not all(x in '0123456789ABCDEF' for x in digest):raise ValueError('bad module pointer')
        dest=target/'app'/digest
        dest.mkdir(parents=True)
        shutil.copy2(mark,target/mark.name)
        shutil.copy2(binary.parent/'app'/digest/'ZhiHuo.Workshop.dll',dest)

fx = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319"
# Even a direct test run must not leave a second runnable workshop behind.
scratch = tempfile.TemporaryDirectory(prefix="zhihuo-ui-",dir=args.results.resolve() if args.results else None)
checks = Path(scratch.name)
print("Isolated test:", checks, flush=True)
verifier = checks / "Verify.exe"
command = [str(fx/"csc.exe"), "/nologo", "/target:exe", "/platform:x64", "/codepage:65001", "/out:"+str(verifier),
           "/r:System.dll", "/r:System.Core.dll", "/r:System.Xaml.dll"]
command += ["/r:"+str(fx/"WPF"/name) for name in ("WindowsBase.dll","PresentationCore.dll","PresentationFramework.dll","UIAutomationTypes.dll")]
command += ["/r:"+str(root/"vendor/ICSharpCode.AvalonEdit.dll")]
subprocess.run(command+[str(p) for p in sorted((root/"tests").glob("*.cs"))], check=True)
for subfolder, modes in (("delivery",("delivery","delivery-restore")), ("checklist",("board","board-restore")), ("editing", ("editor",)), ("starts-first", ("full","restore")), ("stamp-first", ("reverse",)), ("old-profile", ("legacy",))):
    target=checks/subfolder
    target.mkdir()
    copy_app(target)
    shutil.copy2(verifier,target/"Verify.exe")
    if modes[0]=="board":
        data=target/"ZhihuoData"
        data.mkdir()
        (data/"progress-v1.json").write_text(json.dumps({"version":1,"curriculum":3,"selected":"stamp","lastLab":"stamp",
            "solutions":{"duration":"function forwardSpan(a,b){return b>a?b-a:0;}","pad":"function twoDigits(n){return String(n).padStart(2,'0');}"}}),encoding="utf-8")
    if modes == ("legacy",):
        duration = "function clipDuration(a,b){return b>a?b-a:0;}"
        stamp = "function formatStamp(s){const p=n=>String(n).padStart(2,'0');const h=Math.floor(s/3600);return (h?h+':':'')+p(Math.floor(s/60)%60)+':'+p(clipDuration(0,s%60));}"
        starts = "function getStarts(cs){let t=0;return cs.map(c=>{let old=t;t+=clipDuration(c.inSec,c.outSec);return old;});}"
        chapters = "function buildChapters(cs){const t=getStarts(cs);return cs.flatMap((c,i)=>clipDuration(c.inSec,c.outSec)?[formatStamp(t[i])+' '+c.title]:[]).join('\\n');}"
        previous = {"version":1,"selected":"duration","lastLab":"duration","modes":{"duration":"debug"},
                    "drafts":{"duration.write":"// other old draft\n"+duration,"duration.debug":duration},
                    "solutions":{"duration":duration,"stamp":stamp,"starts":starts,"chapters":chapters},
                    "inputs":{"duration.inSec":"35","duration.outSec":"12"},
                    "clipLists":{"starts":[{"title":"a","inSec":"4","outSec":"9"},{"title":"b","inSec":"3","outSec":"7"}]}}
        data = target/"ZhihuoData"
        data.mkdir()
        (data/"progress-v1.json").write_text(json.dumps(previous),encoding="utf-8")
    for mode in modes:
        subprocess.run([str(target/"Verify.exe"),mode],cwd=target,check=True,timeout=90)

# Reopen the same binary and profile while publishing successive text revisions.
target=checks/'course-updates'
target.mkdir()
delivery=checks/'本机课程 目录'
pack=delivery/'courses/javascript-text.json'
export_text(root/'course/course.json',pack)
original=json.loads(pack.read_text(encoding='utf-8'))
copy_app(target)
shutil.copy2(verifier,target/'Verify.exe')
(target/'course-source.txt').write_text(str(pack),encoding='utf-16')
installer=delivery/'ZhiHuo-Setup.exe'
def installer_fixture(version,product='枝火 · 前端工坊'):
    stub=checks/'InstallerVersionFixture.cs'
    stub.write_text('using System.Reflection;\n[assembly: AssemblyTitle("枝火桌面安装程序")]\n'
                    f'[assembly: AssemblyProduct("{product}")]\n[assembly: AssemblyFileVersion("{version}")]\n'
                    'class Fixture { static void Main(){} }',encoding='utf-8-sig')
    subprocess.run([str(fx/'csc.exe'),'/nologo','/target:winexe','/codepage:65001','/out:'+str(installer),str(stub)],check=True)
def publish(revision,marker,invalid=False):
    new=json.loads(json.dumps(original))
    new['revision']=revision
    new['lessons']['duration']['idea']=marker
    if invalid:new['lessons']['duration']['starter']='unauthorized field'
    staged=pack.with_suffix('.new')
    staged.write_text(json.dumps(new,ensure_ascii=False),encoding='utf-8')
    os.replace(staged,pack)
def check_text(mode):
    subprocess.run([str(target/'Verify.exe'),'text-'+mode],cwd=target,check=True,timeout=35,
                   env={**os.environ,'ZHIHUO_TEST_REVISION':str(baseline),'ZHIHUO_TEST_IDEA':original['lessons']['duration']['idea']})
identity=ET.parse(root/'desktop/app.manifest').getroot().find('{urn:schemas-microsoft-com:asm.v1}assemblyIdentity')
current_version=identity.attrib['version']
major,minor,_,_=map(int,current_version.split('.'))
installer_fixture(f'{major}.{minor+1}.0.0')
baseline=original['revision']
publish(baseline+1,'课程文字试读甲')
check_text('first')
installer_fixture(current_version)
publish(baseline+2,'课程文字试读乙')
check_text('updated')
installer_fixture('1.0.0.0','不同产品')
publish(baseline+3,'这段文字应被拒绝',invalid=True)
check_text('invalid')
publish(baseline+1,'旧内容')
check_text('older')
pack.unlink()
check_text('missing')
check_text('reset')
publish(baseline+3,'已断开的课程')
check_text('off')
assert (target/'ZhiHuo.exe').read_bytes()==binary.read_bytes()

if args.results:
    images = Path(tempfile.mkdtemp(prefix='zhihuo-ui-',dir=args.results.resolve()))
    for picture in checks.rglob('*.png'):
        dest=images/picture.relative_to(checks)
        dest.parent.mkdir(exist_ok=True,parents=True)
        shutil.copy2(picture,dest)
    print('Test screenshots:',images,flush=True)
scratch.cleanup()
