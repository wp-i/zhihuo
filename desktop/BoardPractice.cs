using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Zhihuo {
    internal sealed partial class Workshop {
        BoardView live,undoBoard;
        string applied;
        TextBlock boardBadge,boardNote;
        StackPanel boardRows,boardFilters;
        TextBox boardField;
        Button boardUndo,boardClear,boardReset;
        FrameworkElement boardActions;
        bool fromDelivery;
        void OpenBoardLab(string id,bool fromReview=false){
            if(BoardStatus(id)=="locked"){ShowMap(id,true);return;}
            Begin(true,false,true);fromDelivery=fromReview&&state.delivery!=null;current=boardCourse.Get(id);
            state.lastProject="board";state.boardLast=id;Changed();
            var l=current;
            var title=Ui.Cols(-1,0);
            var name=Ui.Row();name.Children.Add(Ui.Text(l.name,26,Ui.Ink,true));
            name.Children.Add(Ui.Text("     /    "+l.branch,14,Ui.Muted));Ui.Put(title,name,0);
            if(fromDelivery)Ui.Put(title,Ui.Button("回到发布检查  →",()=>OpenBoardProduct(true,true),"back-review","on"),1);
            else Ui.Put(title,Ui.Text("发布检查单     ·     "+l.minutes+" 分钟",13,Ui.Muted),1);
            body.Children.Add(Ui.Gap(title,15));
            var pane=Ui.Cols(-58,17,-42);var left=Ui.Stack();var right=Ui.Stack();
            Ui.Put(pane,left,0);Ui.Put(pane,right,2);body.Children.Add(pane);
            var notes=Ui.Stack();
            notes.Children.Add(Ui.Gap(Ui.Text(l.brief,15,Ui.Ink),8));
            var links=new WrapPanel();
            var detail=Ui.Stack();
            Action<string,string,StackPanel> info=(label,key,content)=>{
                var b=Ui.Button(label,null,key,"quiet");b.Foreground=Ui.B(Ui.Amber);b.FontSize=13;
                b.Padding=new Thickness(0,3,15,3);
                b.Click+=(s,e)=>{
                    bool close=detail.Children.Contains(content);detail.Children.Clear();
                    if(!close){content.Margin=new Thickness(0,9,0,0);detail.Children.Add(content);}
                };links.Children.Add(b);
            };
            var idea=Ui.Stack();idea.Children.Add(Ui.Gap(Ui.Text(l.idea,14,Ui.Muted),7));
            idea.Children.Add(Ui.Card(Ui.Text(l.snippet,14,Ui.Jade,false,true),Ui.Inset,10,6));
            if(l.id=="board")notes.Children.Add(Ui.Gap(Ui.Card(Ui.Text(l.snippet,13,Ui.Jade,false,true),Ui.Inset,9,6),5));
            else info("▸  "+l.syntax,"concept",idea);
            var example=Ui.Stack();var c=l.cases[0];
            example.Children.Add(Ui.Text(l.Call(c.args),13,Ui.Muted,false,true));
            example.Children.Add(Ui.Text("→  "+Json.Write(c.expected),13,Ui.Jade,false,true));
            info("▸  输入和返回值","example",example);
            var tips=Ui.Stack();tips.Children.Add(Ui.Text(l.hints[0],14,Ui.Muted));
            var more=Ui.Button("再看一条提示",null,"hint-more","quiet");more.HorizontalAlignment=HorizontalAlignment.Left;
            more.Click+=(s,e)=>{tips.Children.Remove(more);tips.Children.Add(Ui.Text(l.hints[1],14,Ui.Muted));};
            tips.Children.Add(more);info("▸  提示","hint",tips);
            var imports=Ui.Stack();
            foreach(var dep in l.deps){
                var helper=boardCourse.Get(dep);
                imports.Children.Add(Ui.Gap(Ui.Text(state.solutions[dep],13,Ui.Jade,false,true),6));
            }
            if(l.deps.Length>0)info("▸  已写的函数","helpers",imports);
            notes.Children.Add(links);notes.Children.Add(detail);
            left.Children.Add(Ui.Gap(Ui.Card(notes,Ui.Panel,15,10),13));
            left.Children.Add(Ui.Gap(EditorPanel(),12));output=Ui.Stack();left.Children.Add(output);
            right.Children.Add(Ui.Gap(BoardPanel(true),12));
            var watch=Ui.Stack();watch.Children.Add(Ui.Gap(Ui.Text("运行时观察",14,Ui.Jade,true),4));
            watch.Children.Add(Ui.Text(!fromDelivery?l.role:"这里用刚才检查单的副本试运行。"+ReviewRole(l.id)+" 通过验收后，回到发布检查就能用上这段代码。",14,Ui.Muted));
            right.Children.Add(Ui.Card(watch,"#142321",15,9,"#29463F"));
            var opened=editor;
            Action resize=()=>{
                if(editor!=opened)return;
                bool narrow=pageScroll.ActualWidth>0&&pageScroll.ActualWidth<946;
                if(narrow&&pane.RowDefinitions.Count==0)for(int i=0;i<2;i++)pane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                Grid.SetColumnSpan(left,narrow?3:1);Grid.SetColumn(right,narrow?0:2);Grid.SetColumnSpan(right,narrow?3:1);
                Grid.SetRow(right,narrow?1:0);right.Margin=new Thickness(0,narrow?12:0,0,0);
                editor.Height=Math.Max(l.id=="board"?222:164,Math.Min(345,pageScroll.ActualHeight-(l.id=="board"?502:425)));
            };
            pageScroll.SizeChanged+=(s,e)=>resize();resize();
            if(opened.Text==l.starter)opened.Select(opened.Document.GetLineByNumber(l.id=="board"?3:2).EndOffset,0);
            opened.Loaded+=(s,e)=>{if(editor==opened)opened.TextArea.Focus();};
            BoardChanged();
        }
        void BoardChanged(){
            if(applied==null&&!busy&&output.Children.Count==0&&boardNote.Text.Length>0)return;
            applied=null;busy=false;output.Children.Clear();undoBoard=null;
            live=ExampleBoard();RenderBoard();
            boardNote.Text="现在可以先试用示例。运行后，清单会改用你写的 "+current.fn+"。";
            boardNote.Foreground=Ui.B(Ui.Muted);
            if(state.Done(current.id)&&HasDraft(current))
                output.Children.Add(Ui.Text("正在修改已通过的练习。再次通过验收后，作品才会用上新代码。",13,Ui.Muted));
        }
        void BoardBusy(bool on){
            busy=on;if(reviewing&&reviewSide!=null)reviewSide.IsEnabled=!on;boardActions.IsEnabled=!on;boardReset.IsEnabled=!on;boardUndo.IsEnabled=!on&&undoBoard!=null;
            boardClear.IsEnabled=!on&&live.tasks.Any(t=>t.done);
            if(inLab){runButton.IsEnabled=verifyButton.IsEnabled=!on;}
        }
        string ReviewRole(string id){
            if(id=="toggle")return "试着切换第一条章节的勾选状态。";
            if(id=="filter")return "选「待办」，已核对的章节应当暂时隐藏。";
            return "编辑追加了「补上封面署名」。输入里多余的首尾空格要清掉。";
        }
        object DemoEvent(string id){
            if(fromDelivery){
                if(id=="toggle")return new{type="toggle",id=1};
                if(id=="filter")return new{type="filter",value="open"};
                return new{type="add",id=Math.Min(state.delivery.list.tasks.Length,199)+1,text="  补上封面署名  "};
            }
            if(id=="toggle")return new{type="toggle",id=2};
            if(id=="filter")return new{type="filter",value="done"};
            return new{type="add",id=3,text="  补上封面署名  "};
        }
        async void BoardRun(bool verify){
            var l=current;int ticket=++revision;string code=editor.Text;
            var checks=verify?l.cases:new[]{l.cases[0]};
            BoardBusy(true);output.Children.Clear();
            output.Children.Add(Ui.Text(verify?"正在检查不同输入…":"正在运行…",14,Ui.Muted));
            var report=await ScriptRunner.Board(boardCourse,state,l,code,checks,ExampleBoard(),DemoEvent(l.id),false);
            if(ticket!=revision)return;
            output.Children.Clear();
            bool valid=Usable(report),passed=valid&&report.rows!=null&&report.rows.Length==checks.Length&&report.rows.All(r=>r.pass);
            if(passed&&verify&&fromDelivery){
                var reference=await ScriptRunner.Board(boardCourse,state,null,null,new Case[0],ExampleBoard(),DemoEvent(l.id),true);
                if(ticket!=revision)return;
                if(!Usable(reference)||Json.Write(reference.board)!=Json.Write(report.board)){
                    valid=passed=false;report.error="这版检查单没有得到预期结果。请检查过滤条件、标题和原任务是否保留。";
                }
            }
            BoardBusy(false);
            if(valid){
                applied=code;live=report.board;undoBoard=null;
                RenderBoard();
                boardNote.Text=fromDelivery?ReviewRole(l.id):l.id=="clean"?"输入  \"  补上封面署名  \"    →    返回  "+Actual(report.rows[0]):
                    l.id=="toggle"?"刚刚点击了「复核章节跳转」。再点一次试试。":
                    l.id=="filter"?"刚刚切到「已完成」。试着切换其他筛选。":"刚刚提交了「补上封面署名」。可以继续操作清单。";
                boardNote.Foreground=Ui.B(Ui.Muted);
            }else{
                applied=null;live=ExampleBoard();RenderBoard();boardNote.Text="这次运行未能更新清单，已保留示例。";boardNote.Foreground=Ui.B(Ui.Red);
            }
            var feedback=Ui.Stack();
            int fail=report.rows==null?-1:Array.FindIndex(report.rows,r=>!r.pass);
            if(fail>=0&&fail<checks.Length){
                var row=report.rows[fail];var test=checks[fail];
                var heading=Ui.Text((verify?report.rows.Count(r=>r.pass)+" / "+checks.Length+" 通过    ·    ":"再试一次    ·    ")+test.label,14,Ui.Red,true);
                Ui.Id(heading,"test-summary");feedback.Children.Add(Ui.Gap(heading,5));
                feedback.Children.Add(Ui.Text(l.Call(test.args),13,Ui.Muted,false,true));
                feedback.Children.Add(Ui.Text("期望   "+Json.Write(test.expected),13,Ui.Jade,false,true));
                string actual=Actual(row)??"没有返回值";
                feedback.Children.Add(Ui.Text("实际   "+(actual.Length>480?actual.Substring(0,480)+"…":actual),13,Ui.Red,false,true));
                if(row.type=="undefined")feedback.Children.Add(Ui.Text("函数没有返回值。检查执行到这里时有没有经过 return。",13,Ui.Muted));
            }else if(!passed){
                var err=Ui.Text(report.error??"返回的清单格式不正确。",14,Ui.Red);Ui.Id(err,"test-summary");feedback.Children.Add(err);
            }else if(verify){
                var locked=boardCourse.lessons.Where(n=>BoardStatus(n.id)=="locked").ToArray();
                state.solutions[l.id]=code;syncRestore();Changed();Flush();
                foreach(var n in locked)if(BoardStatus(n.id)=="ready")newUnlocks.Add(n.id);
                var next=FocusLesson(true);bool done=state.Done("board");
                var row=Ui.Cols(-1,0);
                var status=Ui.Text(checks.Length+" / "+checks.Length+" 通过    ·    "+(done?"清单已完成":l.name+"已点亮"),14,Ui.Jade,true);
                Ui.Id(status,"passed");Ui.Put(row,status,0);
                Ui.Put(row,Ui.Button(done?(fromDelivery?"回到发布检查  →":"打开我的清单  →"):"下一步 · "+next.name+"  →",()=>{if(done)OpenBoardProduct(fromDelivery,fromDelivery);else OpenBoardLab(next.id,fromDelivery);},"next","primary"),1);
                feedback.Children.Add(row);
            }else{
                var status=Ui.Text("示例通过。试试右侧的操作，或验收更多输入。",14,Ui.Jade);
                Ui.Id(status,"trial-ok");feedback.Children.Add(status);
            }
            if(report.logs!=null&&report.logs.Length>0)feedback.Children.Add(Ui.Text(String.Join("\n",report.logs),12,Ui.Muted,false,true));
            output.Children.Add(Ui.Card(feedback,passed?"#162823":"#2D2123",13,8,passed?"#315045":"#553839"));
        }
    }
}
