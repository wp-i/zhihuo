using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;

namespace Zhihuo {
    internal sealed partial class Workshop {
        BoardView ExampleBoard(){
            if(inLab&&fromDelivery){
                var copy=state.delivery.list.tasks.Take(199).Select(t=>new BoardItem{id=t.id,title=t.title,done=t.done}).ToArray();
                return new BoardView{tasks=copy,visible=copy};
            }
            var tasks=new[]{new BoardItem{id=1,title="核对片名",done=true},new BoardItem{id=2,title="复核章节跳转"}};
            return new BoardView{tasks=tasks,visible=tasks};
        }
        static bool Usable(Report r){
            return r!=null&&r.error==null&&r.board!=null&&r.board.Valid()&&r.board.visible!=null&&
                r.board.visible.All(t=>t!=null&&r.board.tasks.Any(x=>x.id==t.id&&x.done==t.done&&x.title==t.title));
        }
        void OpenBoardProduct(bool sample,bool review=false){
            if(!sample&&!state.Done("board")){ShowMap(FocusLesson(true).id,true);return;}
            Begin(false,true,true);current=FocusLesson(true);boardSample=sample;
            reviewing=review&&state.delivery!=null;
            if(reviewing){OpenReview();return;}
            if(!sample){state.lastProject="board";Changed();}
            body.MaxWidth=790;
            var h=Ui.Cols(-1,0);Ui.Put(h,Ui.Text(sample?"试用发布检查单":"我的清单",28,Ui.Ink,true),0);
            Ui.Put(h,Ui.Button(sample?"开始写 · "+current.name+"  →":"查看代码",()=>OpenBoardLab(sample?current.id:"board"),"product-code",sample?"primary":"default"),1);
            body.Children.Add(Ui.Gap(h,14));
            body.Children.Add(BoardPanel(false));
            body.Children.Add(Ui.Gap(Ui.Text(sample?"  试试追加「补上封面署名」，只看待办，再勾掉已核对的项目。试用数据随离开清空。":"  清单保存在本机。编辑草稿时，作品会继续使用上次通过的代码。",13,Ui.Dim),6));
            if(!sample)BoardAction(null);
        }
        Border BoardPanel(bool practice){
            applied=null;undoBoard=null;live=practice||boardSample?ExampleBoard():state.myBoard;
            if(reviewing){
                live=state.delivery.list;
                live.visible=live.tasks.Where(t=>live.filter=="all"||t.done==(live.filter=="done")).ToArray();
            }
            var p=Ui.Stack();
            var head=Ui.Cols(-1,0,0);
            var heading=Ui.Row();heading.Children.Add(Ui.Glyph("check",20,Ui.Jade));
            heading.Children.Add(Ui.Text(practice||boardSample?"  发布前检查":"  待办事项",18,Ui.Ink,true));Ui.Put(head,heading,0);
            boardUndo=Ui.Button("撤销",()=>{if(undoBoard==null||busy)return;live=undoBoard;undoBoard=null;SaveBoard();RenderBoard();Note("已撤销上次操作。");},"board-undo","quiet");
            Ui.Put(head,boardUndo,1);
            boardReset=Ui.Button("重置样例",()=>{if(busy||reviewing)return;undoBoard=null;boardField.Clear();live=ExampleBoard();if(applied==null){RenderBoard();Note("已重置样例。");}else BoardAction(null);},"board-reset","quiet");
            boardReset.Visibility=!reviewing&&(practice||boardSample)?Visibility.Visible:Visibility.Collapsed;Ui.Put(head,boardReset,2);
            p.Children.Add(Ui.Gap(head,5));
            boardBadge=Ui.Text("",13,Ui.Jade);Ui.Id(boardBadge,"board-status");p.Children.Add(Ui.Gap(boardBadge,15));
            var actions=Ui.Stack();boardActions=actions;
            var input=Ui.Cols(-1,8,0);
            boardField=Ui.Field("","board-entry",v=>{},false);boardField.MaxLength=120;boardField.ToolTip="输入任务，按 Enter 添加";
            AutomationProperties.SetName(boardField,"添加新任务");
            var layer=new Grid();layer.Children.Add(boardField);
            var prompt=Ui.Text(reviewing?"临时加项，例如补上封面署名":"写一条任务，按 Enter 添加",13,Ui.Dim);prompt.Margin=new Thickness(11,0,4,0);prompt.IsHitTestVisible=false;
            layer.Children.Add(prompt);boardField.TextChanged+=(s,e)=>prompt.Visibility=boardField.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            Action add=()=>{
                if(busy)return;
                if(live.tasks.Length>=200){Note(reviewing?"检查单最多容纳 200 项。":"已达到 200 项上限，请先清理已完成的任务。",true);return;}
                int id=live.tasks.Select(t=>t.id).DefaultIfEmpty(0).Max()+1;
                if(id>1000000)id=Enumerable.Range(1,201).First(i=>live.tasks.All(t=>t.id!=i));
                BoardAction(new{type="add",text=boardField.Text,id=id},true);
            };
            boardField.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;add();}};
            Ui.Put(input,layer,0);Ui.Put(input,Ui.Button("添加",add,"board-add"),2);actions.Children.Add(Ui.Gap(input,14));
            boardFilters=Ui.Row();actions.Children.Add(Ui.Gap(boardFilters,9));
            boardRows=Ui.Stack();var scroll=Ui.Scroll(boardRows);scroll.MaxHeight=practice?222:342;scroll.MinHeight=104;actions.Children.Add(scroll);
            boardClear=Ui.Button("清理已完成",()=>{
                if(busy||reviewing||!live.tasks.Any(t=>t.done))return;
                var kept=live.tasks.Where(t=>!t.done).ToArray();
                BoardAction(null,false,new BoardView{tasks=kept,filter=live.filter});
            },"board-clear","quiet");
            boardClear.HorizontalAlignment=HorizontalAlignment.Left;boardClear.Visibility=practice||boardSample?Visibility.Collapsed:Visibility.Visible;
            actions.Children.Add(boardClear);p.Children.Add(actions);
            Ui.Rule(p);
            boardNote=Ui.Text(practice?"":"点击任务可以勾选或取消勾选。",13,Ui.Muted);Ui.Id(boardNote,"board-note");
            p.Children.Add(boardNote);RenderBoard();
            return Ui.Card(p,"#172426",18,11,"#334B49");
        }
        void Note(string message,bool warning=false){
            boardNote.Text=message;boardNote.Foreground=Ui.B(warning?Ui.Red:Ui.Muted);
        }
        void RenderBoard(){
            BoardBusy(false);
            int learned=boardCourse.lessons.Count(l=>state.Done(l.id));
            boardBadge.Text=reviewing?"已带入 "+state.delivery.text.Split('\n').Length+" 章    ·    "+(learned==0?"示例代码":learned+" 个操作使用你写的函数"):inLab?(applied==null?"示例代码":"正在使用你的 "+current.fn):boardSample?"示例代码":"运行中   ·   已接入 5 个函数";
            boardBadge.Foreground=Ui.B(inLab&&applied==null||!inLab&&boardSample?Ui.Muted:Ui.Jade);
            RefreshReview();
            boardFilters.Children.Clear();
            foreach(string key in new[]{"all","open","done"}){
                int n=live.tasks.Count(t=>key=="all"||t.done==(key=="done"));
                var btn=Ui.Button((key=="all"?"全部":key=="done"?"已完成":"待办")+"  "+n,()=>BoardAction(new{type="filter",value=key}),"board-"+key,live.filter==key?"on":"quiet");
                btn.Padding=new Thickness(9,5,9,5);btn.FontSize=13;boardFilters.Children.Add(btn);
            }
            boardRows.Children.Clear();
            if(live.visible==null)return;
            if(live.visible.Length==0){
                var none=Ui.Text(live.tasks.Length==0?"写下今天要做的第一件事。":live.filter=="done"?"还没有完成的任务。":"这里没有待办任务。",14,Ui.Muted);
                none.Margin=new Thickness(8,22,0,0);Ui.Id(none,"board-empty");boardRows.Children.Add(none);
            }
            foreach(var item in live.visible){
                var t=item;var row=Ui.Cols(26,-1);
                var mark=Ui.Text(t.done?"✓":"",14,"#133E31",true);mark.HorizontalAlignment=HorizontalAlignment.Center;
                var box=Ui.Card(mark,t.done?Ui.Jade:"#162322",0,5,t.done?Ui.Jade:"#6E8B87");box.Height=19;box.Width=19;box.HorizontalAlignment=HorizontalAlignment.Left;
                Ui.Put(row,box,0);
                var title=Ui.Text(t.title,15,t.done?"#93A7A3":Ui.Ink);if(t.done)title.TextDecorations=TextDecorations.Strikethrough;
                Ui.Id(title,"task-title-"+t.id);Ui.Put(row,title,1);
                var toggle=Ui.Button("",()=>BoardAction(new{type="toggle",id=t.id}),"task-"+t.id,"quiet");
                toggle.Padding=new Thickness(9,10,9,10);toggle.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                toggle.Content=row;toggle.Background=Ui.B("#1C3030");
                AutomationProperties.SetName(toggle,(t.done?"已完成，":"待办，")+t.title);
                if(reviewing&&t.id<=state.delivery.text.Split('\n').Length){
                    var line=Ui.Cols(-1,6,0);
                    var jump=Ui.Button("看画面",()=>{reviewIndex=t.id-1;RenderBoard();},"inspect-"+t.id,reviewIndex==t.id-1?"on":"quiet");
                    jump.FontSize=13;jump.Padding=new Thickness(10,4,10,4);
                    Ui.Put(line,toggle,0);Ui.Put(line,jump,2);boardRows.Children.Add(Ui.Gap(line,5));
                }else boardRows.Children.Add(Ui.Gap(toggle,5));
            }
        }
        void SaveBoard(){
            if(reviewing){
                state.delivery.list=new BoardView{tasks=live.tasks,filter=live.filter};Changed();Flush();return;
            }
            if(inLab||boardSample)return;
            state.myBoard=new BoardView{tasks=live.tasks,filter=live.filter};Changed();Flush();
        }
        async void BoardAction(object action,bool add=false,BoardView replacement=null){
            if(busy)return;
            int ticket=++revision;bool own=!inLab&&(!boardSample||reviewing);
            bool sample=inLab?applied==null:boardSample&&!reviewing;
            BoardBusy(true);
            var model=replacement??live;
            var report=await ScriptRunner.Board(boardCourse,state,inLab&&!sample?current:null,applied,new Case[0],model,action,sample);
            if(ticket!=revision)return;
            if(!Usable(report)){BoardBusy(false);Note(report.error??"清单格式不正确，保留了原来的内容。",true);return;}
            var updated=report.board;
            if(own&&(!reviewing||boardCourse.lessons.Any(l=>state.Done(l.id)))&&(action!=null||replacement!=null)){
                // A passed function can still fail on novel inputs. Never discard personal
                // tasks when a student implementation returns an unexpected transition.
                var expected=await ScriptRunner.Board(boardCourse,state,null,null,new Case[0],model,action,true);
                if(ticket!=revision)return;
                if(!Usable(expected)||Json.Write(expected.board)!=Json.Write(updated)){
                    BoardBusy(false);Note("操作结果与预期不符，原清单已保留。可以回到技能树检查对应函数。",true);return;
                }
            }
            bool changed=Json.Write(live.tasks)!=Json.Write(updated.tasks);
            bool inserted=updated.tasks.Length>live.tasks.Length;
            if(changed)undoBoard=live;
            live=updated;
            if(action!=null||replacement!=null)SaveBoard();
            RenderBoard();
            if(add){
                if(inserted)boardField.Clear();
                boardField.Focus();
                Note(!inserted?(String.IsNullOrWhiteSpace(boardField.Text)?"空标题没有加入清单。":"没有新增任务。检查返回的数组。"):
                    live.filter=="done"?"已添加。切回「全部」即可看到新任务。":"已添加  "+Json.Write(live.tasks.Last().title));
            }else if(replacement!=null)Note("已清理完成项。点「撤销」可以恢复。");
            else Note(reviewing?"还有 "+live.tasks.Count(t=>!t.done)+" 项待检查。":own?"勾选任务后，可以在「已完成」里找到它。":"当前显示 "+live.visible.Length+" 项，共 "+live.tasks.Length+" 项。");
        }
    }
}
