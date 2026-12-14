"""Check real Windows shell links in an isolated desktop folder."""
import argparse,shutil,subprocess,tempfile
from pathlib import Path
from one_app import ROOT,BASE,FX,ENTRY,HOME,link_target

def check(exe):
    with tempfile.TemporaryDirectory(dir=BASE/'work',prefix='desktop-test-') as tmp:
        folder=Path(tmp)
        host=folder/ENTRY
        shutil.copy2(exe,host)
        test=folder/'Check.exe'
        subprocess.run([FX/'csc.exe','/nologo','/platform:x64','/target:exe','/codepage:65001','/out:'+str(test),
                        ROOT/'desktop/DesktopEntry.cs',ROOT/'tests/installation/DesktopEntryChecks.cs'],check=True)
        subprocess.run([test],cwd=folder,check=True,timeout=20)
        shortcut=folder/'我的 桌面/枝火.lnk'
        assert Path(link_target(shortcut))==host,'Shortcut does not match the tested host'
        assert not (int.from_bytes(shortcut.read_bytes()[20:24],'little')&0x20),'Unexpected arguments'
        print('PASS independent target and no-arguments validation')

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--exe',type=Path,default=HOME/ENTRY)
    check(parser.parse_args().exe)
