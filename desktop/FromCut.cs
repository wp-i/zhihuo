using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Zhihuo {
    internal sealed partial class Workshop {
        readonly Dictionary<ClipInput,int> sceneIds=new Dictionary<ClipInput,int>();
        Case job;
        string[] jobFields;

        void AddDeliveryPanel(string text){
            var summary=Ui.Stack();
            var changes=new List<string>();
            long oldJump=-1,newJump=0;string changedTitle=null;
            long oldLength=0;
            var before=new Dictionary<string,long>();
            foreach(var c in course.sampleClips){
                before[c.title]=oldLength;oldLength+=Exercises.Length(c.inSec,c.outSec);
            }
            for(int i=0;i<film.Length;i++){
                long was;
                if(before.TryGetValue(film[i].title,out was)&&was!=offsets[i]){
                    changes.Add(film[i].title+"     "+Exercises.Stamp(was)+"  →  "+Exercises.Stamp(offsets[i]));
                    if(oldJump<0&&was<filmLength){oldJump=was;newJump=offsets[i];changedTitle=film[i].title;}
                }
            }
            bool same=course.sampleClips.Length==film.Length&&course.sampleClips.Select((c,i)=>c.title==film[i].title&&c.inSec==film[i].inSec&&c.outSec==film[i].outSec).All(x=>x);
            var diff=filmLength-oldLength;
            string info=same&&previewing?"剪辑要求   /   开场缩短 5 秒":"与样片相比   ·   "+(diff==0?"总时长不变":diff<0?"缩短 "+(-diff)+" 秒":"增加 "+diff+" 秒");
            summary.Children.Add(Ui.Gap(Ui.Text(info,15,Ui.Ink,true),6));
            string detail=same&&previewing?"先点「剪短开场 5 秒」，再看哪几条时间需要改。":changes.Count==0?"目前有 "+film.Length+" 个有效章节。核对标题和顺序后再交付。":String.Join("\n",changes);
            var delta=Ui.Text(detail,14,Ui.Amber,false,changes.Count>0);delta.LineHeight=23;Ui.Id(delta,"chapter-deltas");
            summary.Children.Add(Ui.Gap(delta,12));
            if(oldJump>=0)CompareJump(summary,changedTitle,oldJump,newJump);
            int omitted=Clips("chapters").Count-film.Length;
            if(omitted>0)summary.Children.Add(Ui.Gap(Ui.Text("已跳过 "+omitted+" 段。出点早于或等于入点。",13,Ui.Amber)));
            var review=Ui.Button("去发布检查   →",()=>SendToReview(text),"handoff","primary");
            if(film.Length>200||film.Any(c=>c.title.Length>90||c.title.Contains("\n")||c.title.Contains("\r"))){
                review.IsEnabled=false;
                summary.Children.Add(Ui.Gap(Ui.Text("检查单支持最多 200 章，每个标题限一行、90 个字符。",13,Ui.Amber)));
            }
            summary.Children.Add(review);
            if(state.delivery!=null&&state.delivery.list.tasks.Any(t=>t.done)&&Json.Write(state.delivery.clips)!=Json.Write(Clips("chapters")))
                summary.Children.Add(Ui.Text("剪辑单已改动。送检后重新核对各章，保留手动添加的任务。",13,Ui.Muted));
            var card=Ui.Card(summary,Ui.Panel,16,10);card.Margin=new Thickness(0,12,0,12);resultBox.Children.Add(card);
            if(!previewing)return;
            var exercises=Ui.Stack();
            exercises.Children.Add(Ui.Gap(Ui.Text("用这版素材写代码",15,Ui.Ink,true),4));
            exercises.Children.Add(Ui.Gap(Ui.Text("试运行和验收都会用到刚才的剪辑数据。",13,Ui.Muted),9));
            var links=new WrapPanel();
            foreach(var id in new[]{"duration","starts","title","line","pad","stamp"}){
                var n=course.Get(id);
                if(Status(id)=="locked")continue;
                var btn=Ui.Button((state.Done(id)?"✓  ":"")+n.name,()=>OpenJob(id),"learn-"+id);
                btn.Padding=new Thickness(9,6,9,6);btn.FontSize=13;btn.Margin=new Thickness(0,0,7,6);links.Children.Add(btn);
            }
            exercises.Children.Add(links);resultBox.Children.Add(Ui.Card(exercises,"#182329",15,10,"#31444C"));
        }
        void CompareJump(StackPanel panel,string title,long previous,long revised){
            int target=Array.IndexOf(offsets,revised);
            bool missed=target>=0&&target+1<offsets.Length&&previous>=offsets[target+1];
            string impact=missed?"会直接错过这一章":previous>revised?"会跳过开头 "+(previous-revised)+" 秒":"还要等 "+(revised-previous)+" 秒才切入";
            var message=Ui.Text("点原链接看「"+title+"」，"+impact+"。",13,Ui.Muted);
            Ui.Id(message,"jump-impact");panel.Children.Add(Ui.Gap(message,7));
            var compare=Ui.Cols(-1,8,-1);
            var old=Ui.Button("原链接   "+Exercises.Stamp(previous),()=>{StopFilm();SeekFilm(previous,true);},"jump-old");
            var fresh=Ui.Button("新链接   "+Exercises.Stamp(revised),()=>{StopFilm();SeekFilm(revised,true);},"jump-new","on");
            old.Padding=fresh.Padding=new Thickness(6,5,6,5);
            Ui.Put(compare,old,0);Ui.Put(compare,fresh,2);panel.Children.Add(Ui.Gap(compare,10));
        }
        void ShowDraftMiss(StackPanel panel,string value){
            if(film==null||film.Length==0||String.IsNullOrEmpty(value))return;
            var lines=value.Split('\n');
            for(int i=0;i<Math.Min(film.Length,lines.Length);i++){
                var stamp=lines[i].Split(' ')[0].Split(':');
                if(stamp.Length<2||stamp.Length>3)continue;
                long time=0;
                foreach(string part in stamp){
                    long v;
                    if(!long.TryParse(part,out v)||v<0||v>9007199254740991L||time>(9007199254740991L-v)/60)return;
                    time=time*60+v;
                }
                if(time==offsets[i])continue;
                if(time>=filmLength){
                    panel.Children.Add(Ui.Gap(Ui.Text("「"+film[i].title+"」的跳转时间已超出成片。",14,Ui.Red)));return;
                }
                CompareJump(panel,film[i].title,time,offsets[i]);return;
            }
        }
        void OpenJob(string id){
            int i=Math.Min(film.Length-1,highlightedClip);
            string where="「"+film[i].title+"」";
            var item=new Dictionary<string,object>{{"title",film[i].title}};
            string label=Exercises.Stamp(offsets[i]);
            object[] args;
            string note;
            switch(id){
                case "duration":
                    args=new object[]{film[0].inSec,film[0].outSec};
                    note="第一段「"+film[0].title+"」从第 "+film[0].inSec+" 秒剪到第 "+film[0].outSec+" 秒。"+(film.Length>1?"第二章要从第几秒跳入？":"成片保留了多少秒？");break;
                case "starts":
                    args=new object[]{previewRows.Select(c=>new[]{long.Parse(c.inSec),long.Parse(c.outSec)}).ToArray()};
                    note="剪辑单上的每一段都要重新定位。先算出它们在成片里的起点，才知道跳转链接要改到哪里。";break;
                case "title":args=new object[]{item};note="从当前镜头的素材卡里读出"+where+"，用它做章节名。";break;
                case "line":args=new object[]{label,item};note="把当前跳转位置和标题排成一行，放进简介。目标是「"+label+" "+film[i].title+"」。";break;
                case "pad":args=new object[]{offsets[i]/60%60};note=where+"开始时，分钟这一栏是 "+offsets[i]/60%60+"。把它排成两位，和其他章节对齐。";break;
                default:args=new object[]{offsets[i]};note=where+"从成片第 "+offsets[i]+" 秒开始。生成能贴进简介的时间标记。";break;
            }
            OpenLab(id,new Case{args=args,expected=Exercises.Expected(id,args),label="这版剪辑单",explain=note});
        }
    }
}
