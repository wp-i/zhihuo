"""Exercise a real in-use fixed Windows host without changing the user's app or profile."""
from pathlib import Path
import json,subprocess,tempfile,time
from one_app import BASE,HOME,ROOT,ENTRY,CORE,FX,MANIFEST,RECEIPT,sha,atomic,switch,status,store_core

def main():
    with tempfile.TemporaryDirectory(dir=BASE/'work') as tmp:
        root=Path(tmp)
        home=root/'单一应用'
        home.mkdir()
        entry=home/ENTRY
        if (HOME/ENTRY).exists():atomic(entry,(HOME/ENTRY).read_bytes())
        else:
            subprocess.run([FX/'csc.exe','/nologo','/target:winexe','/codepage:65001','/platform:x64','/r:System.Windows.Forms.dll',
                            '/out:'+str(entry),ROOT/'installer/WorkspaceHost.cs'],check=True)
        host=sha(entry.read_bytes())
        atomic(home/RECEIPT,json.dumps({'entryHash':host}).encode())
        def build(v,fail=False):
            directory=root/str(v)
            directory.mkdir()
            src=directory/'test.cs'
            src.write_text(r'''using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;
[assembly: AssemblyProduct("枝火")]
[assembly: AssemblyTitle("枝火 · 前端工坊")]
[assembly: AssemblyFileVersion("0.6.VER.0")]
namespace Zhihuo {
    public static class WorkshopApplication {
        public static int Run(string[] args,string entry){
            if(args.Length==1&&args[0]=="--local-status"){
                if(FAIL==1)return 3;
                using(var output=new StreamWriter(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(false)))
                output.Write(new JavaScriptSerializer().Serialize(new {
                    binary=entry,module=Assembly.GetExecutingAssembly().Location,version="0.6.VER",nextLaunchVersion="0.6.VER",
                    profileDirectory=Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA"),"Zhihuo","Workshop")}));
                return 0;
            }
            File.WriteAllText("opened-VER.txt",entry);
            for(int i=0;i<700&&File.Exists("hold");i++)Thread.Sleep(50);
            return 0;
        }
    }
}'''.replace('VER',str(v)).replace('FAIL','1' if fail else '0'),encoding='utf-8-sig')
            path=directory/CORE
            subprocess.run([FX/'csc.exe','/nologo','/nowarn:0162','/target:library','/codepage:65001','/platform:x64','/r:System.Web.Extensions.dll','/out:'+str(path),src],check=True)
            return path,sha(path.read_bytes())
        first,a=build(1)
        second,b=build(2)
        bad,c=build(3,True)
        store_core(home,first.read_bytes(),a)
        atomic(home/MANIFEST,a.encode())
        assert status(home)['version']=='0.6.1'
        hold=home/'hold'
        hold.touch()
        proc=subprocess.Popen([entry],cwd=home)
        try:
            for _ in range(100):
                if (home/'opened-1.txt').exists():break
                time.sleep(.05)
            assert (home/'opened-1.txt').read_text()==str(entry)
            pause=home/'manual-updates.flag'
            pause.touch()
            try:switch(home,second,b,host)
            except RuntimeError:pass
            else:raise AssertionError('Pause ignored')
            assert status(home)['paused'] and status(home)['sha256']==a
            pause.unlink()
            result=switch(home,second,b,host)
            assert result['version']=='0.6.2' and result['entry']==str(entry)
            assert proc.poll() is None and sha(entry.read_bytes())==host
        finally:
            hold.unlink(missing_ok=True)
            proc.wait(timeout=10)
        subprocess.run([entry],cwd=home,timeout=8,check=True)
        assert (home/'opened-2.txt').read_text()==str(entry)
        for f,k in ((first,a),(second,'0'*64),(bad,c)):
            try:switch(home,f,k,host)
            except (ValueError,subprocess.CalledProcessError):pass
            else:raise AssertionError('Unexpected acceptance')
            assert status(home)['sha256']==b
        assert list(home.rglob('*.exe'))==[entry] and sha(entry.read_bytes())==host
        print('PASS one EXE, in-use upgrade, stable path and hash, next launch, pause, downgrade / tamper rejection, failed probe rollback')
if __name__=='__main__':main()
