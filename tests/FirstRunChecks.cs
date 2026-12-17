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
        if(mode=="first-compare"){
            await TryCut("23 - 5");
            Check(TextOf("first-why").Contains("原片"),"compare after first success");
            Click("first-original");
            Check(TextOf("first-feedback").Contains("原片")&&TextOf("first-why").Contains("我的版本")
                &&!TextOf("first-why").Contains("点「原片」"),"offer the other version after switching");
            Check(((Button)Element("first-open")).Content.ToString().Contains("18"),"identify which edit is carried");
            Snap("first-compare");
            Click("first-edited");
            Check(TextOf("first-feedback").Contains("提前了 5 秒"),"edited feedback restored");
            await TryCut("２３－８＝１５");
            var box=(TextBox)Element("first-code");
            Check(box.SelectedText=="＝１５"&&TextOf("first-why").Contains("退格")&&
                TextOf("first-example").Contains("23-8"),"only select the answer, preserve the learner's expression");
            Snap("first-retry");
            Click("first-original");Click("first-edited");
            Check(TextOf("first-feedback").Contains("再试")&&Element("first-open")==null,"comparison preserves error");
            box.SelectedText="";
            Check(box.Text=="２３－８","one backspace keeps the learner's own expression");
            await TryCut(box.Text);
            Check(TextOf("first-why").Contains("剪辑单")&&TextOf("first-why").Contains("00:15")&&
                TextOf("first-feedback").Contains("提前了 8 秒"),"advance after second edit");
            Snap("first-alternate");
            Click("first-original");
            Check(TextOf("first-clock")=="00:15"&&TextOf("first-scene").Contains("江面"),"original at the second comparison");
            Click("first-open");
            Check(TextOf("playing-clock")=="00:15 / 01:32"&&TextOf("result-value").Contains("00:15 街头漫步"),"send own edit from original comparison");
            Snap("first-alternate-studio");
            Click("first-back");Set("first-code","23 -");
            Check(Element("first-open")==null,"unfinished draft can't be handed off");
            return;
        }
        if(mode=="first-continue"){
            var box=Element("first-code") as TextBox;
            Check(box!=null&&box.Text=="23 -"&&box.SelectionLength==0&&box.CaretIndex==box.Text.Length,
                "resume editing at the end of the unfinished line");
            Check(TextOf("first-why").Contains("数字")&&TextOf("first-arrival").Contains("00:15"),"explain how to finish, keep previous result");
            Snap("first-continue");
            box.SelectedText="6";
            Check(box.Text=="23 -6","new digit appends to the restored draft");
            await TryCut(box.Text);
            Check(TextOf("first-arrival").Contains("00:17"),"continued draft affects the film");
            Click("nav-home");return;
        }
        if(mode=="first-home-again"){
            Check(Element("home-first-cut")!=null&&Element("first-code")==null,"explicitly leaving stays on home");
            Click("home-first-cut");Check(TextOf("first-code")=="23 -6","reopen last applied line");
            return;
        }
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
        var blank=(TextBox)Element("first-code");
        foreach(char key in "23 - 5"){blank.SelectedText=key.ToString();blank.Select(blank.Text.Length,0);}
        Check(TextOf("first-code")=="23 - 5","entered expression");
        var enter=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(blank),Environment.TickCount,Key.Enter);
        enter.RoutedEvent=Keyboard.PreviewKeyDownEvent;blank.RaiseEvent(enter);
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
        Click("first-original");
        OnScreen("first-open","first-run","first-original","first-edited","first-why");
        Snap("first-small-compare");
        Click("first-edited");
        await TryCut("23 - 8 = 15");
        await Task.Delay(100);
        OnScreen("first-code","first-run","first-example","first-feedback","first-why");
        Check(blank.SelectedText==" = 15"&&TextOf("first-example").Contains("23 - 8"),"select only the suffix including its space");
        Check(blank.ExtentWidth<=blank.ViewportWidth+1,"full equation fits narrow screen");
        Snap("first-small-error");
        await TryCut("２３－８＝１５");await Task.Delay(100);
        Check(blank.SelectedText=="＝１５"&&blank.ExtentWidth<=blank.ViewportWidth+1,"full-width equation fits narrow screen");
        Snap("first-small-ime");
        win.Width=Math.Min(1230,SystemParameters.WorkArea.Width);win.Height=Math.Min(810,SystemParameters.WorkArea.Height);
        win.UpdateLayout();
        foreach(string bad in new[]{"","23 - 5 = 18","2 +","23 - 30","23.5","0","1/0","23秒","/*","while(1){}"}){
            await TryCut(bad);
            Check(Element("first-open")==null&&TextOf("first-feedback").Contains("再试")&&
                TextOf("first-arrival").Contains("00:18"),"explain invalid input and preserve film "+bad);
            if(bad=="23 - 5 = 18"){await Task.Delay(100);Snap("first-help");}
        }
        await TryCut("23");
        Check(Element("first-open")==null&&TextOf("first-scene").Contains("江面"),"unchanged cut not a success");
        await TryCut("23 -");
        Check(blank.SelectionLength==0&&blank.CaretIndex==4,"unfinished line stays editable after Enter");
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
