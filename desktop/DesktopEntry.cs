using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Zhihuo {
    // A user desktop link, never a startup item. No command, script or arguments.
    internal sealed class DesktopEntry {
        [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink {}
        [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ILink {
            void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int count,IntPtr data,uint flags);
            void GetIDList(out IntPtr id);
            void SetIDList(IntPtr id);
            void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder text,int count);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int count);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
            void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder args,int count);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int cmd);
            void SetShowCmd(int cmd);
            void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int count,out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path,int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,uint reserved);
            void Resolve(IntPtr window,uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        readonly string exe,dir,receipt;
        internal readonly string Link;
        internal DesktopEntry(string executable,string desktop) {
            exe=Path.GetFullPath(executable);
            dir=Path.GetDirectoryName(exe);
            receipt=Path.Combine(dir,"desktop-installed.txt");
            if(!String.IsNullOrWhiteSpace(desktop)&&Path.IsPathRooted(desktop)&&!desktop.StartsWith(@"\\"))
                Link=Path.Combine(desktop,"枝火.lnk");
        }
        internal static DesktopEntry ForCurrentUser(string exe) {
            return new DesktopEntry(exe,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        }
        bool Matches(string path) {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
            var shell=(ILink)new ShellLink();
            try {
                ((IPersistFile)shell).Load(path,0);
                var target=new StringBuilder(32768);
                var arguments=new StringBuilder(32768);
                // Raw target only. Never search for, resolve or execute a link.
                shell.GetPath(target,target.Capacity,IntPtr.Zero,4);
                shell.GetArguments(arguments,arguments.Capacity);
                return arguments.Length==0&&String.Equals(target.ToString(),exe,StringComparison.OrdinalIgnoreCase);
            } finally {Marshal.FinalReleaseComObject(shell);}
        }
        internal string Inspect(){
            try{
                if(Link==null||!File.Exists(exe)||!Directory.Exists(Path.GetDirectoryName(Link)))return "unavailable";
                if(Directory.Exists(Link))return "conflict";
                if(!File.Exists(Link))return "missing";
                return Matches(Link)?"linked":"conflict";
            }catch(Exception){return "unreadable";}
        }
        void Create(){
            // Commit only a verified link. File.Move never replaces an existing file.
            string stage=Path.Combine(dir,".shortcut-"+Guid.NewGuid().ToString("N")+".lnk");
            try {
                var shell=(ILink)new ShellLink();
                try {
                    shell.SetPath(exe);
                    shell.SetWorkingDirectory(dir);
                    shell.SetDescription("枝火 · 前端工坊");
                    shell.SetIconLocation(exe,0);
                    shell.SetShowCmd(1);
                    ((IPersistFile)shell).Save(stage,true);
                } finally {Marshal.FinalReleaseComObject(shell);}
                if(!Matches(stage))throw new InvalidDataException();
                File.Move(stage,Link);
            } finally {if(File.Exists(stage))File.Delete(stage);}
        }
        // Start menu and desktop links in the packaged edition share the same
        // collision checks. Only the workspace edition needs a desktop receipt.
        internal string EnsureShortcut(){
            string state=Inspect();
            if(state=="missing"){
                try{Create();}
                catch(Exception){
                    state=Inspect();
                    if(state=="missing")return "denied";
                }
            }
            state=Inspect();
            return state;
        }
        internal string Install(){
            string state=EnsureShortcut();
            if(state=="linked"&&!File.Exists(receipt)){
                try{
                    using(var f=new FileStream(receipt,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    using(var w=new StreamWriter(f))w.WriteLine(Link);
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            return state;
        }
        internal string FirstLaunch(){
            // A user who later removes their icon should not get it back on every update.
            return File.Exists(receipt)?Inspect():Install();
        }
        internal static string Message(string state){
            switch(state){
                case "linked":return "桌面上的「枝火」已指向当前程序。";
                case "missing":return "桌面上还没有枝火快捷方式。";
                case "conflict":return "桌面已有同名文件或其他程序的图标，已保留原文件。";
                case "denied":return "未能在桌面创建快捷方式，请检查桌面写入权限。";
                default:return "未能验证桌面快捷方式，请检查桌面是否可用。";
            }
        }
    }
}
