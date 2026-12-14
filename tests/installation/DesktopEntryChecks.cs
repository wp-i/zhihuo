using System;
using System.IO;
using System.Linq;
using System.Reflection;
namespace Zhihuo {
    internal static class DesktopEntryChecks {
        static void Check(bool ok,string label){if(!ok)throw new InvalidOperationException(label);}
        [STAThread] static void Main(){
            string home=Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string app=Path.Combine(home,"枝火.exe");
            string desktop=Path.Combine(home,"我的 桌面");
            Directory.CreateDirectory(desktop);
            string mark=Path.Combine(home,"desktop-installed.txt");
            var d=new DesktopEntry(app,desktop);
            Check(d.Inspect()=="missing"&&!File.Exists(mark),"read-only probe");
            Check(d.FirstLaunch()=="linked"&&File.Exists(mark)&&File.Exists(d.Link),"fresh desktop link");
            byte[] bytes=File.ReadAllBytes(d.Link);
            var stamp=File.GetLastWriteTimeUtc(d.Link);
            Check(d.Install()=="linked"&&d.FirstLaunch()=="linked","idempotent install");
            Check(stamp==File.GetLastWriteTimeUtc(d.Link)&&bytes.SequenceEqual(File.ReadAllBytes(d.Link)),"link unchanged");
            var other=new DesktopEntry(Assembly.GetExecutingAssembly().Location,desktop);
            Check(other.Install()=="conflict"&&bytes.SequenceEqual(File.ReadAllBytes(d.Link)),"foreign target must not change");
            File.Delete(d.Link);
            Check(d.FirstLaunch()=="missing"&&!File.Exists(d.Link),"respect intentionally removed icon");
            Check(d.Install()=="linked"&&d.Inspect()=="linked","explicit repair");
            File.Delete(d.Link);
            File.WriteAllText(d.Link,"protected");
            Check(d.Install()!="linked"&&File.ReadAllText(d.Link)=="protected","unknown file preserved");
            Check(new DesktopEntry(app,"").Install()=="unavailable","invalid desktop");
            File.Delete(d.Link);
            Check(d.Install()=="linked"&&Directory.GetFiles(desktop).Length==1,"single final shortcut");
            Check(Directory.GetFiles(home,"*.lnk").Length==0,"no temporary links");
            Console.WriteLine("PASS Windows desktop link, readback, stable update, repair, removal and conflict");
        }
    }
}
