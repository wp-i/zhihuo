// Black-box check on a disposable Windows account. No application test flags,
// no pre-seeded profile, and no input sent to the foreground desktop.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Automation;

internal static class FirstUse {
    static readonly Stopwatch Clock=new Stopwatch();
    static void Require(bool pass,string message){
        if(!pass)throw new InvalidOperationException(message);
    }
    static void Mark(string step){
        Console.WriteLine("First use +{0} ms: {1}",Clock.ElapsedMilliseconds,step);
    }
    static AutomationElement WaitFor(Func<AutomationElement> probe,string description){
        long start=Clock.ElapsedMilliseconds;
        while(Clock.ElapsedMilliseconds-start<40000){
            try{
                var result=probe();
                if(result!=null)return result;
            }catch(ElementNotAvailableException){}
            Thread.Sleep(100);
        }
        throw new TimeoutException(description);
    }
    static AutomationElement WindowFor(Process process,bool setup=false){
        // On IME-enabled desktops the process's first top-level window can
        // be a transient input indicator. Only use the named app or NSIS dialog.
        return AutomationElement.RootElement.FindFirst(TreeScope.Children,new AndCondition(
            new PropertyCondition(AutomationElement.ProcessIdProperty,process.Id),
            setup?new PropertyCondition(AutomationElement.ClassNameProperty,"#32770"):
                  new PropertyCondition(AutomationElement.NameProperty,"枝火 · 前端工坊")));
    }
    static AutomationElement Find(AutomationElement root,string id){
        return root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,id));
    }
    static AutomationElement Named(AutomationElement root,string name){
        return root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name));
    }
    static AutomationElement Ready(AutomationElement root,string id){
        var item=WaitFor(()=>Find(root,id),id);
        Require(item.Current.IsEnabled&&!item.Current.IsOffscreen,"Not available on screen: "+id);
        return item;
    }
    static void Click(AutomationElement item){
        ((InvokePattern)item.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }
    static void Text(AutomationElement root,string id,string part){
        WaitFor(()=>{
            var item=Find(root,id);
            return item!=null&&item.Current.Name.Contains(part)?item:null;
        },id+" expected "+part);
    }

    static void Exercise(AutomationElement app){
        var input=Ready(app,"first-code");
        var value=(ValuePattern)input.GetCurrentPattern(ValuePattern.Pattern);
        Require(value.Current.Value=="","Expected an empty first line");
        Text(app,"first-clock","00:18");Text(app,"first-scene","江面");
        Text(app,"first-arrival","00:23");Text(app,"first-total","01:40");
        Mark("new profile, empty input, river at 00:18");
        value.SetValue("23 - 5");
        Require(value.Current.Value=="23 - 5","Input not accepted");
        Click(Ready(app,"first-run"));
        Text(app,"first-scene","电车");Text(app,"first-clock","00:18");
        Text(app,"first-arrival","00:18");Text(app,"first-total","01:35");
        Ready(app,"first-clock");
        Mark("tram at 00:18, duration 01:35");
        Require(Clock.Elapsed.TotalSeconds<300,"First code-to-film budget exceeded");
        Click(Ready(app,"first-original"));Text(app,"first-scene","江面");
        Text(app,"first-feedback","原片");Text(app,"first-why","我的版本");
        Click(Ready(app,"first-edited"));Text(app,"first-scene","电车");
        Text(app,"first-why","原片");
        value.SetValue("23 - 8");Click(Ready(app,"first-run"));
        Text(app,"first-arrival","00:15");Text(app,"first-total","01:32");
        Text(app,"first-why","剪辑单");Text(app,"first-why","00:15");
        Click(Ready(app,"first-open"));
        Text(app,"playing-clock","00:15 / 01:32");
        Mark("second change reached the real chapter editor");
        ((WindowPattern)app.GetCurrentPattern(WindowPattern.Pattern)).Close();
    }

    [MTAThread] static int Main(string[] args){
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        try{InstallAndRun(args);return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static void InstallAndRun(string[] args){
        Require(args.Length==1&&Environment.GetEnvironmentVariable("ZHIHUO_DISPOSABLE_USER")=="1",
            "Run via check_installer.py on a disposable Windows account only");
        string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","ZhiHuo");
        string path=Path.Combine(home,"ZhiHuo.exe");
        Require(!Directory.Exists(home),"Workshop already installed");
        Clock.Start();
        using(var setup=Process.Start(new ProcessStartInfo(args[0]){UseShellExecute=false})){
            var dialog=WaitFor(()=>WindowFor(setup,true),"Setup did not open");
            var open=WaitFor(()=>Named(dialog,"安装完成后打开枝火"),"Setup launch checkbox");
            var toggle=(TogglePattern)open.GetCurrentPattern(TogglePattern.Pattern);
            Require(toggle.Current.ToggleState==ToggleState.On,"Launch must be checked by default");
            var button=Ready(dialog,"1");
            Require(button.Current.Name.Contains("安装")||button.Current.Name.Contains("Install"),
                "Unexpected primary button: "+button.Current.Name);
            Mark("install screen, default launch checked");
            Click(button);
            Require(setup.WaitForExit(45000)&&setup.ExitCode==0,"Setup failed");
        }
        Mark("installer finished");
        var window=WaitFor(()=>{
            foreach(var p in Process.GetProcessesByName("ZhiHuo")){
                using(p){
                    var candidate=WindowFor(p);
                    if(candidate!=null&&!p.HasExited&&String.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase))
                        return candidate;
                }
            }
            return null;
        },"Setup did not launch the workshop");
        using(var process=Process.GetProcessById(window.Current.ProcessId)){
            // Setup is the parent. Retain our own handle while the child is
            // alive so Windows can still return its exit code after Close().
            Require(process.Handle!=IntPtr.Zero,"Could not track the workshop process");
            Exercise(window);
            Require(process.WaitForExit(15000)&&process.ExitCode==0,"Workshop did not close normally");
        }
        Console.WriteLine("PASS interactive Setup, automatic launch, first code, comparison and second edit");
    }
}
