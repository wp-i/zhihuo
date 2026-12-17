using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;

namespace Zhihuo {
    internal sealed partial class Workshop {
        Lesson videoDraft;
        bool fromFirstCut;
        void OpenPreview(bool reset=true,string exercise=null,bool fromIntro=false){
            if(reset||fromIntro)fromFirstCut=fromIntro;
            videoDraft=exercise==null?null:course.Get(exercise);
            if(reset||previewRows==null){previewRows=ExampleClips();sceneIds.Clear();job=null;}
            OpenComposition(true);
        }
        void OpenProduct(){
            if(!state.Done("chapters")){ShowMap("chapters");return;}
            videoDraft=null;job=null;fromFirstCut=false;OpenComposition(false);
        }
        void OpenComposition(bool preview){
            current=course.Get("chapters");
            previewing=preview;
            if(!preview){state.lastProject="chapters";state.selected="chapters";state.lastLab="chapters";Changed();}
            Begin(false,true);
            productTimer.Interval=TimeSpan.FromMilliseconds(350);
            productTimer.Tick-=ProductTick;productTimer.Tick+=ProductTick;
            trial=null;highlightedClip=1;
            var header=Ui.Cols(-1,0);
            var title=Ui.Stack();
            title.Children.Add(Ui.Gap(Ui.Text(videoDraft!=null?"试用草稿 · "+videoDraft.name:preview?"夜游短片  /  编排章节":"视频章节生成器",27,Ui.Ink,true),4));
            title.Children.Add(Ui.Text(videoDraft!=null?"修改素材，查看 "+videoDraft.fn+" 的调用结果。这里只用到你的草稿、已通过的前置函数和示例代码。":preview&&fromFirstCut?"你的开场已带到剪辑单。点「街头漫步」看看电车，再对照下方的原链接和新链接。":preview?"编辑希望剪短开场 5 秒。改完后点第二章，确认能直接看到街景，再送去发布检查。":
                "按成片顺序填写每一段在原素材中的入点和出点。右侧用你通过验收的函数生成章节。",14,Ui.Muted));
            Ui.Put(header,title,0);
            var action=videoDraft!=null?Ui.Button("← 继续写代码",()=>OpenLab(videoDraft.id,job),"draft-back"):preview&&fromFirstCut?Ui.Button("← 第一行代码",OpenFirstCut,"first-back"):preview?Ui.Button("查看技能树",()=>ShowMap(state.selected),"preview-back"):
                Ui.Button("查看我的代码",()=>OpenLab("chapters"),"edit-product");
            action.VerticalAlignment=VerticalAlignment.Center;Ui.Put(header,action,1);
            body.Children.Add(Ui.Gap(header,13));
            var grid=Ui.Cols(-1.27,16,-1);
            var source=Ui.Stack();
            var sourceHeading=Ui.Cols(-1,0,0);
            Ui.Put(sourceHeading,Ui.Text("剪辑单",17,Ui.Ink,true),0);
            if(preview){
                var reset=Ui.Button("还原示例",()=>{previewRows=ExampleClips();sceneIds.Clear();highlightedClip=1;rebuildClips();Generate();},"restore-preview","quiet");
                Ui.Put(sourceHeading,reset,2);
            }
            source.Children.Add(Ui.Gap(sourceHeading,13));
            var fields=Ui.Stack();rebuildClips=()=>{fields.Children.Clear();fields.Children.Add(ClipFields(rebuildClips));};
            rebuildClips();source.Children.Add(fields);
            if(preview){
                var change=Ui.Button("剪短开场 5 秒",()=>{
                    var opening=previewRows.FirstOrDefault();
                    if(opening==null)return;
                    long start,end;
                    if(!long.TryParse(opening.inSec,out start)||!long.TryParse(opening.outSec,out end))return;
                    if(end-start<5)return;
                    opening.outSec=(end-5).ToString();
                    highlightedClip=1;rebuildClips();Generate();
                },"trim-preview","on");
                Ui.Put(sourceHeading,change,1);
                previewTrim=change;
            }
            var input=Ui.Stack();composition=Ui.Stack();input.Children.Add(Ui.Gap(composition,12));input.Children.Add(Ui.Card(source,Ui.Panel,15,10));input.VerticalAlignment=VerticalAlignment.Top;Ui.Put(grid,input,0);
            resultBox=Ui.Stack();Ui.Put(grid,resultBox,2);
            body.Children.Add(Ui.Gap(grid,16));
            Action fit=()=>{
                bool small=(grid.ActualWidth>0?grid.ActualWidth:ActualWidth-62)<850;
                if(small==(grid.RowDefinitions.Count==2))return;
                if(small){
                    grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                    grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                }else grid.RowDefinitions.Clear();
                Grid.SetColumnSpan(input,small?3:1);
                Grid.SetColumn(resultBox,small?0:2);Grid.SetColumnSpan(resultBox,small?3:1);
                Grid.SetRow(resultBox,small?1:0);resultBox.Margin=new Thickness(0,small?14:0,0,0);
            };
            grid.SizeChanged+=(s,e)=>{if(inProduct&&!boardActive&&grid.Parent==body)fit();};
            fit();
            grid.Loaded+=(s,e)=>fit();
            Generate();
        }
        Button previewTrim;
        void ProductTick(object sender,EventArgs e){productTimer.Stop();if(inProduct)Generate();}
        async void Generate(){
            if(!inProduct||busy)return;
            productTimer.Stop();int ticket=++revision;
            object[] args;
            StopFilm();shot=null;film=null;composition.Children.Clear();
            if(previewing)previewTrim.IsEnabled=false;
            try{
                args=ReadArgs(current);
                expected=Exercises.Expected("chapters",args);
            }catch(FormatException ex){composition.Children.Add(Ui.Card(Ui.Text("暂停预览  ·  "+ex.Message,14,Ui.Amber)));trial=new Report{error=ex.Message,kind="input"};DrawResult();return;}
            var clips=(Clip[])args[0];
            DrawComposition(clips);
            if(previewing){
                var opening=clips.FirstOrDefault();
                previewTrim.IsEnabled=opening!=null&&opening.outSec-opening.inSec>=5;
                previewTrim.Content=fromFirstCut&&opening!=null&&opening.outSec!=course.sampleClips[0].outSec?"再剪短 5 秒":"剪短开场 5 秒";
                if(videoDraft==null){
                    trial=new Report{rows=new[]{new Row{value=(string)expected,type="string",pass=true}}};
                    DrawResult();return;
                }
            }
            busy=true;trial=null;DrawResult();
            var check=new Case{args=args,expected=expected};
            var r=videoDraft!=null?await ScriptRunner.TrialVideo(course,state,videoDraft,check):
                await ScriptRunner.Run(course,state,current,state.solutions["chapters"],new[]{check},true);
            if(!inProduct||ticket!=revision)return;
            busy=false;trial=r;DrawResult();
        }
        void ProductResult(Row row,string error,string value){
            var panel=Ui.Stack();var header=Ui.Cols(-1,0);
            bool failed=error!=null||row!=null&&!row.pass;
            Ui.Put(header,Ui.Text("视频简介  /  章节目录",17,Ui.Ink,true),0);
            if(videoDraft==null&&!failed&&row!=null&&row.type=="string"&&row.value!=""){
                var copy=Ui.Button("复制章节",null,"copy","quiet");
                copy.Click+=(s,e)=>{try{WriteClipboard(row.value);copy.Content="✓  已复制";}catch(ExternalException){copy.Content="复制失败，请重试";}};
                Ui.Put(header,copy,1);
            }
            panel.Children.Add(Ui.Gap(header,16));
            string content=error??(row==null?"正在生成章节…":row.value==""&&!failed?"没有可用片段，试试延后出点。":value);
            var text=Ui.Text(content,failed?14:17,failed?Ui.Red:Ui.Jade,false,!failed);
            text.LineHeight=30;Ui.Id(text,"result-value");
            panel.Children.Add(Ui.Gap(Ui.Card(text,Ui.Inset,16,7),13));
            if(videoDraft!=null){
                if(failed&&expected!=null&&row!=null){
                    if(row.type=="string")ShowDraftMiss(panel,row.value);
                    panel.Children.Add(Ui.Gap(Ui.Text("按素材应生成",13,Ui.Muted),3));
                    panel.Children.Add(Ui.Gap(Ui.Text((string)expected,14,Ui.Jade,false,true),8));
                }
                var calls=trial==null?null:trial.trace;
                if(calls!=null&&calls.Length>0){
                    panel.Children.Add(Ui.Gap(Ui.Text("你的函数在这里被调用",14,Ui.Ink,true),5));
                    var trace=Ui.Text(String.Join("\n",calls),13,Ui.Amber,false,true);Ui.Id(trace,"video-calls");panel.Children.Add(trace);
                }else if(row!=null&&error==null)panel.Children.Add(Ui.Text("当前没有可用片段，试试延后出点。",13,Ui.Muted));
                if(!failed&&row!=null&&row.type=="string"&&row.value!=""&&state.Done(videoDraft.id)&&state.solutions[videoDraft.id]==state.Draft(videoDraft)&&film.Length<=200&&film.All(c=>c.title.Length<=90&&!c.title.Contains("\n")&&!c.title.Contains("\r"))){
                    var deliver=Ui.Button("用这版结果去发布检查   →",()=>SendToReview(row.value),"handoff","primary");
                    deliver.Margin=new Thickness(0,14,0,0);panel.Children.Add(deliver);
                }
                if(job!=null){
                    var back=Ui.Button("回到剪辑单",()=>OpenPreview(false),"return-job","on");
                    back.Margin=new Thickness(0,14,0,0);panel.Children.Add(back);
                }
                resultBox.Children.Add(Ui.Card(panel,Ui.Panel,18,10));return;
            }
            panel.Children.Add(Ui.Text(failed?(error==null?"返回值与素材顺序不一致，打开代码检查这组输入。":"请检查上方提示。"):
                previewing?"示例函数生成   ·   改动剪辑单后自动重排":"由你的 buildChapters(clips) 生成",13,Ui.Muted));
            resultBox.Children.Add(Ui.Card(panel,Ui.Panel,18,10));
            if(!failed&&row!=null&&row.type=="string"&&row.value!=""&&film!=null&&film.Length>0)AddDeliveryPanel(row.value);
        }
    }
}
