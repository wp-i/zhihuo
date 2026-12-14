// Workspace preview only. Its target is one tested build pinned at compile time.
// No package discovery, path arguments, installer, background watcher or shell.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;

[assembly: AssemblyTitle("枝火 · 本机预览入口")]
[assembly: AssemblyProduct("枝火预览")]
[assembly: AssemblyVersion("BUILD_VERSION")]
[assembly: AssemblyFileVersion("BUILD_VERSION")]

static class PreviewEntry {
    const string Digest="BUILD_DIGEST";
    [STAThread]
    static int Main(string[] args){
        bool probe=args.Length==1&&args[0]=="--local-status";
        if(args.Length!=0&&!probe)return 2;
        try{
            string folder=AppDomain.CurrentDomain.BaseDirectory;
            foreach(var part in new[]{"work","zhihuo-preview",Digest}){
                folder=Path.Combine(folder,part);
                if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            }
            string app=Path.Combine(folder,"枝火预览.exe");
            if((File.GetAttributes(app)&FileAttributes.ReparsePoint)!=0||Directory.Exists(Path.Combine(folder,"ZhihuoData")))
                throw new InvalidDataException();
            var start=new ProcessStartInfo(app,probe?"--local-status":""){
                UseShellExecute=false,WorkingDirectory=folder,RedirectStandardOutput=probe,CreateNoWindow=probe
            };
            // Hold the same binary open with no writers from verification through launch.
            using(var input=new FileStream(app,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var sha=SHA256.Create()){
                if(input.Length<4096||input.Length>32*1024*1024||
                    BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")!=Digest)
                    throw new InvalidDataException();
                using(var child=Process.Start(start)){
                    if(child==null)return 1;
                    if(!probe)return 0;
                    using(var stdout=Console.OpenStandardOutput())child.StandardOutput.BaseStream.CopyTo(stdout);
                    child.WaitForExit();
                    return child.ExitCode;
                }
            }
        }catch(Exception){
            if(!probe)MessageBox.Show("本机预览文件缺失、被移动或校验未通过。请保留入口旁的 work 文件夹。学习记录未改动。","枝火预览");
            return 1;
        }
    }
}
