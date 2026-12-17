using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Zhihuo {
    internal sealed partial class Workshop {
        bool firstCutVisible;

        void LeaveFirstCut(){
            if(state.firstCut==null||!state.firstCut.resume)return;
            state.firstCut.resume=false;Changed();
        }

        void OpenFirstCut(){
            Begin(false,intro:true);current=null;
            if(state.firstCut==null)state.firstCut=new FirstCutDraft();
            var lesson=new FirstCut(course.sampleClips,state.firstCut,()=>{
                // Returning from the editor and writing again starts a new draft.
                // Opening the lesson alone should not change an existing user's landing page.
                if(state.lastProject==null&&state.delivery==null)state.firstCut.resume=true;
                Changed();
            },seconds=>{
                LeaveFirstCut();
                // Work on a copy. An existing course project or sent checklist stays intact.
                previewRows=ExampleClips();sceneIds.Clear();job=null;
                previewRows[0].outSec=(course.sampleClips[0].inSec+seconds).ToString();
                OpenPreview(false,null,true);
            });
            body.MaxWidth=1200;body.Children.Add(lesson);
            Action fit=()=>{
                if(!firstCutVisible||lesson.Parent!=body)return;
                bool small=pageScroll.ActualWidth<900||pageScroll.ActualHeight<530;
                body.Margin=small?new Thickness(14,10,14,10):new Thickness(24,20,24,20);
                lesson.Fit(pageScroll.ActualWidth,pageScroll.ActualHeight,small);
            };
            pageScroll.SizeChanged+=(s,e)=>fit();
            lesson.Loaded+=(s,e)=>fit();
        }
    }

    // A small, independent edit. It never completes a course exercise for the learner.
    internal sealed class FirstCut : StackPanel {
        readonly FirstCutDraft draft;
        readonly Action save;
        readonly TextBox input;
        readonly Button run,carry,reset;
        readonly TextBlock title,task,example,help,feedback,explanation,prefix,enter,reading;
        readonly Border codePanel;
        readonly Grid pair,actions;
        readonly CutPreview preview;
        readonly int original,goal;
        int revision;
        bool running;

        internal FirstCut(Clip[] sample,FirstCutDraft draft,Action save,Action<int> open) {
            this.draft=draft;this.save=save;
            original=(int)(sample[0].outSec-sample[0].inSec);
            goal=original-5;
            if(draft.expression==null||draft.expression.Length>40)draft.expression="";
            if(draft.seconds<=0||draft.seconds>=original||String.IsNullOrWhiteSpace(draft.applied)||
               draft.applied.Length>40){draft.seconds=0;draft.applied="";}

            title=Ui.Text("",29,Ui.Ink,true);Ui.Id(title,"first-title");
            task=Ui.Text("",15,Ui.Muted);
            Children.Add(title);Children.Add(Ui.Gap(task,20));
            pair=Ui.Cols(-.92,18,-1.3);Children.Add(pair);
            var panel=Ui.Stack();
            var label=Ui.Cols(-1,0);
            Ui.Put(label,Ui.Text("写一行 JavaScript",17,Ui.Ink,true),0);
            reset=Ui.Button("重新开始",Reset,"first-reset","quiet");
            reset.FontSize=13;Ui.Put(label,reset,1);panel.Children.Add(label);
            example=Ui.Text("",16,Ui.Ink);Ui.Id(example,"first-example");
            panel.Children.Add(example);
            help=Ui.Text("",13,Ui.Muted);
            panel.Children.Add(help);

            var line=Ui.Cols(0,-1,0);
            prefix=Ui.Text("const 开场秒数 = ",16,Ui.Amber,false,true);
            Ui.Put(line,prefix,0);
            input=Ui.Field(draft.expression,"first-code",Edit);
            input.Foreground=Ui.B(Ui.Jade);input.MaxLength=40;
            // On .NET Framework the highlight also paints over the selected glyphs.
            input.SelectionBrush=Ui.B("#E9963E");input.SelectionOpacity=.32;
            input.IsInactiveSelectionHighlightEnabled=true;
            input.VerticalContentAlignment=VerticalAlignment.Center;
            input.BorderBrush=Ui.B("#B78552");input.Background=Ui.B("#101720");
            input.GotKeyboardFocus+=(s,e)=>input.BorderBrush=Ui.B(Ui.Amber);
            input.LostKeyboardFocus+=(s,e)=>input.BorderBrush=Ui.B("#78614B");
            AutomationProperties.SetName(input,"开场秒数");
            AutomationProperties.SetHelpText(input,"输入算式后按回车运行。");
            input.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Enter){e.Handled=true;Run();}
            };
            Ui.Put(line,input,1);
            Ui.Put(line,Ui.Text(" ;",17,Ui.Muted,false,true),2);
            panel.Children.Add(line);
            actions=Ui.Cols(0,-1);
            run=Ui.Button("▶  运行代码",Run,"first-run","primary");
            Ui.Put(actions,run,0);enter=Ui.Text("或按 Enter 键",13,Ui.Muted);
            enter.Margin=new Thickness(12,0,0,0);Ui.Put(actions,enter,1);
            actions.Margin=new Thickness(0,13,0,6);panel.Children.Add(actions);
            Ui.Rule(panel);
            feedback=Ui.Text("",17,Ui.Amber,true);
            Ui.Id(feedback,"first-feedback");
            AutomationProperties.SetLiveSetting(feedback,AutomationLiveSetting.Polite);
            panel.Children.Add(Ui.Gap(feedback,4));
            explanation=Ui.Text("",14,Ui.Muted);
            Ui.Id(explanation,"first-why");panel.Children.Add(explanation);
            reading=Ui.Text("",14,Ui.Muted);
            reading.Margin=new Thickness(0,12,0,0);
            Ui.Id(reading,"first-reading");panel.Children.Add(reading);
            carry=Ui.Button("带到剪辑单  →",()=>{
                if(!running&&draft.seconds>0&&input.Text==draft.applied)open(draft.seconds);
            },"first-open","on");
            carry.HorizontalAlignment=HorizontalAlignment.Right;
            Ui.Put(actions,carry,1);
            codePanel=Ui.Card(panel,Ui.Panel,22,12);Ui.Put(pair,codePanel,0);
            preview=new CutPreview(sample,goal);Ui.Put(pair,preview,2);
            preview.Compared+=mine=>{
                // Looking at an older frame must not dismiss a newer edit or error.
                if(carry.IsEnabled)Success(mine);
            };
            preview.Show(draft.seconds);
            if(draft.seconds>0&&draft.expression==draft.applied)Success();
            else ExplainEdit();
            Loaded+=(s,e)=>{
                if(!IsLoaded)return;
                input.Focus();Keyboard.Focus(input);
                input.Select(input.Text.Length,0);
            };
            Unloaded+=(s,e)=>{revision++;};
        }

        internal void Fit(double width,double height,bool small){
            pair.ColumnDefinitions[0].Width=new GridLength(width<900?Math.Max(288,width*.43):Math.Min(490,width*.4));
            pair.ColumnDefinitions[1].Width=new GridLength(small?10:18);
            title.FontSize=small?23:29;title.LineHeight=small?33:44;
            task.FontSize=small?13:15;task.LineHeight=small?20:24;
            task.Margin=new Thickness(0,0,0,small?9:20);
            codePanel.Padding=new Thickness(small?12:22);
            example.FontSize=small?14:16;
            example.LineHeight=small?22:25;
            example.Margin=new Thickness(0,small?4:14,0,1);
            help.Margin=new Thickness(0,0,0,small?8:18);
            prefix.FontSize=width<800?13:16;
            input.FontSize=width<800?16:20;
            input.Padding=width<800?new Thickness(4,8,4,8):new Thickness(8,7,8,7);
            feedback.FontSize=small?14:17;
            feedback.LineHeight=small?21:26;
            explanation.FontSize=small?13:14;
            explanation.LineHeight=small?19:22;
            reading.Visibility=small?Visibility.Collapsed:Visibility.Visible;
            actions.Margin=new Thickness(0,small?8:16,0,small?0:10);
            carry.Padding=small?new Thickness(9,7,9,7):new Thickness(14,9,14,9);
            run.Padding=carry.Padding;
            carry.FontSize=run.FontSize=small?13:14;
            preview.Fit(height,small);
        }

        void Edit(string text){
            ++revision;Busy(false);draft.expression=text;save();ExplainEdit();
        }
        void Reset(){
            ++revision;Busy(false);draft.seconds=0;draft.applied="";
            input.Text="";draft.expression="";save();preview.Show(0);ExplainEdit();input.Focus();
        }
        void Busy(bool value){
            running=value;run.IsEnabled=!value;run.Content=value?"运行中…":"▶  运行代码";
        }
        void Message(string headline,string body,string color,bool canOpen=false){
            feedback.Text=headline;feedback.Foreground=Ui.B(color);
            explanation.Text=body;
            reading.Text=canOpen?
                "代码先算出 "+draft.seconds+"，再把这个数存到「开场秒数」里。开场一结束，下一幕的电车就出现了。":
                "等号左边的「开场秒数」是一个名字。你只要写出右边的算式，电脑就会把结果用在这段短片里。";
            carry.Visibility=canOpen?Visibility.Visible:Visibility.Collapsed;
            carry.IsEnabled=canOpen;
            enter.Visibility=canOpen?Visibility.Collapsed:Visibility.Visible;
            preview.MarkPending(!canOpen&&draft.seconds>0);
        }
        void Prompt(string start,string code,string end,string hint){
            example.Inlines.Clear();
            example.Inlines.Add(start);
            if(code.Length>0)example.Inlines.Add(new System.Windows.Documents.Run(code){
                FontFamily=Ui.Mono,FontSize=18,FontWeight=FontWeights.Bold,Foreground=Ui.B(Ui.Jade)});
            example.Inlines.Add(end);
            help.Text=hint;
            AutomationProperties.SetHelpText(input,start+code+end+" "+hint);
        }
        static bool MissingOperand(string expr){
            return expr.Length>0&&"+-*/%(".Contains(expr.Last());
        }
        void ExplainEdit(){
            bool hasEdit=draft.seconds>0;
            title.Text=hasEdit?"试试不同的开场时长":"让电车提前 5 秒出场";
            task.Text=hasEdit?"改动算式，再运行一次。电车什么时候出现，由你写的代码决定。":
                "夜游短片先拍江面，再拍电车。把开场从 "+original+" 秒剪到 "+goal+" 秒，看看同一秒的画面有什么不同。";
            if(draft.seconds==goal)Prompt("再试试 ",original+" - 8","。","改好算式，按回车看电车提前了几秒。");
            else if(hasEdit)Prompt("输入新算式，按回车运行。","","","开场可以是 1 到 "+original+" 之间的整数秒。");
            else Prompt("框里写 ",original+" - 5","，点「运行代码」。","中间的 - 是减号，空格可以省略。");
            if(MissingOperand(Normalize(input.Text))){
                Message("算式还没写完","在末尾补上数字，再按回车。",Ui.Amber);
            }else if(hasEdit){
                Message("代码已修改，等待运行","再点「运行代码」，看看电车从哪一秒出现。",Ui.Amber);
            }else{
                Message("现在看第 "+goal+" 秒","原片里还是江面。等到第 "+original+" 秒，电车才会出现。",Ui.Amber);
            }
        }
        void Success(bool mine=true){
            int earlier=original-draft.seconds;
            bool target=draft.seconds==goal;
            string time=Exercises.Stamp(draft.seconds);
            title.Text="你让电车提前了 "+earlier+" 秒";
            task.Text="在 "+time+" 对比两个版本。原片还是江面，你的版本已经切到了电车。";
            if(target)Prompt("再试试 ",original+" - 8","。","改好算式，按回车看电车提前了几秒。");
            else Prompt("你可以继续改动算式。","","","结果是新的开场时长，单位是秒。");
            carry.Content=mine?"带到剪辑单  →":draft.seconds+" 秒版 → 剪辑单";
            if(!mine){
                Message("原片的开场有 "+original+" 秒","点「我的版本」，看同一秒的电车。",Ui.Amber,true);
                reading.Text="原片保留原来的时长。带到剪辑单的是你写的 "+draft.seconds+" 秒开场。";
                return;
            }
            Message("开场 "+draft.seconds+" 秒   ·   电车提前了 "+earlier+" 秒",target?
                "点「原片」，看看同一秒的江面。":
                "点「带到剪辑单」，找找 "+time+" 的第二章。",Ui.Jade,true);
        }
        void ExplainError(string message,int selectFrom=0){
            Message("再试一下",message,Ui.Red);
            input.Focus();input.Select(selectFrom,input.Text.Length-selectFrom);
        }
        static bool Arithmetic(string expr){
            return expr.Length<=40&&expr.All(c=>"0123456789 +-*/().%".Contains(c))&&
                !expr.Contains("/*")&&!expr.Contains("//");
        }
        static string Normalize(string text){
            // Accept the punctuation produced by common Chinese input methods.
            return new string(text.Select(c=>c>='\uFF01'&&c<='\uFF5E'?(char)(c-0xFEE0):
                "−—–".Contains(c)?'-':c=='×'?'*':c=='÷'?'/':Char.IsWhiteSpace(c)?' ':c).ToArray()).Trim();
        }
        async void Run(){
            if(running)return;
            string source=input.Text,expr=Normalize(source);
            string exampleText=original+" - 5";
            if(expr.Length==0){ExplainError("输入 "+exampleText+"，再按回车。数字之间要有减号。");return;}
            int equals=source.IndexOfAny(new[]{'=','＝'});
            if(equals>=0){
                string left=source.Substring(0,equals).TrimEnd();
                string formula=Normalize(left);
                if(formula.Length>0&&Arithmetic(formula)&&!MissingOperand(formula)){
                    if(formula.Length<=12)Prompt("只保留 ",formula,"。","等号和后面的答案已选中。");
                    else Prompt("只保留算式，答案让电脑算。","","","等号和后面的内容已选中。");
                    ExplainError("按退格键（Backspace），再按回车。",left.Length);
                }else ExplainError("只写算式，不需要等号。比如 "+exampleText+"。");
                return;
            }
            if(!Arithmetic(expr)){
                ExplainError("只写数字和运算符。试试 "+exampleText+"，不用输入“秒”。");return;
            }
            if(MissingOperand(expr)){
                ExplainError("在末尾补上数字，再按回车。",source.Length);return;
            }
            int ticket=++revision;
            Busy(true);Message("正在计算开场时长…","",Ui.Muted);
            var result=await ScriptRunner.Opening(expr);
            if(!IsLoaded||ticket!=revision)return;
            Busy(false);
            var answer=result.rows==null?null:result.rows.FirstOrDefault();
            if(result.error!=null||answer==null||answer.error!=null){
                ExplainError(result.kind=="syntax"?"检查减号两边有没有数字。可以从 "+exampleText+" 开始。":
                    "这次没有算出结果。检查算式，再运行一次。");return;
            }
            int seconds;
            if(answer.type!="number"||!Int32.TryParse(answer.value,NumberStyles.Integer,CultureInfo.InvariantCulture,out seconds)
                ||seconds<1||seconds>original){
                ExplainError("请让结果在 1 到 "+original+" 秒之间，并且是整数。试试 "+exampleText+"。");return;
            }
            if(seconds==original){
                draft.seconds=0;draft.applied="";save();preview.Show(0);
                ExplainEdit();
                Message("开场还是 "+original+" 秒","试试 "+exampleText+"，让电车提前 5 秒出现。",Ui.Amber);return;
            }
            draft.applied=source;draft.seconds=seconds;save();
            preview.Show(seconds);Success();
        }
    }
}
