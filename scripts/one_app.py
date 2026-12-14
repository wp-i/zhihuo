"""The one local workshop. Each release commits a tested library by atomic pointer swap."""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from release_common import BASE,ROOT,FX,sha,inspect_app,version_text,link_target,lock
from local_channel import atomic
from release_common import directory_add_error

HOME=BASE/'枝火'
ENTRY='枝火.exe'
CORE='ZhiHuo.Workshop.dll'
MANIFEST='current.sha256'
RECEIPT='local-app.json'
HOST_SOURCE=ROOT/'installer/WorkspaceHost.cs'
PUBLIC=ROOT/'installer'/'ZhiHuo.publisher'

def build_record():
    return BASE/'work'/'zhihuo-release'/'last-build.json'

def source_fingerprint():
    files=[HOST_SOURCE,ROOT/'installer/LocalChannel.cs',PUBLIC,ROOT/'vendor/NOTICES.txt']
    for directory,patterns in [('desktop',('*.cs','*.xshd','*.png','app.ico','app.manifest')),
                               ('course',('*',)),('vendor',('*.dll',))]:
        for pattern in patterns:
            files.extend(p for p in (ROOT/directory).glob(pattern) if p.is_file())
    digest=hashlib.sha256()
    # Keep v0.6.5 digest compatibility without depending on the absolute checkout path.
    def label(path):
        if path==PUBLIC:return 'work/zhihuo-release/ZhiHuo.publisher'
        return 'work/zhihuo-native/'+path.relative_to(ROOT).as_posix()
    for path in sorted(files,key=lambda p:label(p).lower()):
        digest.update(label(path).encode('utf8')+b'\0')
        digest.update(hashlib.sha256(path.read_bytes()).digest())
    return digest.hexdigest().upper()

def record_build(result,source):
    atomic(build_record(),json.dumps({'sha256':result['sha256'],'source':source,'entry':result['entry']},
                                   ensure_ascii=False,indent=2).encode('utf8'))

def safe(home):
    if not home.is_absolute() or home.drive.startswith('\\\\') or home.resolve()!=home:
        raise ValueError('The application must be in a plain local folder')
    for p in [home/'app',home/ENTRY,home/MANIFEST,home/RECEIPT,home/'manual-updates.flag']:
        if p.resolve()!=p:raise ValueError('Redirected path: '+str(p))
    if (home/'ZhihuoData').exists():raise ValueError('Unexpected portable profile')

def component(home,key):
    if not re.fullmatch('[A-F0-9]{64}',key):raise ValueError('Invalid build hash')
    p=home/'app'/key/CORE
    if p.resolve()!=p:raise ValueError('Redirected component')
    return p

def check_enabled(home):
    if (home/'manual-updates.flag').exists():raise RuntimeError('Updates paused by user')

def version():
    tag=ET.parse(ROOT/'desktop/app.manifest').getroot().find('{urn:schemas-microsoft-com:asm.v1}assemblyIdentity')
    return tuple(map(int,tag.attrib['version'].split('.')))

def probe(entry,core):
    run=subprocess.run([entry,'--local-status'],cwd=entry.parent,capture_output=True,timeout=14,check=True)
    info=json.loads(run.stdout.decode('utf-8-sig'))
    if (Path(info['binary'])!=entry or Path(info['module'])!=core or
        info['version']!=version_text(inspect_app(core)) or info['nextLaunchVersion']!=info['version'] or
        Path(info['profileDirectory'])!=Path(os.environ['LOCALAPPDATA'])/'Zhihuo'/'Workshop'):
        raise ValueError('The entry, version or user profile did not match')
    if info.get('appId','Zhihuo.Workshop')!='Zhihuo.Workshop':raise ValueError('Different application')
    return info

def legacy_entries():
    paths=(BASE/'枝火.exe',BASE/'枝火预览.exe',BASE/'ZhiHuo-Update/current/ZhiHuo.exe',BASE/'outputs/ZhiHuo.exe')
    duplicates=[str(p) for p in paths if p.exists()]
    duplicates.extend(str(p) for p in HOME.rglob('*.exe') if p!=HOME/ENTRY)
    duplicates.extend(str(p) for p in (BASE/'work'/'zhihuo-preview').glob('*/*.exe'))
    return duplicates

def desktop_completion(info,home):
    if info.get('desktopVerified'):return 'verified'
    if info.get('desktopState')!='missing':return 'unverified'
    receipt=home/'desktop-installed.txt'
    try:
        if receipt.is_file() and receipt.resolve()==receipt and receipt.stat().st_size<65536:
            saved=receipt.read_text('utf-8-sig').strip()
            if saved and Path(saved)==Path(info['desktopPath']):return 'removed-after-install'
    except (OSError,UnicodeError):pass
    return 'needs-write-access' if info.get('desktopWriteError') else 'pending'

def status(home=HOME):
    safe(home)
    meta=json.loads((home/RECEIPT).read_text('utf-8'))
    entry=home/ENTRY
    if home==HOME and Path(meta.get('entry',''))!=entry:raise ValueError('The registered application path changed')
    if sha(entry.read_bytes())!=meta['entryHash']:raise ValueError('Launcher changed')
    key=(home/MANIFEST).read_text('ascii')
    core=component(home,key)
    if sha(core.read_bytes())!=key:raise ValueError('Application hash mismatch')
    info=probe(entry,core)
    if home==HOME and info.get('appId')!='Zhihuo.Workshop':raise ValueError('Missing or changed application identity')
    result={'appId':'Zhihuo.Workshop','entry':str(entry),'version':info['version'],'nextLaunchVersion':info['nextLaunchVersion'],
            'profileDirectory':info['profileDirectory'],'completed':info.get('completed'),'drafts':info.get('drafts'),
            'lastLesson':info.get('lastLesson'),'paused':(home/'manual-updates.flag').exists(),
            'sha256':key,'hostSha256':meta['entryHash']}
    if home==HOME:
        known=info.get('desktopPath')
        desktop=Path(known) if known and Path(known).is_absolute() and Path(known).name=='枝火.lnk' else Path.home()/'Desktop/枝火.lnk'
        result['desktopPath']=str(desktop)
        result['desktopState']=info.get('desktopState')
        links={'desktop':desktop,
               'startMenu':Path(os.environ['APPDATA'])/'Microsoft/Windows/Start Menu/Programs/枝火.lnk',
               'prepared':BASE/'桌面快捷方式/枝火.lnk'}
        targets={name:link_target(p) for name,p in links.items()}
        result['shortcutTargets']=targets
        result['shortcutsOnThisApp']={k:bool(p and Path(p)==entry) for k,p in targets.items()}
        if info.get('desktopState') and info['desktopState']!='linked':
            result['shortcutsOnThisApp']['desktop']=False
        result['desktopVerified']=result['shortcutsOnThisApp']['desktop'] and info.get('desktopState')=='linked'
        result['legacyEntries']=legacy_entries()
        result['desktopWriteError']=None if result['desktopVerified'] else directory_add_error(desktop.parent)
        result['desktopSetup']=desktop_completion(result,home)
    return result

def store_core(home,data,expected):
    if sha(data)!=expected:raise ValueError('Build changed after verification')
    core=component(home,expected)
    core.parent.mkdir(parents=True,exist_ok=True)
    if not core.exists():atomic(core,data)
    if sha(core.read_bytes())!=expected:raise ValueError('Unexpected existing component or copy failure')
    return core

def initialize(home,host,core,expected,host_hash,profile):
    # One-time verified migration. Normal sync refuses to create an application.
    safe(home)
    if home.exists():raise FileExistsError(home)
    if sha(host.read_bytes())!=host_hash:raise ValueError('Changed launcher')
    if Path(probe(host,core)['profileDirectory'])!=Path(profile):raise ValueError('Unexpected learning profile')
    with tempfile.TemporaryDirectory(dir=home.parent,prefix='workshop-stage-') as tmp:
        stage=Path(tmp)/'app'
        stage.mkdir()
        store_core(stage,core.read_bytes(),expected)
        atomic(stage/MANIFEST,expected.encode('ascii'))
        atomic(stage/ENTRY,host.read_bytes())
        atomic(stage/RECEIPT,json.dumps(dict(entryHash=host_hash,sourceHash=sha(HOST_SOURCE.read_bytes()),entry=str(home/ENTRY))).encode())
        info=status(stage)
        if Path(info['profileDirectory'])!=Path(profile):raise ValueError('Profile changed')
        if stage.resolve().parent!=Path(tmp).resolve() or home.resolve()!=home or home.exists():raise ValueError('Unexpected migration destination')
        stage.rename(home)
    return status(home)

def switch(home,binary,expected,entry_hash):
    # The program and shortcuts always keep the same path. No file in use is overwritten.
    data=binary.read_bytes()
    if sha(data)!=expected:raise ValueError('Build changed since tests')
    with lock():
        before=status(home)
        check_enabled(home)
        if before['hostSha256']!=entry_hash:raise ValueError('Host changed during tests')
        current=before['sha256']
        if expected==current:return before
        old=component(home,current)
        if inspect_app(binary)<=inspect_app(old):raise ValueError('Refuse downgrade or changed build of the same version')
        target=store_core(home,data,expected)
        if inspect_app(target)!=inspect_app(binary):raise ValueError('Wrong version')
        check_enabled(home)
        atomic(home/MANIFEST,expected.encode('ascii'))
        try:
            after=status(home)
            if after['profileDirectory']!=before['profileDirectory'] or after['sha256']!=expected:
                raise ValueError('Activation or profile check failed')
        except Exception:
            atomic(home/MANIFEST,current.encode('ascii'))
            if status(home)['sha256']!=current:raise RuntimeError('Rollback failed')
            raise
        atomic(home/'previous.sha256',current.encode('ascii'))
        # Keep only the current and last good modules. Never remove a module in use,
        # a modified file, a redirected path or an unrelated file.
        for folder in (home/'app').iterdir():
            key=folder.name
            if key in (current,expected) or not re.fullmatch('[A-F0-9]{64}',key):continue
            try:
                if folder.resolve()!=folder or not folder.is_dir():continue
                stale=component(home,key)
                if stale.is_file() and sha(stale.read_bytes())==key:
                    stale.unlink()
                    if not any(folder.iterdir()):folder.rmdir()
            except OSError:pass
        return after

def run_script(name,*args):
    subprocess.run([sys.executable,'-X','utf8',ROOT/'scripts'/name,*args],check=True)

def compile_host(folder):
    # Always compile in a new empty location. Never replace the installed launcher.
    exe=folder/ENTRY
    if exe.exists() or folder.resolve()!=folder:raise ValueError('Nonempty or redirected build target')
    subprocess.run([FX/'csc.exe','/nologo','/target:winexe','/platform:x64','/codepage:65001',
                    '/optimize+','/r:System.Windows.Forms.dll','/win32icon:'+str(ROOT/'desktop/app.ico'),
                    '/win32manifest:'+str(ROOT/'desktop/app.manifest'),'/out:'+str(exe),HOST_SOURCE],check=True)
    return sha(exe.read_bytes())

def sync(clean=False):
    safe(HOME)
    if legacy_entries():raise ValueError('Conflicting local app entries detected')
    if not HOME.exists() and not clean:
        raise FileNotFoundError('Missing app. Normal sync cannot create a second installation.')
    before=status() if HOME.exists() else None
    desired=version()
    source=source_fingerprint()
    same=False
    if before:
        current=inspect_app(component(HOME,before['sha256']))
        if desired<current:raise ValueError('Source is older than this installation')
        same=desired==current
        if same:
            record=json.loads(build_record().read_text('utf8'))
            if Path(record['entry'])!=HOME/ENTRY or record['sha256']!=before['sha256']:
                raise ValueError('Last verified build differs from this installation')
            if source!=record['source']:raise ValueError('Application sources changed without a version bump')
            if not clean:return before
        check_enabled(HOME)
        meta=json.loads((HOME/RECEIPT).read_text('utf-8'))
        if sha(HOST_SOURCE.read_bytes())!=meta['sourceHash']:raise ValueError('The fixed launcher changed. Review it separately.')
    else:
        # An explicit first build may only create the project's canonical folder.
        if build_record().exists() and Path(json.loads(build_record().read_text('utf8'))['entry'])!=HOME/ENTRY:
            raise ValueError('Another application path was registered')
        previous=Path(os.environ['LOCALAPPDATA'])/'Programs/ZhiHuo'
        for old in ('ZhiHuo.exe','ZhiHuoStart.exe'):
            try:(previous/old).stat()
            except FileNotFoundError:continue
            raise ValueError('An older Windows installation is present')
    build_record().parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=BASE/'work',prefix='workshop-test-') as tmp:
        test=Path(tmp)
        if clean:
            fresh_hash=compile_host(test)
            print('Compiled launcher from source in an empty directory.',flush=True)
        else:
            shutil.copy2(HOME/ENTRY,test/ENTRY)
            if sha((test/ENTRY).read_bytes())!=before['hostSha256']:raise ValueError('Unexpected launcher')
        dll=test/CORE
        run_script('build.py','--library','--publisher',PUBLIC,'--out',dll)
        if inspect_app(dll)!=desired:raise ValueError('Manifest / assembly version mismatch')
        digest=sha(dll.read_bytes())
        core=store_core(test,dll.read_bytes(),digest)
        atomic(test/MANIFEST,digest.encode('ascii'))
        profile=Path(os.environ['LOCALAPPDATA'])/'Zhihuo'/'Workshop'
        if probe(test/ENTRY,core).get('appId')!='Zhihuo.Workshop':raise ValueError('Application ID missing')
        if clean:
            trial=test/'clean'
            fresh=initialize(trial,test/ENTRY,core,digest,fresh_hash,profile)
            if fresh['sha256']!=digest or fresh['version']!=version_text(desired):raise ValueError('Clean launch failed')
            print('PASS fresh installation and launch',fresh['version'],flush=True)
            if before:
                # Test the new component on the original fixed host too, without touching its current files.
                existing=test/'fixed'
                existing.mkdir()
                shutil.copy2(HOME/ENTRY,existing/ENTRY)
                if sha((existing/ENTRY).read_bytes())!=before['hostSha256']:raise ValueError('Launcher changed')
                fixed_core=store_core(existing,core.read_bytes(),digest)
                atomic(existing/MANIFEST,digest.encode('ascii'))
                probe(existing/ENTRY,fixed_core)
                print('PASS same build with existing launcher',flush=True)
        run_script('smoke.py','--exe',(test/'clean' if clean else test)/ENTRY,'--results',test)
        run_script('check_desktop.py','--exe',test/ENTRY)
        run_script('check_delivery.py')
        run_script('check_one_app.py')
        if source_fingerprint()!=source:raise ValueError('Application sources changed during tests')
        if legacy_entries():raise ValueError('Unexpected old launcher detected during build')
        if before:
            if same:
                result=status()
                if result['sha256']!=before['sha256']:raise ValueError('Installation changed during build')
            else:
                result=switch(HOME,core,digest,before['hostSha256'])
        else:
            with lock():
                result=initialize(HOME,test/ENTRY,core,digest,fresh_hash,profile)
        if not same:record_build(result,source)
        screenshots=next(test.glob('zhihuo-ui-*/delivery'))
        out=BASE/'outputs'
        out.mkdir(exist_ok=True)
        for name in ('studio','delivery','job','ready','launch','resume'):
            atomic(out/('zhihuo-'+name+'.png'),(screenshots/(name+'.png')).read_bytes())
        return result

class DesktopSetupIncomplete(RuntimeError):
    pass

def finish_desktop(initial,repair=False):
    """Complete unfinished first installs without ever launching the UI."""
    if initial.get('desktopVerified'):return initial
    state=initial['desktopSetup']
    if state=='removed-after-install' and not repair:return initial
    if state=='unverified':
        raise DesktopSetupIncomplete('无法确认现有图标，保留原状。'+initial['desktopPath'])
    if initial.get('desktopWriteError'):
        raise DesktopSetupIncomplete('桌面目录当前不允许创建文件，Windows 错误 '+str(initial['desktopWriteError'])+'。'+initial['desktopPath'])
    run=subprocess.run([HOME/ENTRY,'--install'],cwd=HOME,capture_output=True,timeout=18)
    result=status()
    report=json.loads(run.stdout.decode('utf-8-sig')) if run.stdout else {}
    if run.returncode or not result.get('desktopVerified') or report.get('desktopState')!='linked':
        reason=report.get('desktopState',result.get('desktopState'))
        raise DesktopSetupIncomplete('桌面图标未通过校验。'+str(reason)+' '+result['desktopPath'])
    if Path(report['binary'])!=HOME/ENTRY or Path(report['desktopPath'])!=Path(result['desktopPath']):
        raise DesktopSetupIncomplete('图标与本次安装位置不一致。')
    if any(initial[x]!=result[x] for x in ('entry','sha256','hostSha256','profileDirectory')):
        raise RuntimeError('The application changed while setting up the desktop')
    return result

def install():
    return finish_desktop(sync(clean=not HOME.exists()),repair=True)

def deliver():
    return finish_desktop(sync())
