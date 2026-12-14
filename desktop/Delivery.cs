using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;

namespace Zhihuo {
    public sealed class ReviewPacket {
        public List<ClipInput> clips;
        public int[] scenes;
        public BoardView list;
        public string text;
        public string title="江城夜游",credit="";
        public bool preview;
        public bool Valid(){
            if(clips==null||clips.Any(c=>c==null||String.IsNullOrWhiteSpace(c.title))||
                scenes==null||scenes.Length!=clips.Count||scenes.Any(i=>i<0||i>2)||
                list==null||!list.Valid()||String.IsNullOrWhiteSpace(text))return false;
            long time=0;
            var lines=new List<string>();
            foreach(var c in clips){
                long a,b;
                if(!long.TryParse(c.inSec,out a)||!long.TryParse(c.outSec,out b)||a<0||b<0||a>9007199254740991L||b>9007199254740991L)return false;
                if(b<=a)continue;
                if(b-a>9007199254740991L-time)return false;
                lines.Add(Exercises.Stamp(time)+" "+c.title);time+=b-a;
            }
            return text==String.Join("\n",lines)&&list.tasks.Length>=lines.Count&&lines.Count>0
                &&list.tasks.Select((t,i)=>t.id==i+1).All(x=>x)&&clips.All(c=>!c.title.Contains("\n")&&!c.title.Contains("\r"));
        }
    }
    internal sealed partial class Workshop {
        bool reviewing;
        StackPanel reviewSide;
        int reviewIndex;
        static List<ClipInput> CloneRows(List<ClipInput> rows){return Json.Read<List<ClipInput>>(Json.Write(rows));}
        void SendToReview(string text){
            var rows=Clips("chapters");
            var scenes=rows.Select((c,i)=>sceneIds.ContainsKey(c)?sceneIds[c]:i%3).ToArray();
            var old=state.delivery;
            if(old==null||text!=old.text||Json.Write(rows)!=Json.Write(old.clips)||!scenes.SequenceEqual(old.scenes)){
                var tasks=new List<BoardItem>();
                for(int i=0;i<film.Length;i++){
                    string line=Exercises.Stamp(offsets[i])+"  "+film[i].title;
                    tasks.Add(new BoardItem{id=i+1,title=line});
                }
                if(old!=null){
                    int previous=old.text.Split('\n').Length;
                    foreach(var t in old.list.tasks.Skip(previous)){
                        if(tasks.Count==200){
                            MessageBox.Show("新章节和已有附加项合计超过 200 项，原检查单已保留。",Program.Title);return;
                        }
                        tasks.Add(new BoardItem{id=tasks.Count+1,title=t.title,done=t.done});
                    }
                }
                state.delivery=new ReviewPacket{clips=CloneRows(rows),text=text,scenes=scenes,list=new BoardView{tasks=tasks.ToArray()}};
                if(old!=null){state.delivery.title=old.title;state.delivery.credit=old.credit;}
            }
            state.delivery.preview=previewing;Changed();Flush();OpenBoardProduct(true,true);
        }
        void BackToCut(){
            var packet=state.delivery;
            if(!packet.preview&&state.Done("chapters")){OpenProduct();return;}
            previewRows=CloneRows(packet.clips);sceneIds.Clear();job=null;
            for(int i=0;i<previewRows.Count;i++)sceneIds[previewRows[i]]=packet.scenes[i];
            OpenPreview(false);
        }
        void OpenReview(){
            var head=Ui.Cols(-1,0);
            var text=Ui.Stack();text.Children.Add(Ui.Text("夜游短片  /  发布检查",26,Ui.Ink,true));
            text.Children.Add(Ui.Text("点「看画面」核对跳转位置，再勾掉对应项。临时收到的要求也能加入检查单。",14,Ui.Muted));
            Ui.Put(head,text,0);var back=Ui.Button("← 返回剪辑单",BackToCut,"handoff-back");back.VerticalAlignment=VerticalAlignment.Center;Ui.Put(head,back,1);
            body.Children.Add(Ui.Gap(head,15));
            var grid=Ui.Cols(-1.12,16,-1);
            body.Children.Add(grid);reviewIndex=0;
            reviewSide=Ui.Stack();
            var panel=BoardPanel(false);panel.VerticalAlignment=VerticalAlignment.Top;
            Ui.Put(grid,panel,0);Ui.Put(grid,reviewSide,2);
            Action fit=()=>{
                bool small=grid.ActualWidth<825;
                if(small==(grid.RowDefinitions.Count>0))return;
                if(small){
                    grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                    grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                }else grid.RowDefinitions.Clear();
                Grid.SetColumnSpan(panel,small?3:1);
                Grid.SetColumn(reviewSide,small?0:2);Grid.SetColumnSpan(reviewSide,small?3:1);
                Grid.SetRow(reviewSide,small?1:0);reviewSide.Margin=new Thickness(0,small?12:0,0,0);
            };
            grid.SizeChanged+=(s,e)=>{if(reviewSide!=null&&grid.Parent==body)fit();};
            Ui.Id(grid,"delivery-view");
        }
        void RefreshReview(){
            if(!reviewing||reviewSide==null)return;
            reviewSide.Children.Clear();
            var packet=state.delivery;
            string[] lines=packet.text.Split('\n');
            var valid=packet.clips.Select((c,i)=>new{c,i}).Where(x=>long.Parse(x.c.outSec)>long.Parse(x.c.inSec)).ToArray();
            var cut=valid[reviewIndex];
            var p=Ui.Stack();
            var top=Ui.Cols(-1,0);Ui.Put(top,Ui.Text("发布稿",17,Ui.Ink,true),0);
            int done=live.tasks.Count(t=>t.done);bool ready=done==live.tasks.Length&&done>0;
            var status=Ui.Text((ready?"✓  核对完毕":"已核对")+"   "+done+" / "+live.tasks.Length,14,ready?Ui.Jade:Ui.Amber,true);
            Ui.Id(status,"review-count");Ui.Put(top,status,1);p.Children.Add(Ui.Gap(top,12));
            var frame=new NightShot{Height=148};frame.Seek(packet.scenes[cut.i],long.Parse(cut.c.inSec));p.Children.Add(Ui.Gap(frame,7));
            var caption=Ui.Text("示意画面    /    "+lines[reviewIndex],13,Ui.Muted);
            Ui.Id(caption,"review-frame");p.Children.Add(Ui.Gap(caption,14));
            var copy=Ui.Button("",null,"copy-release","primary");
            Action refresh=()=>{
                bool titled=!String.IsNullOrWhiteSpace(packet.title);
                copy.IsEnabled=ready&&!busy&&titled;
                copy.Content=!titled?"请填写片名":ready?"复制发布稿":"还需核对 "+(live.tasks.Length-done)+" 项";
            };
            var form=Ui.Cols(-1.3,9,-1);
            var name=Ui.Stack();name.Children.Add(Ui.Gap(Ui.Text("片名",13,Ui.Muted),3));
            var title=Ui.Field(packet.title,"publish-title",v=>{packet.title=v;Changed();refresh();},false);
            title.MaxLength=100;name.Children.Add(title);Ui.Put(form,name,0);
            var by=Ui.Stack();by.Children.Add(Ui.Gap(Ui.Text("封面署名（选填）",13,Ui.Muted),3));
            var credit=Ui.Field(packet.credit,"publish-credit",v=>{packet.credit=v;Changed();refresh();},false);
            credit.MaxLength=100;by.Children.Add(credit);Ui.Put(form,by,2);
            p.Children.Add(Ui.Gap(form,10));
            var copyText=Ui.Text(packet.text,15,Ui.Jade,false,true);copyText.LineHeight=25;Ui.Id(copyText,"review-text");
            var snippet=Ui.Scroll(copyText);snippet.MaxHeight=155;
            p.Children.Add(Ui.Gap(Ui.Card(snippet,Ui.Inset,12,7),13));
            refresh();
            copy.Click+=(s,e)=>{
                if(busy||!live.tasks.All(t=>t.done)||String.IsNullOrWhiteSpace(packet.title))return;
                string source=String.IsNullOrWhiteSpace(packet.credit)?"":"\n\n封面  "+packet.credit.Trim();
                try{WriteClipboard(packet.title.Trim()+"\n\n"+packet.text+source);copy.Content="✓  已复制发布稿";}
                catch(ExternalException){copy.Content="复制失败，请重试";}
            };
            p.Children.Add(Ui.Gap(copy,7));p.Children.Add(Ui.Text("只复制到剪贴板。检查进度单独保存在本机。",12,Ui.Muted));
            reviewSide.Children.Add(Ui.Card(p,Ui.Panel,17,10));
            var lesson=FocusLesson(true);
            var code=Ui.Button("用代码实现清单操作   /   "+lesson.name+"   ↗",()=>OpenBoardLab(lesson.id,true),"review-code","quiet");
            code.Margin=new Thickness(0,10,0,0);reviewSide.Children.Add(code);
        }
    }
}
