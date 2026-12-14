// The only Windows entry point for the local edition. The WPF library is
// selected by a fixed, local SHA-256 record. Startup never runs a setup tool.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Windows.Forms;

[assembly: AssemblyTitle("枝火 · 启动程序")]
[assembly: AssemblyProduct("枝火")]

static class WorkspaceHost {
    static readonly string Exe=Assembly.GetExecutingAssembly().Location;
    static readonly string Home=Path.GetDirectoryName(Exe);

    static string CheckedModule(){
        string mark=Path.Combine(Home,"current.sha256");
        if((File.GetAttributes(mark)&FileAttributes.ReparsePoint)!=0||new FileInfo(mark).Length!=64)
            throw new InvalidDataException();
        string key=File.ReadAllText(mark);
        if(key.Length!=64||!Array.TrueForAll(key.ToCharArray(),Uri.IsHexDigit))throw new InvalidDataException();
        string path=Home;
        foreach(var part in new[]{"app",key,"ZhiHuo.Workshop.dll"}){
            path=Path.Combine(path,part);
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
        }
        string hash;
        using(var file=File.OpenRead(path))
        using(var sha=SHA256.Create()){
            if(file.Length<4096||file.Length>32*1024*1024)throw new InvalidDataException();
            hash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
        }
        if(hash!=key)throw new InvalidDataException();
        return path;
    }
    [STAThread]
    static int Main(string[] args){
        try{
            string module=CheckedModule();
            var app=Assembly.LoadFrom(module);
            if(app.GetName().Name!="ZhiHuo.Workshop"||!String.Equals(app.Location,module,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            var run=app.GetType("Zhihuo.WorkshopApplication",true).GetMethod("Run",BindingFlags.Public|BindingFlags.Static);
            return (int)run.Invoke(null,new object[]{args,Exe});
        }catch(Exception e){
            if(args.Length==0)MessageBox.Show("枝火无法启动。程序文件缺失或校验未通过，学习记录保留在原处。\n"+e.GetBaseException().Message,"枝火");
            return 2;
        }
    }
}
