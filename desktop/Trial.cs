using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Zhihuo {
    internal sealed partial class Workshop {
        StackPanel resultBox;
        TextBlock callLabel;
        bool inProduct;
        bool previewing;
        List<ClipInput> previewRows;
        StackPanel composition;
        readonly List<TextBlock> lengths=new List<TextBlock>();
        int highlightedClip=1;
        Action rebuildClips;
        readonly DispatcherTimer productTimer=new DispatcherTimer();
        internal Action<string> WriteClipboard=Clipboard.SetText;

        static long Seconds(string value,string label){
            long number;
            if(!long.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out number)||number<0||number>9007199254740991L)
                throw new FormatException(label+"需要填写非负整数。");
            return number;
        }
        List<ClipInput> ExampleClips(){
            return course.sampleClips.Select(c=>new ClipInput{title=c.title,inSec=c.inSec.ToString(),outSec=c.outSec.ToString()}).ToList();
        }
        List<ClipInput> Clips(string id){
            if(inProduct&&previewing)return previewRows;
            List<ClipInput> rows;
            if(!state.clipLists.TryGetValue(id,out rows)||rows==null){
                rows=ExampleClips();
                state.clipLists[id]=rows;
            }
            return rows;
        }
        static object OldNumber(string text){
            long n;return long.TryParse(text,out n)?(object)n:text;
        }
        static string FieldValue(Parameter field,object value) {return field.kind=="text"?(string)value:Json.Write(value);}
        string ReadField(Lesson l,int index){
            if(jobFields!=null)return jobFields[index];
            var field=l.fields[index];string saved;
            if(state.inputs.TryGetValue(l.id+"."+field.key,out saved))return saved??"";
            List<ClipInput> clips;
            if(l.id=="starts" && state.clipLists.TryGetValue(l.id,out clips) && clips!=null)
                return Json.Write(clips.Select(c=>new[]{OldNumber(c.inSec),OldNumber(c.outSec)}).ToArray());
            return FieldValue(field,l.cases[l.examples[0]].args[index]);
        }
        static object ReadObject(string text,string label){
            try{return Json.Read<object>(text);}
            catch(ArgumentException){throw new FormatException(label+" 需要有效的 JSON。数组用方括号，字符串用双引号。");}
            catch(InvalidOperationException){throw new FormatException(label+" 需要有效的 JSON 对象或数组。");}
        }
        object ParseField(Lesson l,int index){
            var f=l.fields[index];string text=ReadField(l,index);
            if(f.kind=="text")return text;
            if(f.kind=="number"){
                long n=Seconds(text,f.name);if(l.id=="pad"&&n>99)throw new FormatException("value 需要在 0 到 99 之间。");return n;
            }
            var value=ReadObject(text,f.name);
            if(f.kind=="object"){
                var obj=value as IDictionary<string,object>;object title;
                if(obj==null||!obj.TryGetValue("title",out title)||!(title is string))throw new FormatException("item 需要包含字符串属性 title。");
                return obj;
            }
            var array=value as object[];
            if(array==null)throw new FormatException("ranges 需要一个区间数组，例如 [[2,7],[9,12]]。");
            for(int i=0;i<array.Length;i++){
                var pair=array[i] as System.Collections.IList;string field="第 "+(i+1)+" 个区间";
                if(pair==null||pair.Count!=2)throw new FormatException(field+" 需要写成 [开始值, 结束值]。");
                foreach(object n in pair){
                    decimal valueNumber;
                    if(n==null||n is string||n is bool||!Decimal.TryParse(Convert.ToString(n,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out valueNumber)
                        ||valueNumber<0||valueNumber>9007199254740991m||Decimal.Truncate(valueNumber)!=valueNumber)
                        throw new FormatException(field+" 需要两个非负整数。");
                }
            }
            return array;
        }
        object[] ReadArgs(Lesson l){
            if(l.id!="chapters")return Enumerable.Range(0,l.fields.Length).Select(i=>ParseField(l,i)).ToArray();
            return new object[]{Clips(l.id).Select((c,i)=>{
                string prefix="第 "+(i+1)+" 段的";if(String.IsNullOrWhiteSpace(c.title))throw new FormatException(prefix+"标题还没有填写。");
                return new Clip{title=c.title,inSec=Seconds(c.inSec,prefix+"素材开始秒数"),outSec=Seconds(c.outSec,prefix+"素材结束秒数")};
            }).ToArray()};
        }
        void UpdateCall(){
            if(callLabel==null)return;
            try{
                var args=ReadArgs(current);
                callLabel.Text=current.Call(args);callLabel.Foreground=Ui.B(Ui.Amber);
                expected=Exercises.Expected(current.id,args);
            }catch(FormatException ex){
                callLabel.Text=ex.Message;callLabel.Foreground=Ui.B(Ui.Red);expected=null;
            }
        }
        void InputEdited(){
            if(!inProduct||!previewing)Changed();
            trial=null;
            if(inProduct){
                revision++;busy=false;productTimer.Stop();StopFilm();shot=null;UpdateLengths();
                if(previewing&&videoDraft==null)Generate();
                else {composition.Children.Clear();DrawResult();productTimer.Start();}
                return;
            }
            if(busy&&!testsTab){revision++;busy=false;runButton.IsEnabled=verifyButton.IsEnabled=true;}
            if(current.id=="chapters"){
                UpdateLengths();
                try{expected=Exercises.Expected(current.id,ReadArgs(current));}
                catch(FormatException){expected=null;}
            }else UpdateCall();
            DrawResult();
        }
        void UseExample(Case example){
            for(int i=0;i<current.fields.Length;i++){
                var field=current.fields[i];var v=FieldValue(field,example.args[i]);
                if(jobFields!=null)jobFields[i]=v;else state.inputs[current.id+"."+field.key]=v;
            }
            Changed();Execute(false);
        }
        void ShowTrial(){
            resultBox=Ui.Stack();callLabel=null;
            if(current.id=="chapters"){
                output.Children.Add(Ui.Gap(ClipFields(()=>RefreshOutput()),9));
                try{expected=Exercises.Expected(current.id,ReadArgs(current));}
                catch(FormatException){expected=null;}
            }else{
                var fields=Ui.Cols(current.fields.Select(f=>f.kind=="object"||f.kind=="ranges"?-2.0:-1.0).ToArray());
                for(int i=0;i<current.fields.Length;i++){
                    var field=current.fields[i];var cell=Ui.Stack();
                    string type=field.kind=="number"?"数字":field.kind=="text"?"文本":field.kind=="object"?"对象 · JSON":"数组 · JSON";
                    string label=field.name+"   ·   "+type;
                    if(current.id=="duration")label=field.name+(i==0?"   ·   起点（秒）":"   ·   终点（秒）");
                    cell.Children.Add(Ui.Gap(Ui.Text(label,12,Ui.Muted),4));
                    int at=i;var edit=Ui.Field(ReadField(current,i),"field-"+field.key,v=>{if(jobFields!=null)jobFields[at]=v;else state.inputs[current.id+"."+field.key]=v;InputEdited();});
                    if(field.kind=="object"||field.kind=="ranges"){
                        edit.AcceptsReturn=true;edit.TextWrapping=TextWrapping.Wrap;edit.MaxHeight=100;edit.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
                    }
                    cell.Children.Add(edit);cell.Margin=new Thickness(0,0,i+1<current.fields.Length?9:0,0);Ui.Put(fields,cell,i);
                }
                output.Children.Add(Ui.Gap(fields,7));
                callLabel=Ui.Text("",14,Ui.Amber,false,true);Ui.Id(callLabel,"function-call");UpdateCall();
                output.Children.Add(Ui.Gap(callLabel,10));
            }
            output.Children.Add(resultBox);DrawResult();
        }
        void MoveClip(List<ClipInput> rows,int from,int to,Action redraw){
            var row=rows[from];rows.RemoveAt(from);rows.Insert(to,row);InputEdited();redraw();
        }
        Grid ClipFields(Action redraw){
            lengths.Clear();var rows=Clips(current.id);var wrap=Ui.Cols(-1);var content=Ui.Stack();Ui.Put(wrap,content,0);
            var labels=Ui.Cols(-1,8,65,8,65,8,59,72);
            Ui.Put(labels,Ui.Text("素材标题",12,Ui.Muted),0);Ui.Put(labels,Ui.Text("入点 / 秒",12,Ui.Muted),2);Ui.Put(labels,Ui.Text("出点 / 秒",12,Ui.Muted),4);
            Ui.Put(labels,Ui.Text("保留",12,Ui.Muted),6);
            content.Children.Add(Ui.Gap(labels,8));
            for(int i=0;i<rows.Count;i++){
                int index=i;var c=rows[i];var grid=Ui.Cols(-1,8,65,8,65,8,59,72);
                Ui.Put(grid,Ui.Field(c.title,"clip-title-"+i,v=>{c.title=v;InputEdited();},false),0);
                Ui.Put(grid,Ui.Field(c.inSec,"clip-in-"+i,v=>{c.inSec=v;InputEdited();}),2);Ui.Put(grid,Ui.Field(c.outSec,"clip-out-"+i,v=>{c.outSec=v;InputEdited();}),4);
                var duration=Ui.Text("",13,Ui.Jade);Ui.Id(duration,"length-"+index);lengths.Add(duration);Ui.Put(grid,duration,6);
                var actions=Ui.Row();
                var up=Ui.Button("↑",()=>MoveClip(rows,index,index-1,redraw),"up-"+i,"quiet");up.IsEnabled=i>0;up.ToolTip="上移这一段";
                var down=Ui.Button("↓",()=>MoveClip(rows,index,index+1,redraw),"down-"+i,"quiet");down.IsEnabled=i+1<rows.Count;down.ToolTip="下移这一段";
                var del=Ui.Button("×",()=>{rows.Remove(c);InputEdited();redraw();},"remove-"+i,"quiet");del.ToolTip="移除这一段";
                foreach(var button in new[]{up,down,del}){button.Width=24;button.Padding=new Thickness(0,4,0,4);System.Windows.Automation.AutomationProperties.SetName(button,button.ToolTip+"（第 "+(i+1)+" 段）");actions.Children.Add(button);}
                Ui.Put(grid,actions,7);
                content.Children.Add(Ui.Gap(grid,8));
            }
            var add=Ui.Button("＋ 添加片段",()=>{rows.Add(new ClipInput{title="新片段",inSec="0",outSec="10"});InputEdited();redraw();},"add-clip","quiet");add.HorizontalAlignment=HorizontalAlignment.Left;content.Children.Add(add);UpdateLengths();return wrap;
        }
        void UpdateLengths(){
            var rows=Clips(current.id);
            for(int i=0;i<Math.Min(rows.Count,lengths.Count);i++){
                var label=lengths[i];
                try{
                    long length=Exercises.Length(Seconds(rows[i].inSec,""),Seconds(rows[i].outSec,""));
                    label.Text=length==0?"跳过":length+" 秒";
                    label.Foreground=Ui.B(length==0?Ui.Amber:Ui.Jade);
                }catch(FormatException){label.Text="—";label.Foreground=Ui.B(Ui.Dim);}
            }
        }
        static string OutputText(object value,bool chapter){
            if(value==null)return "—";
            if(chapter && value is string && (string)value!="")return (string)value;
            return Json.Write(value);
        }
        void DrawResult(){
            if(resultBox==null)return;
            resultBox.Children.Clear();
            Row row=trial==null||trial.rows==null?null:trial.rows.FirstOrDefault();
            string error=trial==null?null:trial.error??(row==null?null:row.error);
            bool missing=row!=null&&row.type=="undefined"&&error==null;
            string title=error!=null?(trial.kind=="input"?"检查输入":trial.kind=="syntax"?"语法错误":"运行异常"):
                missing?"缺少返回值":row==null?"实际返回":row.pass?"✓  与预期一致":"与预期不同";
            string value=error??(missing?"undefined（函数没有返回值）":row==null?(busy?"正在运行…":"点击「运行」或按 Ctrl + Enter"):
                current.id=="chapters"&&row.type=="string"&&row.value.Length>0?row.value:Actual(row));
            if(inProduct){ProductResult(row,error,value);return;}
            var compare=Ui.Cols(-1,10,-1);
            var reference=Ui.Stack();reference.Children.Add(Ui.Gap(Ui.Text("预期返回",12,Ui.Muted),4));
            var wanted=Ui.Text(OutputText(expected,current.id=="chapters"),15,Ui.Ink,false,true);
            Ui.Id(wanted,"expected-value");reference.Children.Add(wanted);
            Ui.Put(compare,Ui.Card(reference,Ui.Inset,11,7),0);
            bool invalid=error!=null||missing||(row!=null&&!row.pass);
            var actual=Ui.Stack();string color=invalid?Ui.Red:row==null?Ui.Dim:Ui.Jade;
            var status=Ui.Text(title,12,color);Ui.Id(status,"result-state");actual.Children.Add(Ui.Gap(status,4));
            var returned=Ui.Text(value,row==null||missing||error!=null?13:15,color,false,row!=null&&!missing&&error==null);
            Ui.Id(returned,"result-value");actual.Children.Add(returned);
            Ui.Put(compare,Ui.Card(actual,invalid?"#2D2125":row==null?Ui.Inset:"#182B26",11,7,invalid?"#714339":row==null?Ui.Edge:"#36574C"),2);
            resultBox.Children.Add(compare);
            if(trial!=null&&trial.logs!=null&&trial.logs.Length>0)
                resultBox.Children.Add(Ui.Text("console › "+String.Join("\n",trial.logs),12,Ui.Muted,false,true));
        }
    }
}
