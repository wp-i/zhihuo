using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Zhihuo;

internal static class Launcher {
#if WORKSPACE_ENTRY
    static readonly string Home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ZhiHuo-Update","current");
#else
    static readonly string Home=AppDomain.CurrentDomain.BaseDirectory;
#endif
    static readonly string Target=Path.Combine(Home,"ZhiHuo.exe");
    static readonly string Unconfirmed=Path.Combine(Home,"first-start.sha256");
    static Process Open(string argument=""){
        return Process.Start(new ProcessStartInfo(Target,argument){UseShellExecute=false,WorkingDirectory=Home});
    }
    static void RecordVersion(){
        if(File.Exists(Unconfirmed)){
            try{File.Delete(Unconfirmed);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
#if WORKSPACE_ENTRY
        return;
#else
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\ZhiHuoWorkshop",true)){
                if(key!=null && String.Equals(key.GetValue("InstallLocation") as string,Home.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
                    key.SetValue("DisplayVersion",LocalChannel.VersionOf(Target).ToString(3));
            }
        }catch(Exception){ /* Display metadata must not prevent launching the app. */ }
#endif
    }
    static bool IsOpen(){
        // The original installation and the live copy own the same application profile.
        // A second launch forwarded to the previous instance is not a failed update.
        string profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Zhihuo","Workshop");
        if(!File.Exists(Path.Combine(Home,"ZhihuoData","progress-v1.json"))){
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                string key=BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(profile.ToUpperInvariant())),0,12).Replace("-","");
                Mutex other;
                if(Mutex.TryOpenExisting(@"Local\Zhihuo_Native_"+key,out other)){
                    other.Dispose();return true;
                }
            }
        }
        foreach(var p in Process.GetProcessesByName("ZhiHuo")){
            using(p){
                try{if(String.Equals(p.MainModule.FileName,Target,StringComparison.OrdinalIgnoreCase))return true;}
                catch(InvalidOperationException){}
                catch(System.ComponentModel.Win32Exception){}
            }
        }
        return false;
    }
    static void LaunchNew(){
        string id=Guid.NewGuid().ToString("N");
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\ZhiHuoReady_"+id)){
            Process child=null;
            try{
                child=Open("--updated "+id);
                for(int i=0;i<150;i++){
                    if(ready.WaitOne(100)){RecordVersion();return;}
                    if(child.HasExited)break;
                }
                // Never terminate a slow or already active user session.
                if(!child.HasExited)return;
                if(ready.WaitOne(0)){RecordVersion();return;}
            }catch(System.ComponentModel.Win32Exception){if(child!=null)return;}
            finally{if(child!=null)child.Dispose();}
        }
        var backup=Path.Combine(Home,"ZhiHuo.previous");
        string hash=LocalChannel.Digest(File.ReadAllBytes(Target));
        File.Replace(backup,Target,null);
        try{File.WriteAllText(Path.Combine(Home,"failed-update.txt"),hash);}catch(IOException){}
        RecordVersion();
        Open();
    }
    [STAThread]
    static int Main(string[] args){
        try{
            if(args.Length==1 && args[0]=="--local-status"){
                // A release audit must never open, focus or close the user's application.
                if(LocalChannel.VersionOf(Target)<new Version(0,5,2,0))return 3;
                var probe=new ProcessStartInfo(Target,"--local-status"){
                    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Home,RedirectStandardOutput=true
                };
                using(var child=Process.Start(probe)){
                    using(var output=Console.OpenStandardOutput())child.StandardOutput.BaseStream.CopyTo(output);
                    child.WaitForExit();return child.ExitCode;
                }
            }
            bool restart=args.Length==1&&args[0]=="--restart";
            using(var gate=new Mutex(false,@"Local\ZhihuoWorkshopSetup")){
                bool held;
                try{held=gate.WaitOne(6000);}catch(AbandonedMutexException){held=true;}
                if(!held){MessageBox.Show("枝火正在更新，请稍后再打开。","枝火");return 1;}
                try{
                    if(restart)for(int i=0;i<100&&IsOpen();i++)Thread.Sleep(100);
                    bool replaced=false;
                    bool running=IsOpen();
                    if((restart||!File.Exists(Path.Combine(Home,LocalChannel.OptOut)))&&!running){
                        try{bool pending;LocalChannel.Check(Home,true,out pending);replaced=pending;}
                        catch(Exception){ /* Missing, untrusted, or locked package. Keep the installed binary. */ }
                    }
                    if(!running&&File.Exists(Unconfirmed)&&File.Exists(Path.Combine(Home,"ZhiHuo.previous"))&&
                       File.ReadAllText(Unconfirmed)==LocalChannel.Digest(File.ReadAllBytes(Target)))replaced=true;
                    if(replaced)LaunchNew();else Open();
                    return 0;
                }finally{gate.ReleaseMutex();}
            }
        }catch(Exception ex){if(args.Length==1&&args[0]=="--local-status")return 2;MessageBox.Show("无法启动枝火。\n"+ex.GetBaseException().Message,"枝火");return 1;}
    }
}
