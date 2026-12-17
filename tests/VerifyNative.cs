using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class VerifyNative {
    static Window win;
    static string folder,mode,stage;
    static int result=1;
    const string dur="function forwardSpan(start,end){return end>start?end-start:0;}";
    const string title="function readTitle(item){return item.title;}";
    const string line="function formatLine(label,item){return label+' '+readTitle(item);}";
    const string pad="function twoDigits(value){return String(value).padStart(2,'0');}";
    const string stamp="function formatStamp(s){const h=Math.floor(s/3600);return (h?h+':':'')+twoDigits(Math.floor(s/60)%60)+':'+twoDigits(s%60);}";
    const string starts="function rangeOffsets(ranges){let sum=0;return ranges.map(([a,b])=>{const before=sum;sum+=forwardSpan(a,b);return before;});}";
    const string chapters="function buildChapters(clips){const t=rangeOffsets(clips.map(c=>[c.inSec,c.outSec]));return clips.flatMap((c,i)=>forwardSpan(c.inSec,c.outSec)?[formatLine(formatStamp(t[i]),c)]:[]).join('\\n');}";
    const string chapterList="00:00 开场\n00:23 街头漫步\n01:28 片尾";
    [STAThread] static int Main(string[] args) {
        folder=AppDomain.CurrentDomain.BaseDirectory;mode=args.Length>0?args[0]:"full";
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
        timer.Tick+=async(s,e)=>{
            if(Application.Current==null||Application.Current.MainWindow==null||!Application.Current.MainWindow.IsLoaded)return;
            timer.Stop();win=Application.Current.MainWindow;
            try {
                win.Width=Math.Min(1230,SystemParameters.WorkArea.Width);win.Height=Math.Min(810,SystemParameters.WorkArea.Height);win.UpdateLayout();
                if(mode.StartsWith("first-")){
                    await FirstRun();
                    result=0;Console.WriteLine("PASS "+mode);return;
                }
                if(mode=="legacy"||mode=="board"||mode.EndsWith("restore"))
                    Check(Element("first-code")==null,"existing profiles open the project home");
                if(Element("first-code")!=null)Click("nav-home");
                Check(Element("home-map-chapters")!=null&&Element("home-start-board")!=null,"project home");
                if(mode.StartsWith("delivery"))await Delivery();
                else if(mode.StartsWith("board"))await Board();
                else {
                Click("home-map-chapters");
                if(mode=="editor")await Edit();
                else if(mode.StartsWith("text-"))await CourseUpdate();else if(mode=="restore")await Restore();else if(mode=="legacy")await Legacy();else await Full();
                }
                result=0;Console.WriteLine("PASS "+mode);
            } catch(Exception ex){Console.WriteLine("FAIL "+stage+" "+ex);result=1;}
            finally{win.Close();}
        };timer.Start();
        // Only the explicit installer lifecycle test in a disposable account
        // may exercise the installed EXE with the default Windows profile.
        bool installed=args.Length==2&&args[1]=="--installed";
        if(installed&&(!mode.StartsWith("delivery")||Environment.GetEnvironmentVariable("ZHIHUO_DISPOSABLE_USER")!="1"))
            throw new InvalidOperationException("Expected the isolated installer test");
        var dir=installed?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","ZhiHuo"):folder;
        var assembly=Assembly.LoadFile(Path.Combine(dir,"ZhiHuo.exe"));
        bool normal=installed||(mode=="restore"&&!File.Exists(Path.Combine(folder,"current.sha256")));
        assembly.EntryPoint.Invoke(null,new object[]{normal?new string[0]:new[]{"--portable"}});
        return result;
    }
    static IEnumerable<DependencyObject> Tree(DependencyObject root){
        yield return root;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var child in Tree(VisualTreeHelper.GetChild(root,i)))yield return child;
    }
    static FrameworkElement Element(string id){
        win.UpdateLayout();return Tree(win).OfType<FrameworkElement>().FirstOrDefault(e=>AutomationProperties.GetAutomationId(e)==id && e.IsVisible);
    }
    static void Click(string id){var b=Element(id) as Button;Check(b!=null&&b.IsEnabled,"unavailable button "+id);b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));win.UpdateLayout();}
    static string TextOf(string id) {var e=Element(id);return e==null?null:(string)e.GetType().GetProperty("Text").GetValue(e,null);}
    static void Set(string id,string value){var e=Element(id);Check(e!=null,"missing field "+id);e.GetType().GetProperty("Text").SetValue(e,value,null);}
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static async Task Await(Func<bool> condition,string what){var t=Stopwatch.StartNew();while(!condition()){if(t.Elapsed.TotalSeconds>11)throw new Exception("Timed out: "+what+" | "+TextOf("result-value")+" | "+TextOf("test-summary"));await Task.Delay(65);}}
    static void Open(string id){Click("node-"+id);Click("open-"+id);}
    static async Task BoardReady(){
        await Await(()=>Element("board-add")!=null&&Element("board-add").IsEnabled,"board settled");
    }
    static async Task Delivery(){
        stage=mode;
        const string revised="00:00 开场\n00:18 街头漫步\n01:23 片尾";
        if(mode=="delivery-restore"){
            Click("home-delivery");
            Check(TextOf("review-text")==revised&&TextOf("review-count").Contains("4 / 4"),"handoff persisted");
            Check(TextOf("publish-title")=="沿江末班车"&&TextOf("publish-credit")=="练习组","metadata restored");
            Click("handoff-back");Check(TextOf("clip-out-0")=="30","trim restored");
            Set("clip-out-0","26");Click("handoff");
            Check(TextOf("review-count").Contains("1 / 4")&&TextOf("task-title-4")=="补上封面署名","changed cut invalidates chapters only");
            Check(!Element("copy-release").IsEnabled,"old checkmarks cannot release a new edit");
            return;
        }
        Snap("launch");Click("home-delivery");
        Check(TextOf("playing-title").Contains("街头漫步"),"opens on second clip");
        Click("trim-preview");
        Check(TextOf("result-value")==revised&&TextOf("chapter-deltas").Contains("00:23  →  00:18"),"diff");
        Click("jump-old");Check(TextOf("playing-clock").StartsWith("00:23"),"old timestamp");
        Click("jump-new");Check(TextOf("playing-clock").StartsWith("00:18"),"new timestamp");
        Click("chapter-0");Click("play-video");await Task.Delay(1250);Click("play-video");
        var seek=(Slider)Element("seek-video");Check(seek.Value>0,"clock moved");
        seek.Value=83;Check(TextOf("playing-title").Contains("片尾"),"scrub to last frame");
        Click("chapter-1");Check(TextOf("playing-clock").StartsWith("00:18"),"jump to street");Snap("studio");
        Click("learn-duration");
        Check(TextOf("field-outSec")=="30"&&TextOf("expected-value")=="18","real clip becomes exercise");
        Set("source",dur);Click("job-trial");await Await(()=>TextOf("result-value")=="18","exercise from real cut");Snap("job");
        Click("verify");await Await(()=>Element("passed")!=null,"job check");
        Check(TextOf("passed").Contains("7 / 7"),"includes current cut");
        Click("try-video");await Await(()=>TextOf("result-value")==revised,"draft works in preserved cut");
        Check(Element("handoff")!=null,"accepted draft can be delivered");
        Click("return-job");
        Click("learn-starts");Check(TextOf("field-ranges")=="[[12,30],[4,69],[7,19]]","offsets receive current cut");
        Set("source",starts);Click("job-trial");await Await(()=>TextOf("result-value")=="[0,18,83]","array output");
        Click("try-video");await Await(()=>TextOf("result-value")==revised,"draft reassembles actual chapter list");Click("return-job");
        Click("learn-title");Check(TextOf("field-item").Contains("街头漫步"),"title reads selected item");Set("source",title);
        Click("try-video");await Await(()=>TextOf("result-value")==revised,"title draft uses current cut");Click("return-job");Click("handoff");
        Check(TextOf("task-title-2").Contains("00:18")&&TextOf("review-text")==revised,"carried chapters to QA");
        Click("review-code");Check(TextOf("task-title-2").Contains("00:18"),"uses copy of sent list");
        Set("source","function cleanTitle(raw){return raw.trim();}");Click("run");await BoardReady();
        Check(TextOf("task-title-4")=="补上封面署名","real data in lab");
        Click("back-review");Check(Element("task-4")==null,"lab does not mutate review");
        Click("inspect-2");Check(TextOf("review-frame").Contains("街头漫步"),"see the selected chapter");
        Set("board-entry","  补上封面署名  ");Click("board-add");await BoardReady();
        Set("publish-title","沿江末班车");Set("publish-credit","练习组");
        Click("task-1");await BoardReady();Snap("delivery");
        win.Width=760;win.UpdateLayout();Snap("delivery-narrow");win.Width=Math.Min(1230,SystemParameters.WorkArea.Width);win.UpdateLayout();
        Click("board-done");await BoardReady();Check(!Element("copy-release").IsEnabled&&Element("task-2")==null,"filter cannot discharge hidden work");
        Click("board-open");await BoardReady();
        foreach(var i in new[]{2,3,4}){Click("task-"+i);await BoardReady();}
        Check(Element("copy-release").IsEnabled,"all done");
        Click("board-undo");Check(!Element("copy-release").IsEnabled,"undo disables publishing");
        Click("task-4");await BoardReady();Click("board-all");await BoardReady();
        string copied=null;win.GetType().GetField("WriteClipboard",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(win,new Action<string>(s=>copied=s));
        Set("publish-title","   ");Check(!Element("copy-release").IsEnabled,"missing title");
        Set("publish-title","沿江末班车");Click("copy-release");Check(copied=="沿江末班车\n\n"+revised+"\n\n封面  练习组","publish text");Snap("ready");
        Click("nav-home");Snap("resume");Check(TextOf("home-progress-board").Contains("0 / 5")&&TextOf("home-progress-chapters").Contains("1 / 7"),"no free unlocks");
    }
    static async Task Board(){
        stage=mode;
        const string clean="function cleanTitle(raw){return raw.trim();}";
        const string add="function addTask(tasks,text,id){let title = cleanTitle(text);return title ? [...tasks,{title,id,done:false}] : tasks;}";
        const string toggle="function toggleTask(tasks,id){return tasks.map(t => t.id===id ? {id:t.id,title:t.title,done:!t.done} : t);}";
        const string filter="function visibleTasks(tasks,filter){return tasks.filter(t=>filter==='all' || (filter==='open' ? !t.done : t.done));}";
        const string complete="function updateBoard(tasks, filter, event){\n  if(event.type==='add') tasks=addTask(tasks,event.text,event.id);\n  if(event.type==='toggle') tasks=toggleTask(tasks,event.id);\n  if(event.type==='filter') filter=event.value;\n  return {filter,tasks};\n}";
        if(mode=="board-restore"){
            Check(TextOf("home-progress-board").Contains("5 / 5")&&TextOf("home-progress-chapters").Contains("2 / 7"),"separate progress on restart");
            Snap("home-restored");Click("home-start-board");await BoardReady();
            Check(TextOf("task-title-1")=="准备素材"&&Element("task-2")==null,"personal tasks restored with filter");
            Click("board-all");await BoardReady();Check(TextOf("task-title-2")=="剪片","personal tasks intact");
            Snap("my-list");Click("nav-home");Click("home-start-chapters");Check(TextOf("source").Contains("formatStamp"),"resume previous video lab");
            Click("nav-home");Click("home-map-board");Open("toggle");Check(TextOf("source")==toggle,"accepted code and drafts are distinct");
            return;
        }
        Snap("home");Click("course-updates");Click("course-back");Check(Element("home-start-board")!=null,"back to home");
        win.Width=760;win.UpdateLayout();Snap("home-narrow");win.Width=Math.Min(1230,SystemParameters.WorkArea.Width);
        Click("home-try-board");Set("board-entry","不应保存");Click("board-add");await BoardReady();
        Check(TextOf("task-title-3")=="不应保存","interactive sample");
        Click("nav-map");Click("node-board");Check(Element("open-board")==null,"capstone locked");Snap("board-map");
        Click("nav-home");Click("home-start-board");Check(TextOf("source").Contains("cleanTitle")&&Element("task-3")==null,"clean sample");Snap("board-initial");
        Click("concept");Click("hint");Click("hint-more");Click("hint");
        Set("source","function cleanTitle(x){return x;}");Click("run");await BoardReady();
        Check(TextOf("task-title-3")=="  补上封面署名  "&&TextOf("test-summary").Contains("清理")&&TextOf("board-note").Contains("补上封面署名")&&!TextOf("board-note").Contains("复核章节跳转"),"wrong return is visible in widget");
        Snap("board-error");Click("restore-code");Check(!TextOf("source").Contains("return x"),"restore starter");
        Set("source","function cleanTitle(x){");Click("verify");await BoardReady();Check(Element("test-summary")!=null&&Element("passed")==null,"syntax error");
        Set("source","function cleanTitle(raw){while(true){}}");Click("run");Set("source",clean);
        Check(Element("run").IsEnabled,"stale run invalidated");
        EditorChecks.Bind(Element("source"));EditorChecks.RunShortcut(false);await BoardReady();Check(TextOf("task-title-3")=="补上封面署名","student code applied");
        Set("board-entry","  走路  ");Click("board-add");await BoardReady();Check(TextOf("task-title-4")=="走路","live add");
        EditorChecks.RunShortcut(true);await BoardReady();Check(Element("passed")!=null,"clean accepted");
        Click("next");Click("helpers");Check(TextOf("source").Contains("addTask"),"branch unlock");Click("helpers");
        Set("source",add);Click("nav-home");Click("home-start-board");Check(TextOf("source")==add,"return to draft");
        Click("verify");await BoardReady();Check(Element("passed")!=null,"add accepted");
        Click("next");Set("source",toggle);Click("run");await BoardReady();Check(Element("trial-ok")!=null,"toggle trial");
        Click("task-2");await BoardReady();Click("board-done");await BoardReady();Check(Element("task-2")==null&&Element("task-1")!=null,"live checkbox and filter");
        Click("board-all");await BoardReady();Snap("board-lab");
        Click("verify");await BoardReady();Check(Element("passed")!=null,"toggle accepted");Snap("board-pass");
        Set("source",toggle+" // my draft");Click("restore-code");Check(TextOf("source")==toggle,"restore passed");
        Click("nav-map");Open("filter");Set("source",filter);Click("verify");await BoardReady();Check(Element("task-2")==null&&Element("passed")!=null,"filter accepted");
        Click("next");Set("source",complete);Click("verify");await BoardReady();Check(Element("passed")!=null,"capstone accepted");Snap("board-capstone");
        Click("next");await BoardReady();Check(Element("board-empty")!=null,"isolated personal board");
        Set("board-entry","  准备素材  ");Click("board-add");await BoardReady();Check(TextOf("task-title-1")=="准备素材","saved implementation works");
        Set("board-entry","剪片");Click("board-add");await BoardReady();Click("task-1");await BoardReady();
        Click("board-clear");await BoardReady();Check(Element("task-1")==null,"clear done");Click("board-undo");
        Click("board-done");await BoardReady();Check(Element("task-1")!=null&&Element("task-2")==null,"undo then filter");
        Click("nav-home");Check(TextOf("home-progress-chapters").Contains("2 / 7"),"chapter progress preserved");
    }
    static async Task Edit(){
        stage="editor";Open("duration");
        EditorChecks.Run(Element("source"));
        EditorChecks.RunShortcut(false);
        await Await(()=>TextOf("result-value")=="23","Ctrl+Enter runs the typed function");
        EditorChecks.RunShortcut(true);
        await Await(()=>Element("passed")!=null,"Ctrl+Shift+Enter validates the typed function");
        string draft=TextOf("source");Click("nav-map");Open("duration");
        Check(TextOf("source")==draft,"typed solution survives reopening the exercise");
    }
    static async Task Trial(string wanted){Click("run");await Await(()=>TextOf("result-value")==wanted,"trial "+wanted);}
    static async Task Pass(){Click("verify");await Await(()=>Element("passed")!=null,"test suite");}
    static void Snap(string name){
        win.UpdateLayout();var el=(FrameworkElement)win.Content;
        var bounds=new Rect(0,0,el.ActualWidth,el.ActualHeight);var scene=new DrawingVisual();
        using(var dc=scene.RenderOpen()){dc.DrawRectangle(win.Background,null,bounds);dc.DrawRectangle(new VisualBrush(el){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=bounds,Stretch=Stretch.Fill},null,bounds);}
        var bitmap=new RenderTargetBitmap((int)el.ActualWidth,(int)el.ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(scene);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using(var f=File.Create(Path.Combine(folder,name+".png")))png.Save(f);
    }
    static bool Available(string id){Click("node-"+id);return ((Button)Element("open-"+id)).IsEnabled;}
    static async Task Complete(string id,string code,string sample){
        stage=id;Open(id);
        Check(TextOf("expected-value")==sample,"default input and expected value agree for "+id);
        Check(Element("answer-0")!=null,"reading question for "+id);
        Set("source",code);await Trial(sample);
        Check(TextOf("result-state").Contains("一致"),"successful trial for "+id);
        if(mode=="full"){
            Click("try-video");await Await(()=>TextOf("result-value")==chapterList&&Element("video-calls")!=null,"draft in sample video "+id);
            Check(!String.IsNullOrWhiteSpace(TextOf("video-calls")),"record real invocations");
            Click("draft-back");Check(TextOf("source")==code,"back to current function");
        }
        await Pass();Click("nav-map");
    }
    static async Task Full(){
        stage="fresh map";Check(TextOf("progress-count").Contains("0 / 7"),"seven nodes");
        foreach(string id in new[]{"title","duration","pad"})Check(Available(id),"initial branch "+id);
        foreach(string id in new[]{"line","starts","stamp","chapters"})Check(!Available(id),"initial lock "+id);
        Click("node-chapters");Check(Element("link-line")!=null,"locked product names the prerequisite");
        Click("link-line");Check(Element("link-title")!=null,"follow the dependency back to its start");
        Click("node-duration");Snap("map");
        Click("preview-work");Check(TextOf("result-value")==chapterList,"see the project before unlocking it");
        Check(TextOf("length-0")=="23 秒"&&TextOf("total-length").Contains("01:40"),"preview duration matches inputs");
        Click("trim-preview");Check(TextOf("result-value")=="00:00 开场\n00:18 街头漫步\n01:23 片尾","preview recalculates all times");
        Click("chapter-2");Check(TextOf("chapter-math").Contains("18 + 65 = 83 秒"),"chapter explanation");
        Snap("preview");Set("clip-in-0","bad");Check(Element("copy")==null&&Element("chapter-math")==null,"invalid preview cannot be copied");
        Click("restore-preview");Set("clip-out-0","12");
        Check(TextOf("length-0")=="跳过"&&TextOf("result-value")=="00:00 街头漫步\n01:05 片尾","skip invalid clip without advancing time");
        Click("restore-preview");Set("clip-title-0","试用标题");
        Click("learn-duration");Check(TextOf("expected-value")=="23","target visible before writing");
        Check(Element("hint-text-0")==null,"tips hidden");
        Click("answer-0");Check(TextOf("answer-explained").Contains("9 > 9"),"explain the boundary");
        Click("answer-1");Check(TextOf("answer-explained").Contains("答对了"),"retry the prediction without unlocking");
        Click("hint");Check(Element("hint-text-0")!=null&&Element("hint-text-1")==null,"first clue only");
        Click("hint");Check(Element("hint-text-1")!=null,"second clue");
        Click("hint");Check(Element("hint-text-0")==null,"collapse clues");
        Click("nav-map");Check(TextOf("progress-count").Contains("0 / 7"),"preview does not unlock nodes");
        Click("nav-product");Check(TextOf("result-value")==chapterList,"preview edits isolated");Click("preview-back");
        win.Width=760;win.UpdateLayout();Check(Available("title"),"narrow map");Snap("map-narrow");
        Click("nav-product");Snap("preview-narrow");
        Check(Element("clip-title-0").ActualWidth>160,"title remains readable in narrow preview");Click("preview-back");
        win.Width=Math.Min(1230,SystemParameters.WorkArea.Width);win.UpdateLayout();
        if(mode=="reverse"){await Complete("pad",pad,"\"07\"");await Complete("stamp",stamp,"\"01:05\"");}
        Open("duration");Check(Element("mode-debug")==null&&Element("timeline")==null,"only the code exercise");
        Snap("practice-start");
        Check(Element("expected-value").TranslatePoint(new Point(),win).Y+22<win.ActualHeight,"example is in the initial viewport");
        Set("source","function forwardSpan(start, end) {\n  return end > start ? end - start : start - end;\n}");
        await Trial("23");Click("example-1");await Await(()=>TextOf("result-value")=="23","reverse preset");
        Check(TextOf("function-call")=="forwardSpan(35, 12)","edited inputs are call arguments");
        Check(TextOf("expected-value")=="0"&&TextOf("result-state").Contains("不同"),"bad return is never shown as success");
        Snap("mismatch");
        Click("verify");await Await(()=>Element("difference-1")!=null,"reverse range error");
        Check(TextOf("test-summary").Contains("5 / 6")&&TextOf("difference-1").Contains("实际    23")&&TextOf("difference-1").Contains("期望    0"),"explicit expected and actual");Snap("feedback");
        Click("retry-1");await Await(()=>TextOf("result-value")=="23","inspect failed case in the trial");
        Set("field-inSec","11");Set("field-outSec","23");
        Check(TextOf("expected-value")=="12"&&TextOf("result-value")!="23","edited arguments invalidate the old result");
        Click("example-1");await Await(()=>TextOf("result-value")=="23","restore reverse example");
        Set("source","function forwardSpan(a,b){");Click("verify");await Await(()=>(TextOf("test-summary")??"").Contains("语法错误"),"syntax distinguished");
        Set("source","function forwardSpan(){while(true){}}");Click("run");await Await(()=>{var v=TextOf("result-value")??"";return v.Contains("运行超过")||v.Contains("timed out")||v.Contains("超");},"bounded JS");
        Set("source",dur);
        if(mode=="full"){
            Click("try-video");await Await(()=>TextOf("result-value")==chapterList,"draft for duration");
            Click("trim-preview");await Await(()=>(TextOf("video-calls")??"").Contains("forwardSpan(12, 30)")&&TextOf("result-value").Contains("00:18"),"live trimmed preview");
            Snap("draft-video");Click("course-updates");Click("course-back");await Await(()=>Element("video-calls")!=null,"return to contextual preview");
            Click("draft-back");Check(TextOf("source")==dur,"kept draft");
            Set("source","function forwardSpan(start,end){return 10;}");Click("try-video");
            await Await(()=>(TextOf("result-value")??"").Contains("00:10"),"incorrect duration changes real draft output");Check(Element("copy")==null&&Element("handoff")==null,"wrong draft cannot publish");Click("jump-old");Check(TextOf("playing-title").Contains("开场"),"wrong draft jumps into wrong scene");
            Click("draft-back");Set("source",dur);
        }
        await Trial("0");await Pass();
        Click("tab-trial");Snap("practice");Click("tab-tests");Click("next");Check(TextOf("source").Contains("rangeOffsets"),"continue straight into unlocked exercise");Click("nav-map");Check(Available("starts"),"unlocked array branch");
        if(mode!="reverse"){await Complete("title",title,"\"开场\"");Check(Available("line"),"unlocked text branch");}
        Open("starts");Set("source",starts);Set("field-ranges","[{}]");Click("run");
        await Await(()=>(TextOf("result-value")??"").Contains("区间"),"invalid array feedback");
        Set("field-ranges","[[1,6],[4,8]]");
        await Trial("[0,5]");
        if(mode=="full"){
            Click("try-video");await Await(()=>TextOf("result-value")==chapterList&&Element("video-calls")!=null,"draft invokes rangeOffsets");Click("draft-back");
        }
        await Pass();Click("nav-map");Check(!Available("chapters"),"unfinished route gates project");
        if(mode=="reverse")await Complete("title",title,"\"开场\"");
        await Complete("line",line,"\"01:05 第 2 站\"");
        if(mode!="reverse"){await Complete("pad",pad,"\"07\"");await Complete("stamp",stamp,"\"01:05\"");}
        Open("chapters");Check(TextOf("clip-title-0")=="开场","preview did not overwrite real project");Snap("capstone");
        Set("clip-out-0","30");Check(TextOf("length-0")=="18 秒"&&TextOf("expected-value").Contains("00:18"),"capstone expected and duration update together");Set("clip-out-0","35");
        Set("source",chapters);await Trial(chapterList);await Pass();Click("next");
        await Await(()=>TextOf("result-value")==chapterList,"chapter text");Snap("product");Click("chapter-2");Check(TextOf("chapter-math").Contains("23 + 65"),"explain final chapter offset");
        Click("up-1");await Await(()=>TextOf("result-value")=="00:00 街头漫步\n01:05 开场\n01:28 片尾","reorder recalculates chapter times");
        Click("down-0");await Await(()=>TextOf("result-value")==chapterList,"original order restored");
        Set("clip-out-0","30");await Await(()=>TextOf("result-value")=="00:00 开场\n00:18 街头漫步\n01:23 片尾","cut changes downstream times");
        Set("clip-out-0","35");await Await(()=>TextOf("result-value")==chapterList,"restored cut");
        Set("clip-title-0","我的开头");const string updated="00:00 我的开头\n00:23 街头漫步\n01:28 片尾";
        await Await(()=>TextOf("result-value")==updated,"live product");
        string copied=null;var field=win.GetType().GetField("WriteClipboard",BindingFlags.Instance|BindingFlags.NonPublic);
        field.SetValue(win,new Action<string>(s=>copied=s));Click("copy");Check(copied==updated,"clipboard text");
        Click("add-clip");Check(Element("clip-title-3")!=null,"add row");Click("remove-3");Check(Element("clip-title-3")==null,"remove row");
        Click("edit-product");Set("source","function buildChapters(){return 'unfinished';}");Click("nav-map");
        Open("chapters");await Await(()=>TextOf("result-value")==updated,"last accepted product");Click("nav-map");
        Check(TextOf("progress-count").Contains("7 / 7"),"all lessons");Console.WriteLine("7 live nodes, 44 acceptance cases, three routes and the composed product");
    }
    static async Task Restore(){
        Check(TextOf("progress-count").Contains("7 / 7"),"restored seven completions");
        Open("duration");Check(TextOf("source")==dur,"ternary draft");Check(TextOf("field-inSec")=="35","custom inputs");
        Click("nav-map");Open("chapters");await Await(()=>TextOf("result-value")=="00:00 我的开头\n00:23 街头漫步\n01:28 片尾","restored product");
        Click("edit-product");Check(TextOf("source").Contains("unfinished"),"unaccepted draft restored");
    }
    static async Task CourseUpdate(){
        bool disconnected=mode=="text-off", first=mode=="text-first";
        bool cache=mode=="text-invalid"||mode=="text-missing"||mode=="text-older";
        int baseline=int.Parse(Environment.GetEnvironmentVariable("ZHIHUO_TEST_REVISION"));
        string revision=(baseline+(disconnected?0:first?1:2)).ToString();
        bool unified=File.Exists(Path.Combine(folder,"current.sha256"));
        Check((Element("program-update")!=null)==(first&&!unified),"only newer workshop installers produce a notice");
        Click("course-updates");
        Check(TextOf("course-revision").EndsWith("第 "+revision+" 版"),"effective text revision "+revision);
        if(first&&unified){
            Check(Element("reveal-setup")==null&&Element("show-entry")!=null,"no separate installer in local edition");
            var localVersion=TextOf("app-version").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Last();
            Check(localVersion.Length>0&&TextOf("program-version").Contains(localVersion)&&TextOf("sync-status").Contains("下次启动仍是 "+localVersion)&&TextOf("sync-source").Contains("ZhiHuo.exe"),"current version, next launch and entry agree");
            Click("sync-toggle");Check(TextOf("sync-status").Contains("暂停"),"pause sync");
            Click("sync-toggle");Check(!TextOf("sync-status").Contains("暂停"),"resume sync");Snap("single-entry");
        }else if(first){
            var v=FileVersionInfo.GetVersionInfo(Path.Combine(folder,"ZhiHuo.exe"));
            Check(TextOf("program-version").Contains(v.FileMajorPart+"."+(v.FileMinorPart+1)+".0"),"available program version");
            string located=null;
            win.GetType().GetField("RevealSetup",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(win,new Func<string,bool>(s=>{located=s;return true;}));
            Click("reveal-setup");Check(Path.GetFileName(located)=="ZhiHuo-Setup.exe"&&File.Exists(located),"reveal selected installer without executing it");
        }
        if(cache){
            if(mode=="text-older")Check(TextOf("course-status").Contains("较早"),"downgrade ignored");
            else Check(TextOf("course-status").Contains("继续使用"),"last good copy");
        }
        if(mode=="text-reset"){Click("reset-course");Check(TextOf("course-revision").EndsWith("第 "+baseline+" 版"),"disconnect");return;}
        Click("check-course");Click("course-back");Open("duration");
        string marker=disconnected?Environment.GetEnvironmentVariable("ZHIHUO_TEST_IDEA"):first?"课程文字试读甲":"课程文字试读乙";
        Check(Tree(win).OfType<TextBlock>().Any(t=>t.Text.Contains(marker)),"render updated lesson text");
        const string negativeZero="function forwardSpan(start,end){return (end-start)*(end>start);}";
        if(first){Set("source",negativeZero);await Pass();}
        else Check(TextOf("source")==negativeZero,"course update preserves user draft");
        Click("nav-map");Check(TextOf("progress-count").Contains("1 / 7"),"accepted solution preserved");
    }
    static async Task Legacy(){
        stage="0.2 progress";Check(TextOf("progress-count").Contains("4 / 7"),"old completions");
        Open("duration");Check(TextOf("source").Contains("function clipDuration"),"last active draft");
        Click("old-draft");Check(TextOf("archived-source").Contains("other old draft"),"alternate old draft preserved");
        await Trial("0");await Pass();Click("nav-map");
        Open("stamp");await Trial("\"01:05\"");await Pass();Click("nav-map");
        Open("starts");await Trial("[0,5]");Click("nav-map");
        Open("chapters");await Await(()=>TextOf("result-value")==chapterList,"old accepted functions and helpers");
        Click("nav-map");Check(Available("line")==false&&Available("title"),"new skills earned independently");
        Console.WriteLine("Old active and alternate drafts, optional helper, completions, stored array inputs and completed product verified.");
    }
}
