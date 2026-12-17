using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Zhihuo {
    internal sealed partial class Workshop {
        readonly Course boardCourse=Json.Read<Course>(Program.Text("course.board.json"));
        bool boardActive,boardSample,atHome;
        string BoardStatus(string id) {
            return state.Done(id)?"done":boardCourse.Get(id).deps.All(state.Done)?"ready":"locked";
        }
        string NodeStatus(string id){return boardActive?BoardStatus(id):Status(id);}
        string BoardFocus(){return boardActive&&current!=null&&boardCourse.lessons.Contains(current)?current.id:FocusLesson(true).id;}
        bool HasDraft(Lesson l) {
            return state.Draft(l)!=(state.Done(l.id)?state.solutions[l.id]:l.starter);
        }
        Lesson FocusLesson(bool board) {
            var list=(board?boardCourse:course).lessons;
            var last=list.FirstOrDefault(l=>l.id==(board?state.boardLast:state.lastLab))??list[0];
            Func<Lesson,bool> ready=l=>(board?BoardStatus(l.id):Status(l.id))=="ready";
            if(HasDraft(last)&&(ready(last)||state.Done(last.id)))return last;
            var draft=list.FirstOrDefault(l=>ready(l)&&HasDraft(l));
            if(draft!=null)return draft;
            if(ready(last))return last;
            return list.FirstOrDefault(l=>ready(l)&&l.deps.Contains(last.id))??list.FirstOrDefault(ready)??list.Last();
        }
        void ShowHome() {
            LeaveFirstCut();
            Begin(false,false,false,true);current=null;
            body.MaxWidth=1190;
            bool recentBoard=state.lastProject=="board";
            var heading=Ui.Stack();
            heading.Children.Add(Ui.Text("交付一支夜游短片",28,Ui.Ink,true));
            string brief="开场要缩短 5 秒。重新编排章节，核对每个跳转点，最后交出可复制的视频简介。";
            if(state.delivery!=null){
                int left=state.delivery.list.tasks.Count(t=>!t.done);
                brief=left>0?"上次送检的版本还有 "+left+" 项待核对，检查单和发布稿已经保留。":"所有跳转位置都已核对。可以复制发布稿，也可以回到剪辑单继续修改。";
            }
            heading.Children.Add(Ui.Text(brief,14,Ui.Muted));
            var lead=Ui.Cols(-1,0,0);
            var firstLine=Ui.Button("第一行代码",OpenFirstCut,"home-first-cut","quiet");
            firstLine.Margin=new Thickness(8,0,10,0);firstLine.VerticalAlignment=VerticalAlignment.Center;
            Ui.Put(lead,firstLine,1);
            var jump=Ui.Button(state.delivery==null?"体验完整交付   →":"继续发布检查   →",()=>{
                if(state.delivery==null)OpenPreview();else OpenBoardProduct(true,true);
            },"home-delivery","primary");jump.VerticalAlignment=VerticalAlignment.Center;
            Ui.Put(lead,heading,0);Ui.Put(lead,jump,2);body.Children.Add(Ui.Gap(lead,20));
            var grid=Ui.Cols(-1,20,-1);body.Children.Add(grid);
            var first=ProjectCard(false,!recentBoard);
            var second=ProjectCard(true,recentBoard);
            Ui.Put(grid,first,0);Ui.Put(grid,second,2);
            Action resize=()=>{
                if(!atHome)return;
                bool narrow=pageScroll.ActualWidth>0&&pageScroll.ActualWidth<898;
                if(narrow&&grid.RowDefinitions.Count==0){
                    for(int i=0;i<2;i++)grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                }
                Grid.SetColumnSpan(first,narrow?3:1);Grid.SetColumn(second,narrow?0:2);
                Grid.SetColumnSpan(second,narrow?3:1);Grid.SetRow(second,narrow?1:0);
                second.Margin=new Thickness(0,narrow?16:0,0,0);
                foreach(var card in new[]{first,second}){
                    var art=(FrameworkElement)((Button)((StackPanel)card.Child).Children[0]).Content;
                    art.Height=narrow?164:Math.Max(154,Math.Min(258,pageScroll.ActualHeight-436));
                }
            };
            pageScroll.SizeChanged+=(s,e)=>{if(s==pageScroll)resize();};resize();
        }
        Border ProjectCard(bool board,bool featured) {
            string id=board?"board":"chapters";
            var lessons=(board?boardCourse:course).lessons;
            int count=lessons.Count(l=>state.Done(l.id));
            bool complete=state.Done(id);
            var next=FocusLesson(board);
            bool draft=HasDraft(next);
            string accent=board?Ui.Jade:Ui.Amber;
            Action product=()=>{if(board)OpenBoardProduct(!complete||state.delivery!=null,state.delivery!=null);else if(complete)OpenProduct();else OpenPreview();};
            var card=Ui.Stack();
            var cover=Ui.Button("",product,"home-cover-"+id,"quiet");
            cover.Padding=new Thickness(0);cover.BorderThickness=new Thickness(0);cover.VerticalContentAlignment=VerticalAlignment.Stretch;
            cover.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            if(board)cover.Content=new CoverArt(true,state.delivery){Height=154};
            else{var shot=new NightShot{Height=154};shot.Seek(1,4);cover.Content=shot;}
            cover.ToolTip=complete?"打开我的作品":"用样例试试这个作品";
            System.Windows.Automation.AutomationProperties.SetName(cover,(complete?"打开":"试用")+(board?"发布检查单":"视频章节生成器"));
            card.Children.Add(cover);
            var details=Ui.Stack();details.Margin=new Thickness(23,18,23,22);card.Children.Add(details);
            var title=Ui.Cols(-1,0);
            Ui.Put(title,Ui.Text(board?"02   发布检查单":"01   章节生成器",22,Ui.Ink,true),0);
            var countText=Ui.Text(count+" / "+lessons.Length+"  已完成",13,accent,true);
            Ui.Id(countText,"home-progress-"+id);Ui.Put(title,countText,1);details.Children.Add(Ui.Gap(title,7));
            var desc=Ui.Text(board?"接收第一步的章节，按画面核对跳转。写出添加、勾选和筛选逻辑，让漏掉的任务一眼可见。":"把素材的入点和出点换算成章节时间。点一下目录，确认播放位置落在对的画面上。",14,Ui.Muted);
            desc.MinHeight=46;details.Children.Add(Ui.Gap(desc,15));
            var steps=Ui.Cols(lessons.Select(l=>-1.0).ToArray());
            for(int i=0;i<lessons.Length;i++){
                var bar=new Border{Height=4,Background=Ui.B(i<count?accent:Ui.Edge),CornerRadius=new CornerRadius(2),Margin=new Thickness(0,0,4,0)};
                Ui.Put(steps,bar,i);
            }
            details.Children.Add(Ui.Gap(steps,16));
            var line=Ui.Cols(-1,0);
            string label=complete&&!draft?"已完成  ·  "+(board?"打开我的待办":"打开我的章节"):((draft?"草稿":count==0?"起点":"下一步")+"   "+next.name);
            Ui.Put(line,Ui.Text(label,15,Ui.Ink,true),0);
            if(!complete||draft)Ui.Put(line,Ui.Text(next.minutes+" 分钟",13,Ui.Dim),1);
            details.Children.Add(Ui.Gap(line,18));
            var actions=Ui.Cols(0,8,0,-1,0);
            Ui.Put(actions,Ui.Button(complete&&!draft?"打开作品  →":draft||count>0?"继续写  →":"开始写  →",()=>{
                if(complete&&!draft){if(board)OpenBoardProduct(false);else product();}else if(board)OpenBoardLab(next.id,state.delivery!=null);else OpenLab(next.id);
            },"home-start-"+id,featured?"primary":"default"),0);
            Ui.Put(actions,Ui.Button("技能树",()=>ShowMap(board?next.id:state.selected,board),"home-map-"+id,"quiet"),2);
            if(!complete||draft)Ui.Put(actions,Ui.Button(complete?"我的作品":"先试用  ↗",product,"home-try-"+id,"quiet"),4);
            details.Children.Add(actions);
            return Ui.Card(card,Ui.Panel,0,11);
        }
        Border BoardDetails(Lesson l) {
            var p=Ui.Stack();string status=BoardStatus(l.id);
            p.Children.Add(Ui.Gap(Ui.Text(l.branch+"   /   "+l.minutes+" 分钟",13,Ui.Jade),8));
            p.Children.Add(Ui.Gap(Ui.Text(l.name,23,Ui.Ink,true),10));
            p.Children.Add(Ui.Gap(Ui.Text(l.signature,14,Ui.Amber,false,true),7));
            p.Children.Add(Ui.Text(l.brief,14,Ui.Muted));
            Ui.Rule(p);
            if(status=="locked"){
                p.Children.Add(Ui.Gap(Ui.Text("先完成这些练习",14,Ui.Ink,true),5));
                foreach(var dep in l.deps.Where(d=>!state.Done(d))){
                    var node=boardCourse.Get(dep);
                    p.Children.Add(Ui.Gap(Ui.Button(node.name+"  →",()=>ChooseNode(node.id),"prereq-"+dep,"quiet"),6));
                }
            }else{
                p.Children.Add(Ui.Gap(Ui.Text(l.role,14,Ui.Muted),14));
                p.Children.Add(Ui.Button(HasDraft(l)?"继续写  →":status=="done"?"查看代码  →":"开始写  →",()=>OpenBoardLab(l.id),"open-"+l.id,"primary"));
            }
            var scroll=Ui.Scroll(p);scroll.MaxHeight=540;return Ui.Card(scroll,Ui.Panel,20);
        }
    }

    // Vector covers scale with the desktop window, without image or network resources.
    internal sealed class CoverArt : FrameworkElement {
        readonly bool board;
        readonly ReviewPacket saved;
        internal CoverArt(bool board,ReviewPacket delivery=null){this.board=board;saved=delivery;IsHitTestVisible=false;}
        protected override void OnRender(DrawingContext dc) {
            double w=ActualWidth,h=ActualHeight;if(w<10||h<10)return;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h),9,9));
            if(!board)dc.DrawDrawing(NightMap.Landscape(w,h));
            else{
                dc.DrawRectangle(Ui.B("#142E30"),null,new Rect(0,0,w,h));
                for(int x=12;x<w;x+=21)for(int y=12;y<h;y+=21)
                    dc.DrawEllipse(Ui.B("#476DAB99"),null,new Point(x,y),1,1);
                for(int i=0;i<3;i++)dc.DrawEllipse(null,Ui.Pen("#264CB8A1"),new Point(w*.51,h*.54),145+i*37,145+i*37);
            }
            double z=Math.Min(w/420,h/225);
            dc.PushTransform(new TranslateTransform((w-420*z)/2,(h-225*z)/2));dc.PushTransform(new ScaleTransform(z,z));
            if(board){
                dc.PushTransform(new RotateTransform(-7,210,110));
                dc.DrawRoundedRectangle(Ui.B("#496F67"),null,new Rect(89,35,242,158),10,10);dc.Pop();
                dc.DrawRoundedRectangle(Ui.B("#F4ECDC"),null,new Rect(85,29,250,166),11,11);
                Write(dc,"发布前检查",106,46,16,"#193D38",true);
                var tasks=saved==null?new[]{new BoardItem{title="核对片名",done=true},new BoardItem{title="复核章节跳转"},new BoardItem{title="补上封面署名"}}:saved.list.tasks;
                Write(dc,tasks.Count(t=>t.done)+" / "+tasks.Length,257,48,13,"#427064",false);
                for(int i=0;i<Math.Min(3,tasks.Length);i++){
                    double y=84+34*i;
                    bool done=tasks[i].done;
                    dc.DrawRoundedRectangle(done?Ui.B("#277763"):null,Ui.Pen(done?"#277763":"#74948A",1.4),new Rect(107,y,16,16),4,4);
                    string name=tasks[i].title;
                    if(name.Length>13)name=name.Substring(0,Char.IsHighSurrogate(name[11])?11:12)+"…";
                    if(name.Length>0)Write(dc,name,135,y-3,14,done?"#83918A":"#2D4641",false);
                    if(!done)continue;
                    dc.DrawLine(Ui.Pen("#F0F8EF",1.8),new Point(110,y+8),new Point(114,y+12));dc.DrawLine(Ui.Pen("#F0F8EF",1.8),new Point(114,y+12),new Point(120,y+4));
                }
                dc.DrawEllipse(Ui.B("#8FD9B3"),Ui.Pen("#193D38",2),new Point(327,163),23,23);
                dc.DrawLine(Ui.Pen("#183F35",2),new Point(318,163),new Point(336,163));dc.DrawLine(Ui.Pen("#183F35",2),new Point(327,154),new Point(327,172));
            }else{
                dc.DrawEllipse(Ui.B("#24FFDBA3"),null,new Point(296,72),46,46);
                dc.DrawEllipse(Ui.B("#FFDFAB"),null,new Point(296,72),31,31);
                dc.DrawRoundedRectangle(Ui.B("#CF111D29"),Ui.Pen("#804F6B7F"),new Rect(58,39,186,117),9,9);
                string[] names={"开场","街头漫步","片尾"};
                string[] times={"00:00","00:23","01:28"};
                for(int i=0;i<3;i++){
                    Write(dc,times[i],77,59+i*29,16,Ui.Amber,true);
                    Write(dc,names[i],145,57+i*29,14,Ui.Ink,false);
                }
                for(int i=0;i<3;i++)dc.DrawRoundedRectangle(Ui.B(i==1?"#E0AE74":"#90BCD4"),null,new Rect(new[]{58,138,301}[i],181,new[]{75,158,60}[i],5),2,2);
                dc.DrawLine(Ui.Pen("#FFF3D1",2),new Point(193,174),new Point(193,193));
            }
            dc.Pop();dc.Pop();dc.Pop();
        }
        static void Write(DrawingContext dc,string text,double x,double y,double size,string color,bool bold){
            var font=new Typeface(text[0]<128?Ui.Mono:Ui.Sans,FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
            dc.DrawText(new FormattedText(text,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,font,size,Ui.B(color),1.0),new Point(x,y));
        }
    }
}
