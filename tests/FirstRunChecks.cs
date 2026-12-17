using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

partial class VerifyNative {
    static void OnScreen(params string[] ids){
        win.UpdateLayout();
        var page=(FrameworkElement)win.Content;
        foreach(string id in ids){
            var item=Element(id);
            Check(item!=null&&item.ActualWidth>0&&item.ActualHeight>0,"missing "+id);
            var at=item.TranslatePoint(new Point(),page);
            Check(at.X>=0&&at.Y>=0&&at.X+item.ActualWidth<=page.ActualWidth+1&&at.Y+item.ActualHeight<=page.ActualHeight+1,
                "outside window: "+id+" "+at+" "+item.RenderSize+" in "+page.RenderSize);
        }
    }
    static async Task FirstRun(){
        stage=mode;
        if(mode=="first-home"||mode=="first-skipped"){
            Check(Element("first-code")==null&&Element("home-first-cut")!=null,"choice to leave persists");
            Check(TextOf("home-progress-chapters").StartsWith("0 / 7")&&TextOf("home-progress-board").StartsWith("0 / 5"),"no free course credits");
            Click("home-first-cut");
            if(mode=="first-home"){
                Check(TextOf("first-code")=="23 - 5"&&TextOf("first-scene").Contains("电车"),"reopen from home");
                Click("first-reset");Check(TextOf("first-code")==""&&Element("first-open")==null,"reset");
            }else Check(TextOf("first-code")=="","skipping made no edits");
            return;
        }
        if(mode=="first-skip"){
            Check(Element("first-code")!=null,"offer lesson");
            Click("nav-home");Check(Element("home-map-chapters")!=null,"skip");return;
        }
        if(mode=="first-restore"){
            Check(TextOf("first-code")=="23 -"&&TextOf("first-arrival").Contains("00:15"),"unfinished input and last good frame restored");
            Check(Element("first-open")==null,"unrun edit cannot be carried");
            Click("course-updates");Click("course-back");
            Check(TextOf("first-code")=="23 -","back from version pane");
            await Task.Delay(80);
            await TryCut("23 - 5");
            Click("first-open");Check(TextOf("clip-out-0")=="30","source time reflects the executed expression");
            Check(TextOf("result-value")=="00:00 开场\n00:18 街头漫步\n01:23 片尾","live project chapters");
            Check(TextOf("playing-clock")=="00:18 / 01:35","actual composition");
            Snap("first-studio");
            Click("first-back");Check(TextOf("first-code")=="23 - 5","code survives the round trip");
            Click("nav-home");Click("home-delivery");
            Check(TextOf("clip-out-0")=="35"&&TextOf("result-value")==chapterList,"original example unchanged");
            return;
        }
        Check(mode=="first-code","unknown first run scenario");
        Check(TextOf("first-code")==""&&TextOf("first-scene").Contains("江面")&&
            TextOf("first-clock")=="00:18"&&TextOf("first-arrival").Contains("00:23"),"unedited frame");
        Check(!Element("first-edited").IsEnabled&&Element("first-open")==null,"no demo success");
        OnScreen("first-code","first-run","first-frame","first-feedback","first-why");
        Snap("first-before");
        var watch=Stopwatch.StartNew();
        var box=(TextBox)Element("first-code");
        foreach(char key in "23 - 5"){box.SelectedText=key.ToString();box.Select(box.Text.Length,0);}
        Check(TextOf("first-code")=="23 - 5","entered expression");
        var enter=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(box),Environment.TickCount,Key.Enter);
        enter.RoutedEvent=Keyboard.PreviewKeyDownEvent;box.RaiseEvent(enter);
        Check(enter.Handled,"Enter runs code");
        await Await(()=>Element("first-open")!=null,"running the typed line");
        Console.WriteLine("Initial expression to new scene: "+watch.ElapsedMilliseconds+" ms");
        Check(TextOf("first-scene").Contains("电车")&&TextOf("first-clock")=="00:18"&&
            TextOf("first-arrival").Contains("00:18")&&TextOf("first-total").Contains("01:35"),"tram at the same second");
        Snap("first-after");
        Click("first-original");Check(TextOf("first-clock")=="00:18"&&TextOf("first-scene").Contains("江面")&&
            TextOf("first-total").Contains("01:40"),"original at the same second");
        Click("first-edited");Click("first-play");await Task.Delay(210);
        Check(TextOf("first-scene").Contains("江面"),"play from before the cut");
        await Await(()=>TextOf("first-scene").Contains("电车"),"playing through the cut");
        Click("first-play");Check(TextOf("first-clock")=="00:18","return to comparison");
        foreach(var size in new[]{new Size(1050,580),new Size(920,630),new Size(820,550),new Size(680,480)}){
            win.Width=size.Width;win.Height=size.Height;win.UpdateLayout();await Task.Delay(80);
            Snap("first-"+size.Width);
            OnScreen("first-code","first-run","first-frame","first-feedback","first-clock","first-arrival","first-open","first-why");
        }
        win.Width=Math.Min(1230,SystemParameters.WorkArea.Width);win.Height=Math.Min(810,SystemParameters.WorkArea.Height);
        win.UpdateLayout();
        foreach(string bad in new[]{"","23 - 5 = 18","2 +","23 - 30","23.5","0","1/0","23秒","/*","while(1){}"}){
            await TryCut(bad);
            Check(Element("first-open")==null&&TextOf("first-feedback").Contains("再试")&&
                TextOf("first-arrival").Contains("00:18"),"explain invalid input and preserve film "+bad);
            if(bad=="23 - 5 = 18")Snap("first-help");
        }
        await TryCut("23");
        Check(Element("first-open")==null&&TextOf("first-scene").Contains("江面"),"unchanged cut not a success");
        await TryCut("２３－５");
        Check(TextOf("first-arrival").Contains("00:18"),"Chinese keyboard");
        await TryCut("(11+4)*1");
        Check(TextOf("first-arrival").Contains("00:15")&&TextOf("first-total").Contains("01:32"),"new JS expression affects real times");
        Set("first-code","22-5");Click("first-run");Set("first-code","23 -");
        await Task.Delay(500);
        Check(TextOf("first-arrival").Contains("00:15")&&Element("first-open")==null,"late result ignored");
    }
    static async Task TryCut(string code){
        Set("first-code",code);Click("first-run");
        await Await(()=>Element("first-run").IsEnabled,"evaluate opening "+code);
    }
}
