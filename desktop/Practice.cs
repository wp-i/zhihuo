using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Xml;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

namespace Zhihuo {
    internal sealed partial class Workshop {
        TextEditor editor;
        Action syncRestore;
        Button runButton,verifyButton;
        StackPanel output;
        Report trial,review;
        Case[] reviewCases;
        bool busy,testsTab;
        static IHighlightingDefinition highlighting;

        Grid labLayout;
        FrameworkElement labHeading;
        ScrollViewer briefScroll;
        object expected;

        void ResizeLab(){
            if(labLayout==null||editor==null||briefScroll==null)return;
            double width=ActualWidth>0?ActualWidth:Width;
            labLayout.ColumnDefinitions[0].Width=new GridLength(Math.Max(230,Math.Min(360,width*.30)));
            double available=pageScroll.ActualHeight-body.Margin.Top-body.Margin.Bottom-labHeading.ActualHeight-16;
            double height=Math.Max(475,available);
            briefScroll.MaxHeight=height-38;
            editor.Height=Math.Max(136,Math.Min(410,height-(current.id=="chapters"?510:363)));
        }
        void OpenLab(string id,Case assignment=null) {
            if(Status(id)=="locked"){ShowMap(id);return;}
            current=course.Get(id);state.lastProject="chapters";state.selected=id;state.lastLab=id;Changed();Begin(true);
            job=assignment;
            if(job!=null)jobFields=current.fields.Select((field,i)=>FieldValue(field,job.args[i])).ToArray();
            trial=null;review=null;reviewCases=null;testsTab=false;expected=null;
            var header=Ui.Cols(0,-1,0,0);
            var heading=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
            heading.Children.Add(Ui.Text(current.name,26,Ui.Ink,true));
            heading.Children.Add(Ui.Text("    /    "+current.branch,14,Ui.Muted));
            Ui.Put(header,heading,1);
            var minutes=Ui.Text(current.minutes+" 分钟",13,Ui.Muted);minutes.Margin=new Thickness(7,0,14,0);Ui.Put(header,minutes,2);
            if(id!="chapters"){
                var preview=Ui.Button("用草稿生成章节  ↗",()=>OpenPreview(job==null,id),"try-video","on");
                preview.ToolTip="将当前函数接到夜游短片里，查看调用和结果";
                Ui.Put(header,preview,3);
            }
            labHeading=header;body.Children.Add(Ui.Gap(header,14));
            labLayout=Ui.Cols(345,16,-1);
            Ui.Put(labLayout,Brief(),0);
            var right=Ui.Stack();Ui.Put(labLayout,right,2);body.Children.Add(labLayout);
            right.Children.Add(Ui.Gap(EditorPanel(),13));output=Ui.Stack();
            right.Children.Add(Ui.Card(output,Ui.Panel,15,10));RefreshOutput();
            pageScroll.SizeChanged+=(s,e)=>{if(s==pageScroll)ResizeLab();};
            header.SizeChanged+=(s,e)=>{if(s==labHeading)ResizeLab();};
            ResizeLab();
            var opened=editor;
            if(opened.Text==current.starter){
                var line=opened.Document.GetLineByNumber(2);
                opened.Select(line.EndOffset,0);
            }
            opened.Loaded+=(s,e)=>{if(editor==opened)opened.TextArea.Focus();};
        }
        Border Brief(){
            var l=current;var p=Ui.Stack();
            if(l.id!="chapters"){
                p.Children.Add(Ui.Gap(Ui.Text(job==null?"在短片中的作用":"来自你的剪辑单",15,Ui.Ink,true),5));
                p.Children.Add(Ui.Gap(Ui.Text(job==null?l.role:job.explain,14,Ui.Muted),10));
                if(job!=null){
                    var original=Ui.Button("用剪辑单数据运行",()=>UseExample(job),"job-trial","on");
                    p.Children.Add(Ui.Gap(original,12));
                }
            }else p.Children.Add(Ui.Gap(Ui.Text("作品要求",16,Ui.Ink,true),8));
            p.Children.Add(Ui.Gap(Ui.Text(l.signature,15,Ui.Amber,false,true),8));
            p.Children.Add(Ui.Gap(Ui.Text(l.brief,14,Ui.Ink),6));
            Ui.Rule(p);
            p.Children.Add(Ui.Gap(Ui.Text(l.syntax,15,Ui.Ink,true),8));
            p.Children.Add(Ui.Gap(Ui.Text(l.idea,14,Ui.Muted),11));
            var syntax=Ui.Text(l.snippet,13,"#B4D9C6",false,true);Ui.Id(syntax,"concept-example");
            p.Children.Add(Ui.Gap(Ui.Card(syntax,Ui.Inset,11,6),10));
            if(l.id=="chapters"){
                var example=Ui.Stack();
                example.Children.Add(Ui.Gap(Ui.Text("生成的章节",13,Ui.Muted),5));
                example.Children.Add(Ui.Text((string)l.cases[0].expected,14,Ui.Amber,false,true));
                p.Children.Add(Ui.Gap(Ui.Card(example,Ui.Inset,10,6),8));
            }
            if(l.question!=null){
                AddQuestion(p,l.question);
                Ui.Rule(p);
            }
            var tipArea=Ui.Stack();
            var hint=Ui.Button("查看提示",null,"hint","quiet");
            hint.HorizontalAlignment=HorizontalAlignment.Left;hint.Foreground=Ui.B(Ui.Amber);
            hint.Padding=new Thickness(0,6,4,6);
            int shown=0;
            hint.Click+=(s,e)=>{
                if(shown==l.hints.Length){
                    tipArea.Children.Clear();shown=0;hint.Content="查看提示";return;
                }
                var line=Ui.Text(l.hints[shown],14,Ui.Muted);
                Ui.Id(line,"hint-text-"+shown);tipArea.Children.Add(Ui.Gap(line,8));shown++;
                hint.Content=shown==l.hints.Length?"收起提示":"再看一条提示";
                line.BringIntoView();
            };
            p.Children.Add(tipArea);p.Children.Add(hint);
            var helpers=course.Helpers(l.id,state).ToArray();
            if(helpers.Length>0){
                Ui.Rule(p);var cards=Ui.Stack();
                foreach(var h in helpers){
                    cards.Children.Add(Ui.Gap(Ui.Text(h.signature,12,Ui.Jade,false,true),4));
                    cards.Children.Add(Ui.Gap(Ui.Card(Ui.Text(state.solutions[h.id],12,Ui.Muted,false,true),Ui.Inset,8,5),6));
                }
                AddDisclosure(p,"可调用的函数（"+helpers.Length+"）","helpers",cards);
            }
            string previous=state.OtherDraft(l.id);
            if(previous!=null){
                var archive=Ui.Stack();var code=Ui.Field(previous,"archived-source",v=>{});
                code.IsReadOnly=true;code.AcceptsReturn=true;code.TextWrapping=TextWrapping.Wrap;
                archive.Children.Add(code);AddDisclosure(p,"另一份旧草稿","old-draft",archive);
            }
            briefScroll=Ui.Scroll(p);
            var card=Ui.Card(briefScroll,Ui.Panel,18,10);card.VerticalAlignment=VerticalAlignment.Top;return card;
        }
        static void AddQuestion(StackPanel host,ReadingQuestion question){
            host.Children.Add(Ui.Gap(Ui.Text(question.prompt,13,Ui.Ink,true),8));
            var options=new WrapPanel();
            var message=Ui.Text("",13,Ui.Muted);message.Visibility=Visibility.Collapsed;
            Ui.Id(message,"answer-explained");
            for(int i=0;i<question.answers.Length;i++){
                int index=i;
                var option=Ui.Button(question.answers[i],null,"answer-"+i);
                option.FontSize=13;option.Padding=new Thickness(11,5,11,5);
                option.Margin=new Thickness(0,0,8,5);
                option.Click+=(s,e)=>{
                    foreach(Button item in options.Children){
                        item.BorderBrush=Ui.B("#454F59");item.Foreground=Ui.B(Ui.Ink);
                    }
                    bool right=index==question.correct;
                    option.BorderBrush=option.Foreground=Ui.B(right?Ui.Jade:Ui.Red);
                    message.Foreground=Ui.B(right?Ui.Jade:Ui.Muted);
                    message.Text=(right?"答对了。":"再看一眼。")+question.why;
                    message.Visibility=Visibility.Visible;message.BringIntoView();
                };
                options.Children.Add(option);
            }
            host.Children.Add(options);host.Children.Add(message);
        }
        void AddDisclosure(StackPanel host,string label,string id,StackPanel contents) {
            contents.Visibility=Visibility.Collapsed;contents.Margin=new Thickness(0,5,0,0);
            var toggle=Ui.Button("▸  "+label,null,id,"quiet");toggle.HorizontalContentAlignment=HorizontalAlignment.Left;toggle.Padding=new Thickness(0,4,0,4);
            toggle.Click+=(s,e)=>{
                bool open=contents.Visibility!=Visibility.Visible;
                contents.Visibility=open?Visibility.Visible:Visibility.Collapsed;toggle.Content=(open?"▾  ":"▸  ")+label;
            };
            host.Children.Add(toggle);host.Children.Add(contents);
        }
        Border EditorPanel() {
            var l=current;var p=Ui.Stack();var head=Ui.Cols(-1,0,0);head.Margin=new Thickness(13,7,13,7);
            Ui.Put(head,Ui.Text("‹ ›   "+l.fn+".js",14,Ui.Amber,false,true),0);
            var restore=Ui.Button("",()=>{
                string saved=state.Done(l.id)?state.solutions[l.id]:l.starter;
                if(editor.Text==saved)return;
                editor.Document.Replace(0,editor.Document.TextLength,saved);
                editor.TextArea.Focus();
            },"restore-code","quiet");
            restore.FontSize=12;restore.Padding=new Thickness(8,2,8,2);restore.ToolTip="替换当前草稿，可按 Ctrl+Z 撤销";
            Ui.Put(head,restore,1);Ui.Put(head,Ui.Text("JavaScript",11,Ui.Dim,false,true),2);p.Children.Add(head);
            editor=new TextEditor{FontFamily=Ui.Mono,FontSize=16,ShowLineNumbers=true,Background=Ui.B("#11171D"),Foreground=Ui.B(Ui.Ink),
                LineNumbersForeground=Ui.B("#75818D"),Padding=new Thickness(12,15,10,12),Height=213,
                WordWrap=true,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            Ui.Id(editor,"source");System.Windows.Automation.AutomationProperties.SetName(editor,"JavaScript 代码编辑器");
            if(highlighting==null)using(var xml=XmlReader.Create(new StringReader(Program.Text("style.JavaScript.xshd"))))highlighting=HighlightingLoader.Load(xml,HighlightingManager.Instance);
            editor.TextArea.Caret.CaretBrush=Ui.B(Ui.Amber);
            editor.Options.HighlightCurrentLine=true;
            editor.TextArea.TextView.CurrentLineBackground=Ui.B("#1528AAB4");
            editor.TextArea.TextView.CurrentLineBorder=null;
            editor.SyntaxHighlighting=highlighting;editor.Options.ConvertTabsToSpaces=true;editor.Options.IndentationSize=2;
            new JavaScriptEditing(editor);
            editor.Text=state.Draft(l);
            Action sync=()=>{restore.Content=state.Done(l.id)?"恢复通过版":"恢复起始代码";restore.Visibility=editor.Text==(state.Done(l.id)?state.solutions[l.id]:l.starter)?Visibility.Collapsed:Visibility.Visible;};
            syncRestore=sync;sync();
            editor.TextChanged+=(s,e)=>{
                if(editor!=s)return;
                sync();
                state.drafts[state.Key(l.id)]=editor.Text;Changed();revision++;
                if(boardActive){BoardChanged();return;}
                bool redraw=busy||review!=null||trial!=null;busy=false;review=null;trial=null;reviewCases=null;
                if(redraw){testsTab=false;RefreshOutput();}
            };
            p.Children.Add(editor);var foot=Ui.Cols(-1,0,0);foot.Margin=new Thickness(10,8,10,8);
            Ui.Put(foot,Ui.Text("Ctrl + Enter",12,Ui.Dim,false,true),0);
            runButton=Ui.Button(boardActive?"▷  运行并试用":"▷  运行",()=>Execute(false),"run");runButton.ToolTip="Ctrl+Enter";runButton.Margin=new Thickness(0,0,7,0);Ui.Put(foot,runButton,1);
            verifyButton=Ui.Button("✓  验收代码",()=>Execute(true),"verify","primary");verifyButton.ToolTip="Ctrl+Shift+Enter";Ui.Put(foot,verifyButton,2);p.Children.Add(foot);
            return Ui.Card(p,Ui.Panel,0);
        }
        async void Execute(bool verify) {
            if(!inLab||busy||editor==null)return;
            if(boardActive){BoardRun(verify);return;}
            var l=current;var code=editor.Text;int ticket=++revision;testsTab=verify;
            Case[] cases;
            try{
                if(verify){cases=Exercises.Cases(l);if(job!=null)cases=cases.Concat(new[]{job}).ToArray();}
                else{
                    var args=ReadArgs(l);
                    expected=Exercises.Expected(l.id,args);
                    cases=new[]{new Case{args=args,expected=expected}};
                }
            }
            catch(FormatException ex){trial=new Report{error=ex.Message,kind="input"};testsTab=false;RefreshOutput();return;}
            busy=true;if(verify){review=null;reviewCases=cases;}else trial=null;
            RefreshOutput();var answer=await ScriptRunner.Run(course,state,l,code,cases,true);
            if(ticket!=revision||!inLab||current.id!=l.id)return;
            busy=false;
            if(verify){
                review=answer;
                if(Passed()){
                    var locked=course.lessons.Where(n=>Status(n.id)=="locked").ToArray();
                    state.solutions[l.id]=code;syncRestore();foreach(var n in locked)if(Status(n.id)=="ready")newUnlocks.Add(n.id);
                    Changed();Flush();
                }
            }else trial=answer;
            RefreshOutput();
        }
        bool Passed(){return review!=null&&review.error==null&&review.rows!=null&&reviewCases!=null&&review.rows.Length==reviewCases.Length&&review.rows.All(r=>r.pass);}
        static string Actual(Row r){return r.error??(r.type=="string"?Json.Write(r.value):r.value);}
        void RefreshOutput(){
            if(output==null)return;
            output.Children.Clear();resultBox=null;callLabel=null;
            runButton.IsEnabled=verifyButton.IsEnabled=!busy;
            var tabs=Ui.Row();
            tabs.Children.Add(Ui.Button("试运行",()=>{testsTab=false;RefreshOutput();},"tab-trial",testsTab?"quiet":"on"));
            tabs.Children.Add(Ui.Button("验收结果",()=>{testsTab=true;RefreshOutput();},"tab-tests",testsTab?"on":"quiet"));
            var controls=new WrapPanel();
            controls.Children.Add(tabs);
            if(!testsTab&&current.id!="chapters"){
                var presets=new WrapPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(11,0,0,0)};
                presets.Children.Add(Ui.Text("试一组",12,Ui.Dim));
                foreach(int index in current.examples){
                    var sample=current.cases[index];
                    var preset=Ui.Button(sample.label,()=>UseExample(sample),"example-"+index,"quiet");
                    preset.ToolTip=current.Call(sample.args)+"  →  "+Json.Write(sample.expected);
                    preset.IsEnabled=!busy;preset.FontSize=12;preset.Margin=new Thickness(6,2,0,2);
                    preset.Padding=new Thickness(8,4,8,4);
                    preset.Background=Ui.B("#202B36");preset.BorderBrush=Ui.B("#344554");
                    presets.Children.Add(preset);
                }
                controls.Children.Add(presets);
            }
            output.Children.Add(Ui.Gap(controls,11));if(testsTab)ShowTests();else ShowTrial();
        }
        void ShowTests() {
            var cases=reviewCases??current.cases;
            if(review!=null&&review.error!=null){
                var msg=Ui.Text((review.kind=="syntax"?"语法错误":"运行异常")+"\n"+review.error,13,Ui.Red);
                Ui.Id(msg,"test-summary");output.Children.Add(msg);return;
            }
            var rows=review==null?null:review.rows;
            if(Passed()){
                var success=Ui.Cols(-1,0);var label=Ui.Text("✓  "+cases.Length+" / "+cases.Length+" 通过，已点亮",14,Ui.Jade,true);
                Ui.Id(label,"passed");Ui.Put(success,label,0);bool final=current.id=="chapters";
                string next=NextLesson(current.id);
                string nextLabel=final?"打开作品  →":state.Done(next)?"回到技能树  →":"下一项 · "+course.Get(next).name+"  →";
                var go=Ui.Button(nextLabel,()=>{
                    if(final)OpenProduct();else if(state.Done(next))ShowMap(current.id);else if(job!=null&&film!=null&&film.Length>0&&next!="chapters")OpenJob(next);else EnterNode(next);
                },"next","quiet");
                go.Foreground=Ui.B(Ui.Jade);Ui.Put(success,go,1);
                output.Children.Add(Ui.Gap(Ui.Card(success,"#1F3028",8,5,"#3A5546"),9));
            }else{
                string note=busy?"正在验收…":rows==null?"点击「验收代码」检查这些用例和一组变化的输入。":rows.Count(r=>r.pass)+" / "+cases.Length+" 通过";
                var summary=Ui.Text(note,14,rows==null?Ui.Muted:Ui.Ink,rows!=null);Ui.Id(summary,"test-summary");output.Children.Add(Ui.Gap(summary,7));
            }
            if(rows!=null){
                for(int i=0;i<Math.Min(cases.Length,rows.Length);i++){
                    if(rows[i].pass)continue;
                    var item=cases[i];var row=rows[i];var box=Ui.Stack();
                    box.Children.Add(Ui.Gap(Ui.Text("×  "+item.label,13,Ui.Red,true),3));
                    box.Children.Add(Ui.Gap(Ui.Text(current.Call(item.args),12,Ui.Ink,false,true),5));
                    var difference=Ui.Text("期望    "+Json.Write(item.expected)+"\n"+(row.error==null?"实际    ":"异常    ")+Actual(row),13,Ui.Ink,false,true);
                    Ui.Id(difference,"difference-"+i);box.Children.Add(difference);
                    if(item.explain!=null)box.Children.Add(Ui.Text(item.explain,13,Ui.Muted));
                    if(current.id!="chapters"){
                        var rerun=Ui.Button("用这组输入试运行  →",()=>UseExample(item),"retry-"+i,"quiet");
                        rerun.HorizontalAlignment=HorizontalAlignment.Left;rerun.Foreground=Ui.B(Ui.Amber);
                        box.Children.Add(rerun);
                    }
                    output.Children.Add(Ui.Gap(Ui.Card(box,"#2B2324",10,6,"#694A46"),7));
                }
            }
            for(int i=0;i<cases.Length;i++){
                if(rows!=null&&(i>=rows.Length||!rows[i].pass))continue;
                var item=cases[i];var row=Ui.Cols(-1,0);
                Ui.Put(row,Ui.Text((rows==null?"○  ":"✓  ")+item.label,12,rows==null?Ui.Muted:Ui.Jade),0);
                string value=Json.Write(item.expected);
                var result=Ui.Text((rows==null?"期望  ":"返回  ")+(value.Length>30?value.Substring(0,28)+"…":value),11,Ui.Muted,false,true);
                result.ToolTip=current.Call(item.args)+" → "+value;Ui.Put(row,result,1);output.Children.Add(Ui.Gap(row,5));
            }
        }
    }
}
