using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Jint;

namespace Zhihuo {
    public class Parameter { public string name,kind,key; }
    public class ReadingQuestion {
        public string prompt,why;
        public string[] answers;
        public int correct;
    }
    public class Lesson {
        public ReadingQuestion question;
        public string reference;
        public string id,name,branch,symbol,minutes,fn,legacyName,brief,idea,signature,starter,syntax,snippet,role;
        public int lane,tier;
        public string[] deps,hints;
        public int[] examples;
        public Parameter[] fields;
        public Case[] cases;
        public IEnumerable<string> Names() {yield return fn;if(legacyName!=null)yield return legacyName;}
        public string Call(object[] args) {return fn+"("+String.Join(", ",args.Select(Json.Write))+")";}
    }
    public class Case { public string label,explain; public object[] args; public object expected; }
    public class Clip { public string title; public long inSec,outSec; }
    public class ClipInput { public string title,inSec,outSec; }
    public class Course {
        public int textRevision; public Lesson[] lessons; public Clip[] sampleClips;
        public Lesson Get(string id) {return lessons.First(l=>l.id==id);}
        public IEnumerable<Lesson> Helpers(string id,Progress state) {
            var all=new HashSet<string>();
            Action<string> visit=null;
            visit = current => {foreach(string d in Get(current).deps) if(all.Add(d)) visit(d);};
            visit(id);
            // In the first course, formatStamp could also call clipDuration.
            if(id=="stamp" && state.legacyAccess.Contains("stamp")) all.Add("duration");
            return lessons.Where(l=>all.Contains(l.id) && state.Done(l.id));
        }
    }
    public class BoardItem { public int id; public string title; public bool done; }
    public class BoardView {
        public BoardItem[] tasks=new BoardItem[0],visible;
        public string filter="all";
        public bool Valid() {
            return tasks!=null&&tasks.Length<=200&&tasks.All(t=>t!=null&&t.id>0&&t.id<=1000000&&t.title!=null&&t.title.Length<=120)
                && tasks.Select(t=>t.id).Distinct().Count()==tasks.Length
                && (filter=="all"||filter=="done"||filter=="open");
        }
    }
    public class FirstCutDraft {
        public bool resume;
        public string expression="",applied="";
        public int seconds;
    }
    public class Progress {
        public FirstCutDraft firstCut;
        public string boardLast="clean", lastProject;
        public BoardView myBoard=new BoardView();
        public ReviewPacket delivery;
        public int version=1;
        public int curriculum;
        public string selected="title", lastLab="title";
        public List<string> legacyAccess=new List<string>();
        public Dictionary<string,string> drafts=new Dictionary<string,string>(), modes=new Dictionary<string,string>(),
            solutions=new Dictionary<string,string>(), inputs=new Dictionary<string,string>();
        public Dictionary<string,int> hints=new Dictionary<string,int>();
        public Dictionary<string,List<ClipInput>> clipLists=new Dictionary<string,List<ClipInput>>();
        public void Normalize() {
            if(delivery!=null&&!delivery.Valid())delivery=null;
            if(myBoard==null||!myBoard.Valid())myBoard=new BoardView();
            drafts=drafts??new Dictionary<string,string>(); modes=modes??new Dictionary<string,string>();
            solutions=solutions??new Dictionary<string,string>();inputs=inputs??new Dictionary<string,string>();
            hints=hints??new Dictionary<string,int>();clipLists=clipLists??new Dictionary<string,List<ClipInput>>();
            legacyAccess=legacyAccess??new List<string>();
            if(curriculum<3) {
                if(Done("duration"))legacyAccess.Add("stamp");
                if(Done("stamp")&&Done("starts"))legacyAccess.Add("chapters");
                curriculum=3;
            }
        }
        public bool Done(string id) {string s;return solutions.TryGetValue(id,out s)&&!String.IsNullOrWhiteSpace(s);}
        public string Key(string id) {return id+".code";}
        string PreviousKey(string id) {return id=="duration" && Get(modes,id,"write")=="debug" ? ".debug" : ".write";}
        public string Draft(Lesson n) {
            var previous=PreviousKey(n.id);
            var other=previous==".write"?".debug":".write";
            return Get(drafts,Key(n.id),Get(drafts,n.id+previous,Get(drafts,n.id+other,Get(solutions,n.id,n.starter))));
        }
        public string OtherDraft(string id) {
            string first,second;
            if(!drafts.TryGetValue(id+".write",out first)||!drafts.TryGetValue(id+".debug",out second)||first==second)return null;
            return PreviousKey(id)==".write"?second:first;
        }
        public static string Get(Dictionary<string,string> data,string key,string fallback) {string val;return data.TryGetValue(key,out val)&&val!=null?val:fallback;}
    }
    internal static class Json {
        static JavaScriptSerializer Serializer() {return new JavaScriptSerializer{MaxJsonLength=16000000,RecursionLimit=100};}
        internal static string Write(object o){return Serializer().Serialize(o);}
        internal static T Read<T>(string s){return Serializer().Deserialize<T>(s);}
    }
    internal sealed class ProgressStore {
        readonly string file;
        internal ProgressStore(string folder) {file=Path.Combine(folder,"progress-v1.json");}
        internal Progress Load() {
            foreach(var p in new[]{file,file+".bak"}) {
                if(!File.Exists(p))continue;
                try {var state=Json.Read<Progress>(File.ReadAllText(p,Encoding.UTF8));if(state!=null && state.version==1){state.Normalize();return state;}}
                catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
            }
            return new Progress{curriculum=3,firstCut=new FirstCutDraft{resume=true}};
        }
        internal void Save(Progress state) {
            var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllText(temp,Json.Write(state),new UTF8Encoding(false));
                if(File.Exists(file))File.Replace(temp,file,file+".bak");else File.Move(temp,file);
            } finally {if(File.Exists(temp))File.Delete(temp);}
        }
    }
    public class Row {public string value,type,error;public bool pass;}
    public class Report {public BoardView board;public Row[] rows;public string error,kind;public string[] logs,trace;}
    internal static class ScriptRunner {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        internal static int Child() {
            string answer;
            try {
                string request;
                using(var reader=new StreamReader(Console.OpenStandardInput(),Utf8))request=reader.ReadToEnd();
                var engine=new Engine(o=>o.LimitMemory(33554432).TimeoutInterval(TimeSpan.FromSeconds(3)).LimitRecursion(100));
                engine.SetValue("__input",request);
                engine.Execute(Program.Text("course.runner.js"));
                answer=engine.Evaluate("JSON.stringify(runWorkshop(JSON.parse(__input)))").ToString();
            } catch(Exception e) {
                string message=e.GetBaseException().Message;
                if(e is TimeoutException || message.IndexOf("timed out",StringComparison.OrdinalIgnoreCase)>=0)
                    message="运行超过 3 秒，已结束本次代码。检查循环的结束条件。";
                answer=Json.Write(new Report{error=message});
            }
            using(var writer=new StreamWriter(Console.OpenStandardOutput(),Utf8))writer.Write(answer);
            return 0;
        }
        internal static Task<Report> Opening(string expression) {
            // Use the same isolated JavaScript runtime as the rest of the course.
            var unit=new {name="opening",helpers=new string[0],
                code="function opening() { const 开场秒数 = ("+expression+"); return 开场秒数; }"};
            string request=Json.Write(new{program=new[]{unit},cases=new[]{new Case{args=new object[0]}}});
            return Task.Run(()=>RunIsolated(request));
        }
        internal static Task<Report> Run(Course course,Progress state,Lesson n,string draft,Case[] cases,bool verify) {
            var units=course.Helpers(n.id,state).Concat(new[]{n}).Select(l=>new {
                name=l.fn,legacyName=l.legacyName,code=l.id==n.id?draft:state.solutions[l.id],helpers=course.Helpers(l.id,state).SelectMany(h=>h.Names()).ToArray()
            }).ToArray();
            string request=Json.Write(new{program=units,cases=cases,verify=verify});
            return Task.Run(()=>RunIsolated(request));
        }
        internal static Task<Report> TrialVideo(Course course,Progress state,Lesson active,Case check) {
            var sample=Json.Read<Dictionary<string,string>>(Program.Text("course.video-preview.json"));
            var helpers=new HashSet<string>(course.Helpers(active.id,state).Select(h=>h.id));
            var units=course.lessons.Select(l=>new{
                name=l.fn,legacyName=l.legacyName,
                code=l==active?state.Draft(l):helpers.Contains(l.id)?state.solutions[l.id]:sample[l.id],
                helpers=(l==active||helpers.Contains(l.id))?course.Helpers(l.id,state).SelectMany(h=>h.Names()).ToArray():(l.id=="chapters"?l.deps.Concat(new[]{"duration"}):l.deps).Select(id=>course.Get(id).fn).ToArray()
            }).ToArray();
            var request=Json.Write(new{program=units,cases=new[]{check},verify=true,traceName=active.fn});
            return Task.Run(()=>RunIsolated(request));
        }
        internal static Task<Report> Board(Course course,Progress state,Lesson target,string draft,Case[] checks,BoardView model,object action,bool sample) {
            // Only load previously accepted code for prerequisites. An unfinished sibling
            // cannot break this lesson, and downstream sample functions call the live draft.
            var available=new HashSet<string>(target==null?course.lessons.Select(l=>l.id):course.Helpers(target.id,state).Select(l=>l.id));
            var units=course.lessons.Select(l=>new{
                name=l.fn,code=target==l?draft:!sample&&available.Contains(l.id)&&state.Done(l.id)?state.solutions[l.id]:l.reference,
                helpers=l.deps.Select(id=>course.Get(id).fn).ToArray()
            }).ToArray();
            var request=Json.Write(new{program=units,cases=checks,verify=true,targetName=target==null?null:target.fn,
                board=model==null?null:new{tasks=model.tasks,filter=model.filter,action=action}});
            return Task.Run(()=>RunIsolated(request));
        }
        static Report RunIsolated(string input) {
            var start=new ProcessStartInfo(Program.Executable,"--evaluate") {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Utf8,StandardErrorEncoding=Utf8
            };
            try {
                using(var process=Process.Start(start)) {
                    var stdout=process.StandardOutput.ReadToEndAsync(); var stderr=process.StandardError.ReadToEndAsync();
                    var bytes=Utf8.GetBytes(input);
                    process.StandardInput.BaseStream.Write(bytes,0,bytes.Length);process.StandardInput.Close();
                    if(!process.WaitForExit(8000)) {
                        try{process.Kill();process.WaitForExit(1000);}catch(InvalidOperationException){}
                        return new Report{error="运行未及时结束，已停止本次代码。检查循环后再试。"};
                    }
                    if(process.ExitCode!=0) return new Report{error="运行器未能完成本次代码。"+stderr.GetAwaiter().GetResult().Trim()};
                    return Json.Read<Report>(stdout.GetAwaiter().GetResult())??new Report{error="运行器未返回结果。"};
                }
            }catch(Exception e){return new Report{error="运行失败。"+e.GetBaseException().Message};}
        }
    }
    internal static class Exercises {
        internal static string Stamp(long seconds) {
            var h=seconds/3600;return (h>0?h.ToString(CultureInfo.InvariantCulture)+":":"")+(seconds/60%60).ToString("00")+":"+(seconds%60).ToString("00");
        }
        internal static long Length(long start,long end){return end>start ? end-start : 0;}
        internal static long Advance(long cursor,long duration){
            if(duration>9007199254740991L-cursor)throw new FormatException("累计秒数超过了 JavaScript 能精确表示的整数范围。");
            return cursor+duration;
        }
        internal static object Expected(string id,object[] args){
            switch(id){
                case "title":return ((IDictionary<string,object>)args[0])["title"];
                case "line":return (string)args[0]+" "+((IDictionary<string,object>)args[1])["title"];
                case "pad":return Convert.ToInt64(args[0]).ToString("00",CultureInfo.InvariantCulture);
                case "duration":return Length(Convert.ToInt64(args[0]),Convert.ToInt64(args[1]));
                case "stamp":return Stamp(Convert.ToInt64(args[0]));
                case "starts":{
                    long cursor=0;
                    var starts=new List<long>();
                    foreach(System.Collections.IList pair in (System.Collections.IEnumerable)args[0]){
                        starts.Add(cursor);
                        cursor=Advance(cursor,Length(Convert.ToInt64(pair[0]),Convert.ToInt64(pair[1])));
                    }
                    return starts.ToArray();
                }
                case "chapters":{
                    long cursor=0;
                    var lines=new List<string>();
                    foreach(var clip in (Clip[])args[0]){
                        long length=Length(clip.inSec,clip.outSec);
                        if(length==0)continue;
                        lines.Add(Stamp(cursor)+" "+clip.title);
                        cursor=Advance(cursor,length);
                    }
                    return String.Join("\n",lines);
                }
                default:throw new ArgumentException("未知练习", "id");
            }
        }
        internal static Case[] Cases(Lesson l) {
            var random=new Random(Guid.NewGuid().GetHashCode()); int a=random.Next(12,81),b=random.Next(22,146),s=random.Next(0,12001);
            var clips=new[]{new Clip{title="序",inSec=8,outSec=8+a},new Clip{title="中场",inSec=35,outSec=35+b},new Clip{title="终场",inSec=5,outSec=10}};
            var extra=new Case{label="另一组输入"};
            string title="第 "+a+" 场";
            switch(l.id) {
                case "title":extra.args=new object[]{new {id=b,title=title}};extra.expected=title;break;
                case "line":extra.args=new object[]{Stamp(s),new {title=title}};extra.expected=Stamp(s)+" "+title;break;
                case "pad":extra.args=new object[]{a%10};extra.expected=(a%10).ToString("00",CultureInfo.InvariantCulture);break;
                case "duration":extra.args=new object[]{a,a+b};extra.expected=b;break;
                case "stamp":extra.args=new object[]{s};extra.expected=Stamp(s);break;
                case "starts":extra.args=new object[]{new[]{new[]{8,8+a},new[]{35,35+b},new[]{5,10}}};extra.expected=new[]{0,a,a+b};break;
                default:extra.args=new object[]{clips};extra.expected="00:00 序\n"+Stamp(a)+" 中场\n"+Stamp(a+b)+" 终场";break;
            }
            return l.cases.Concat(new[]{extra}).ToArray();
        }
    }
}
