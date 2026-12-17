using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;

[assembly: AssemblyTitle("枝火 · 前端工坊")]
[assembly: AssemblyProduct("枝火")]
[assembly: AssemblyVersion("0.7.0.0")]
[assembly: AssemblyFileVersion("0.7.0.0")]

namespace Zhihuo {
    public static class WorkshopApplication {
        public static int Run(string[] args,string entry){
            Program.Executable=entry;
            return Program.Main(args);
        }
    }
    internal static class Program {
        internal const string Title = "枝火 · 前端工坊";
        internal static readonly Assembly Self = Assembly.GetExecutingAssembly();
        internal static byte[] Resource(string name) {
            using (Stream stream = Self.GetManifestResourceStream(name)) {
                if (stream == null) throw new FileNotFoundException(name);
                using (var bytes = new MemoryStream()) {stream.CopyTo(bytes);return bytes.ToArray();}
            }
        }
        internal static string Text(string name) {return Encoding.UTF8.GetString(Resource(name)).TrimStart('\uFEFF');}
        static readonly System.Collections.Generic.Dictionary<string,Assembly> dependencies=new System.Collections.Generic.Dictionary<string,Assembly>();
        private static Assembly Resolve(object sender, ResolveEventArgs args) {
            var name = "sdk." + new AssemblyName(args.Name).Name + ".dll";
            if(!Self.GetManifestResourceNames().Contains(name))return null;
            lock(dependencies){
                Assembly loaded;
                if(!dependencies.TryGetValue(name,out loaded))dependencies[name]=loaded=Assembly.Load(Resource(name));
                return loaded;
            }
        }
        internal static string Executable=Self.Location;
        internal static DesktopEntry Desktop;
        internal static string DesktopState;
        static bool Registered(){
            if(!Managed)return false;
            string receipt=Path.Combine(Path.GetDirectoryName(Executable),"local-app.json");
            if(!File.Exists(receipt))return false;
            try{
                var info=Json.Read<System.Collections.Generic.Dictionary<string,string>>(File.ReadAllText(receipt));
                if(info==null||!String.Equals(info["entry"],Executable,StringComparison.OrdinalIgnoreCase))return false;
                using(var input=File.OpenRead(Executable))
                using(var sha=SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")==info["entryHash"];
            }catch(Exception){return false;}
        }
        static void WriteStatus(object value){
            using(var output=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)))
                output.Write(Json.Write(value));
        }
        internal static bool Managed {get{return !String.Equals(Executable,Self.Location,StringComparison.OrdinalIgnoreCase);}}
        internal static Version ActiveVersion(){
            if(!Managed)return Self.GetName().Version;
            try{
                string home=Path.GetDirectoryName(Executable);
                string id=File.ReadAllText(Path.Combine(home,"current.sha256"));
                if(id.Length!=64||!id.All(Uri.IsHexDigit))return null;
                string path=Path.Combine(home,"app",id,"ZhiHuo.Workshop.dll");
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return null;
                using(var stream=File.OpenRead(path))
                using(var sha=SHA256.Create()){
                    if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=id)return null;
                    return AssemblyName.GetAssemblyName(path).Version;
                }
            }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(BadImageFormatException){return null;}
        }
        [STAThread]
        internal static int Main(string[] args) {
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            if (args.Contains("--evaluate")) return ScriptRunner.Child();
            try {
                var portable = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ZhihuoData");
                bool existingPortable = File.Exists(Path.Combine(portable,"progress-v1.json")) || File.Exists(Path.Combine(portable,"progress-v1.json.bak"));
                var folder = args.Contains("--portable") || (!Managed&&existingPortable) ? portable : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Zhihuo","Workshop");
                bool install=args.Length==1&&args[0]=="--install";
                bool inspecting=args.Length==1&&args[0]=="--local-status";
                if((install||inspecting||args.Length==0)&&Registered())
                    Desktop=DesktopEntry.ForCurrentUser(Executable);
                if(install){
                    DesktopState=Desktop==null?"unregistered":Desktop.Install();
                    WriteStatus(new {desktopState=DesktopState,desktopPath=Desktop==null?null:Desktop.Link,binary=Executable});
                    return DesktopState=="linked"?0:3;
                }
                if(inspecting){
                    // Non-interactive release check. Never create or save a profile, or focus a window.
                    var profile=new ProgressStore(folder).Load();
                    var next=ActiveVersion();
                    var result=new {
                        appId="Zhihuo.Workshop",
                        desktopPath=Desktop==null?null:Desktop.Link,desktopState=Desktop==null?null:Desktop.Inspect(),
                        module=Self.Location,nextLaunchVersion=next==null?null:next.ToString(3),
                        version=Self.GetName().Version.ToString(3),binary=Executable,profileDirectory=folder,
                        completed=profile.solutions.Count, drafts=profile.drafts.Count, lastLesson=profile.lastLab
                    };
                    WriteStatus(result);
                    return 0;
                }
                try {Directory.CreateDirectory(folder);} catch(UnauthorizedAccessException) {if(Managed)throw;folder=portable;Directory.CreateDirectory(folder);}
                string key;
                using(var sha=SHA256.Create()) key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(folder.ToUpperInvariant())),0,12).Replace("-","");
                bool first;
                using (var mutex = new Mutex(true,@"Local\Zhihuo_Native_"+key,out first)) {
                    if(!first) {
                        foreach(var other in Process.GetProcessesByName("ZhiHuo").Concat(Process.GetProcessesByName("枝火预览")).Concat(Process.GetProcessesByName("枝火"))){
                            using(other){
                                try{
                                    if(other.MainWindowHandle==IntPtr.Zero||other.MainWindowTitle!=Title)continue;
                                    var path=other.MainModule.FileName;
                                    if(!String.Equals(path,Executable,StringComparison.OrdinalIgnoreCase)){
                                        var running=FileVersionInfo.GetVersionInfo(path).FileVersion;
                                        MessageBox.Show("你打开的是枝火 "+Self.GetName().Version.ToString(3)+"，另一处的 "+running+" 正在使用这份学习进度。\n\n请先关闭原窗口，再打开当前入口。",Title,MessageBoxButton.OK,MessageBoxImage.Information);
                                        return 0;
                                    }
                                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(IOException){}
                            }
                        }
                        var h=FindWindow(null,Title);if(h!=IntPtr.Zero){if(IsIconic(h))ShowWindow(h,9);SetForegroundWindow(h);}return 0;}
                    try {
                        if(args.Length==0&&Desktop!=null)DesktopState=Desktop.FirstLaunch();
                        return Start(folder,args);
                    } finally {mutex.ReleaseMutex();}
                }
            } catch(Exception ex) {if(args.Contains("--local-status")||args.Contains("--install"))return 2;MessageBox.Show("枝火未能打开。\n\n"+ex.GetBaseException().Message,Title);return 1;}
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Start(string folder,string[] args) {
            // These exercises use ordinary 2D controls. Software rendering also works on remote desktops.
            RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
            var app=new Application();
            var window=new Workshop(folder);
            Guid id;
            if(args.Length==2&&args[0]=="--updated"&&Guid.TryParseExact(args[1],"N",out id)){
                string name=@"Local\ZhiHuoReady_"+id.ToString("N");
                window.ContentRendered+=(s,e)=>{
                    try{using(var signal=EventWaitHandle.OpenExisting(name))signal.Set();}
                    catch(WaitHandleCannotBeOpenedException){}catch(UnauthorizedAccessException){}
                };
            }
            return app.Run(window);
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int mode);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    }
}
