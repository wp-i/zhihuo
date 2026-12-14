using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Zhihuo {
    internal sealed partial class Workshop {
        string NextLesson(string from) {
            var candidates=course.lessons.Where(n=>Status(n.id)=="ready").ToArray();
            var direct=candidates.FirstOrDefault(n=>n.deps.Contains(from));
            if(direct!=null)return direct.id;
            var started=candidates.FirstOrDefault(n=>state.Draft(n)!=n.starter);
            if(started!=null)return started.id;
            return candidates.Length>0?candidates[0].id:"chapters";
        }
        void EnterNode(string id){
            if(boardActive){OpenBoardLab(id,state.delivery!=null);return;}
            if(Status(id)=="locked"){ShowMap(id);return;}
            if(id=="chapters"&&state.Done(id))OpenProduct();else OpenLab(id);
        }
        void ResizeMap(){
            if(mapBody==null||mapBody.Children.Count<2)return;
            bool narrow=ActualWidth>0&&ActualWidth<935;
            var map=(FrameworkElement)mapBody.Children[0];
            var info=(FrameworkElement)mapBody.Children[1];
            if(mapBody.ColumnDefinitions.Count!=(narrow?1:3)){
                mapBody.ColumnDefinitions.Clear();mapBody.RowDefinitions.Clear();
                mapBody.ColumnDefinitions.Add(new ColumnDefinition());
                if(narrow){
                    for(int i=0;i<2;i++)mapBody.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                }else{
                    mapBody.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(18)});
                    mapBody.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(348)});
                }
                Grid.SetColumn(info,narrow?0:2);Grid.SetRow(info,narrow?1:0);
                info.Margin=new Thickness(0,narrow?14:0,0,0);
            }
            map.Height=narrow?442:Double.NaN;
            double available=pageScroll.ActualHeight-body.Margin.Top-body.Margin.Bottom-mapHeading.ActualHeight-18;
            mapBody.Height=narrow?Double.NaN:Math.Max(455,Math.Min(785,Math.Floor(available)));
        }
        void ShowMap(string id,bool board=false) {
            Course project=board?boardCourse:course;
            if(!project.lessons.Any(n=>n.id==id))id=project.lessons[0].id;
            if(!board){state.selected=id;Changed();}
            Begin(false,false,board);
            current=project.Get(id);
            int total=project.lessons.Length,count=project.lessons.Count(n=>state.Done(n.id));
            var head=Ui.Cols(-1,0);
            var titles=Ui.Stack();
            titles.Children.Add(Ui.Gap(Ui.Text(board?"发布检查单":"视频章节生成器",29,Ui.Ink,true),2));
            string subtitle=board?(count==total?"清单已完成。可以直接使用，也可以回来改写任一函数。":"收到临时改动时追加任务，核对后打勾，再筛出发布前的遗漏。"):
                count==0?"从任意亮起的节点开始，为夜游短片写一个章节生成器。":
                count==total?"章节生成器已完成。你可以调整素材，或回到任意一关改写代码。":
                "点亮三条分支，用自己写的函数生成视频章节。";
            titles.Children.Add(Ui.Text(subtitle,14,Ui.Muted));Ui.Put(head,titles,0);
            var action=Ui.Row();
            var progress=Ui.Stack();progress.Width=128;progress.Margin=new Thickness(16,0,18,0);
            var countText=Ui.Text("已点亮    "+count+" / "+total,13,Ui.Muted);
            Ui.Id(countText,"progress-count");progress.Children.Add(Ui.Gap(countText,7));
            var segments=Ui.Cols(Enumerable.Repeat(-1.0,total).ToArray());
            for(int i=0;i<total;i++)Ui.Put(segments,new Border{Height=4,CornerRadius=new CornerRadius(2),Margin=new Thickness(0,0,3,0),Background=Ui.B(i<count?Ui.Jade:Ui.Edge)},i);
            progress.Children.Add(segments);action.Children.Add(progress);
            if(count==0)action.Children.Add(Ui.Button("▷  先试试作品",()=>{if(board)OpenBoardProduct(true);else OpenPreview();},"preview-work"));
            else if(count<total){
                string next=FocusLesson(board).id;
                var resume=Ui.Button("继续练习  →",()=>EnterNode(next),"resume");
                resume.ToolTip=project.Get(next).name;action.Children.Add(resume);
            }else action.Children.Add(Ui.Button("打开作品  →",()=>{if(board)OpenBoardProduct(false);else OpenProduct();},"open-result"));
            Ui.Put(head,action,1);mapHeading=head;body.Children.Add(Ui.Gap(head,16));
            mapBody=new Grid();
            var chart=new DockPanel();
            var legend=Ui.Cols(-1,0);legend.Margin=new Thickness(16,10,16,10);
            var marks=Ui.Row();
            foreach(var entry in new[]{new[]{"◆  可练习",Ui.Amber},new[]{"◆  已点亮",Ui.Jade},new[]{"◇  未解锁",Ui.Muted}}){
                var t=Ui.Text(entry[0],12,entry[1]);t.Margin=new Thickness(0,0,17,0);marks.Children.Add(t);
            }
            Ui.Put(legend,marks,0);Ui.Put(legend,Ui.Text("双击节点进入练习",12,Ui.Dim),1);
            DockPanel.SetDock(legend,Dock.Bottom);chart.Children.Add(legend);
            var skillMap=new SkillMap(project,id,NodeStatus,ChooseNode,EnterNode,newUnlocks);
            chart.Children.Add(skillMap);newUnlocks.Clear();
            var frame=Ui.Card(chart,"#141D26",0,11);
            Ui.Put(mapBody,frame,0);Ui.Put(mapBody,board?BoardDetails(current):Details(current),2);
            body.Children.Add(mapBody);
            pageScroll.SizeChanged+=(s,e)=>{if(s==pageScroll)ResizeMap();};
            head.SizeChanged+=(s,e)=>{if(s==mapHeading)ResizeMap();};
            ResizeMap();
        }
        void ChooseNode(string id) {
            if(mapBody==null)return;
            if(boardActive)current=boardCourse.Get(id);else{state.selected=id;current=course.Get(id);Changed();}
            var chart=(DockPanel)((Border)mapBody.Children[0]).Child;
            chart.Children.OfType<SkillMap>().Single().Select(id);
            var previous=(FrameworkElement)mapBody.Children[1];
            var details=boardActive?BoardDetails(current):Details(current);details.Margin=previous.Margin;
            Grid.SetRow(details,Grid.GetRow(previous));Grid.SetColumn(details,Grid.GetColumn(previous));
            mapBody.Children.RemoveAt(1);mapBody.Children.Add(details);
            if(mapBody.ColumnDefinitions.Count==1)details.BringIntoView();
        }
        Border Details(Lesson l) {
            var status=Status(l.id);
            bool locked=status=="locked",done=status=="done",started=state.Draft(l)!=l.starter;
            var dock=new DockPanel();
            string action=locked?"完成前置练习后解锁":done?(l.id=="chapters"?"打开我的作品  →":"再练一次  →"):started?"继续编写  →":"开始练习  →";
            var enter=Ui.Button(action,()=>EnterNode(l.id),"open-"+l.id,locked?"default":"primary");
            enter.IsEnabled=!locked;enter.Height=43;enter.Margin=new Thickness(0,13,0,0);
            DockPanel.SetDock(enter,Dock.Bottom);dock.Children.Add(enter);
            var info=Ui.Stack();var strip=Ui.Cols(0,-1,0);
            string accent=done?Ui.Jade:locked?Ui.Muted:Ui.Amber;
            Ui.Put(strip,Ui.Glyph(l.symbol,19,accent),0);
            var category=Ui.Text(l.branch,13,accent,true);category.Margin=new Thickness(8,0,0,0);Ui.Put(strip,category,1);
            Ui.Put(strip,Ui.Text(done?"✓  已点亮":locked?"未解锁":started?"草稿已保存":l.minutes+" 分钟",12,done?Ui.Jade:Ui.Muted),2);
            info.Children.Add(Ui.Gap(strip,12));
            info.Children.Add(Ui.Gap(Ui.Text(l.name,25,Ui.Ink,true),7));
            info.Children.Add(Ui.Gap(Ui.Text(l.brief,14,Ui.Muted),13));
            if(l.id!="chapters"){
                var sample=Ui.Stack();var ex=l.cases[l.examples[0]];
                sample.Children.Add(Ui.Gap(Ui.Text(l.Call(ex.args),13,Ui.Ink,false,true),4));
                sample.Children.Add(Ui.Text("→  "+Json.Write(ex.expected),15,Ui.Amber,false,true));
                info.Children.Add(Ui.Gap(Ui.Card(sample,Ui.Inset,12,7),14));
            }
            if(locked){
                var required=l.deps.Where(d=>!state.Done(d)).Select(course.Get).ToArray();
                info.Children.Add(Ui.Gap(Ui.Text("还需完成 "+required.Length+" 项",13,Ui.Ink,true),4));
                foreach(var n in required){
                    var jump=Ui.Button("↗  "+n.name,()=>ChooseNode(n.id),"link-"+n.id,"quiet");
                    jump.HorizontalAlignment=HorizontalAlignment.Left;jump.Foreground=Ui.B(Ui.Amber);info.Children.Add(jump);
                }
                Ui.Rule(info);
            }
            info.Children.Add(Ui.Gap(Ui.Text("在作品中",13,Ui.Ink,true),5));
            info.Children.Add(Ui.Gap(Ui.Text(l.role,14,Ui.Muted),9));
            var demo=new StackPanel{Margin=new Thickness(0,2,0,0)};
            long elapsed=0;
            int focus=l.id=="stamp"||l.id=="starts"?2:l.id=="pad"?0:1;
            for(int i=0;i<course.sampleClips.Length;i++){
                var row=Ui.Cols(67,-1);bool key=i==focus||l.id=="chapters";
                string time=key&&l.id!="title"?Ui.Amber:Ui.Dim;
                string name=key&&(l.lane==0||l.id=="chapters")?Ui.Amber:Ui.Muted;
                Ui.Put(row,Ui.Text(Exercises.Stamp(elapsed),14,time,false,true),0);
                var clip=course.sampleClips[i];elapsed+=Exercises.Length(clip.inSec,clip.outSec);
                Ui.Put(row,Ui.Text(course.sampleClips[i].title,13,name),1);
                demo.Children.Add(Ui.Gap(row,3));
            }
            info.Children.Add(Ui.Card(demo,"#151D25",11,7,"#2E3943"));
            if(!locked&&l.id!="chapters"){
                var next=course.lessons.FirstOrDefault(n=>n.deps.Contains(l.id));
                if(next!=null){
                    var jump=Ui.Button("下一步    "+next.name+"  ↗",()=>ChooseNode(next.id),"link-"+next.id,"quiet");
                    jump.HorizontalAlignment=HorizontalAlignment.Left;jump.Padding=new Thickness(0,12,0,5);info.Children.Add(jump);
                }
            }
            dock.Children.Add(Ui.Scroll(info));
            return Ui.Card(dock,Ui.Panel,20,11);
        }
    }
}
