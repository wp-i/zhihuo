using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Zhihuo {
    internal sealed partial class Workshop : Window {
        Course course;
        readonly CourseTextStore courseText;
        Version nextVersion;
        string nextInstaller;
        readonly ProgressStore store;
        readonly Progress state;
        readonly DockPanel shell=new DockPanel();
        readonly DispatcherTimer saveTimer=new DispatcherTimer();
        readonly HashSet<string> newUnlocks=new HashSet<string>();
        TextBlock saveLabel;
        StackPanel body;
        ScrollViewer pageScroll;
        Grid mapBody;
        Lesson current;
        bool dirty,saveFailed,inLab,inCourseOptions;
        FrameworkElement mapHeading;
        int revision;
        internal Workshop(string folder) {
            courseText=new CourseTextStore(folder,AppDomain.CurrentDomain.BaseDirectory);course=courseText.Current;
            nextInstaller=courseText.NewerInstaller(out nextVersion);
            store=new ProgressStore(folder);state=store.Load();
            if(!course.lessons.Any(l=>l.id==state.selected))state.selected="title";
            if(!course.lessons.Any(l=>l.id==state.lastLab))state.lastLab="title";
            Title=Program.Title;Background=Ui.B(Ui.Bg);Foreground=Ui.B(Ui.Ink);FontFamily=Ui.Sans;
            UseLayoutRounding=true;SnapsToDevicePixels=true;
            var area=SystemParameters.WorkArea;Width=Math.Min(1320,area.Width*.94);Height=Math.Min(865,area.Height*.93);
            MinWidth=Math.Min(680,area.Width);MinHeight=Math.Min(480,area.Height);WindowStartupLocation=WindowStartupLocation.CenterScreen;
            using(var stream=new MemoryStream(Program.Resource("app.ico"))){
                var icon=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);Icon=icon.Frames[icon.Frames.Count-1];
            }
            SourceInitialized+=(s,e)=>{try{int dark=1;DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,20,ref dark,4);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}};
            saveTimer.Interval=TimeSpan.FromMilliseconds(240);saveTimer.Tick+=(s,e)=>Flush();
            Closing+=(s,e)=>{StopFilm();Flush();revision++;};
            PreviewKeyDown+=(s,e)=>{
                if(!inLab||Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))return;
                if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&e.Key==Key.Enter){e.Handled=true;Execute(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));}
                if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&e.Key==Key.S){e.Handled=true;Flush();}
                if(editor!=null&&editor.IsKeyboardFocusWithin&&e.Key==Key.Escape){e.Handled=true;runButton.Focus();}
            };
            SizeChanged+=(s,e)=>{ResizeMap();ResizeLab();};
            shell.Background=Ui.B(Ui.Bg);Content=shell;
            if(state.firstCut!=null&&state.firstCut.resume&&state.lastProject==null&&state.delivery==null)
                OpenFirstCut();
            else ShowHome();
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
        void Changed(){dirty=true;saveTimer.Stop();saveTimer.Start();}
        void Flush(){
            saveTimer.Stop();if(!dirty)return;
            try {store.Save(state);dirty=false;saveFailed=false;}
            catch(IOException){saveFailed=true;}catch(UnauthorizedAccessException){saveFailed=true;}
            if(saveLabel!=null){saveLabel.Text=saveFailed?"●  未能保存本次进度":"●  进度保存在本机";saveLabel.Foreground=Ui.B(saveFailed?Ui.Red:Ui.Dim);}
        }
        string Status(string id){return state.Done(id)?"done":state.legacyAccess.Contains(id)||course.Get(id).deps.All(state.Done)?"ready":"locked";}
        void Begin(bool lab,bool product=false,bool board=false,bool home=false,bool intro=false) {
            firstCutVisible=intro;
            StopFilm();shot=null;reviewing=false;fromDelivery=false;reviewSide=null;jobFields=null;
            boardActive=board;atHome=home;
            inLab=lab;inProduct=product;inCourseOptions=false;
            productTimer.Stop();revision++;busy=false;
            editor=null;output=null;resultBox=null;callLabel=null;
            mapHeading=null;mapBody=null;labLayout=null;labHeading=null;briefScroll=null;
            composition=null;rebuildClips=null;previewTrim=null;lengths.Clear();
            shell.Children.Clear();
            var top=Ui.Cols(0,0,0,0,0,-1,0);top.Height=58;top.Margin=new Thickness(24,0,24,0);
            var brand=Ui.Row();brand.Children.Add(Ui.Glyph("brand",29,Ui.Amber));
            var name=Ui.Text("枝火",20,Ui.Ink,true);name.Margin=new Thickness(8,0,0,0);brand.Children.Add(name);Ui.Put(top,brand,0);
            var label=Ui.Text("前端工坊   "+Program.Self.GetName().Version.ToString(3),12,Ui.Dim);Ui.Id(label,"app-version");
            var versions=Ui.Button("",ShowCourseOptions,"course-updates","quiet");versions.Content=label;versions.Margin=new Thickness(7,0,9,0);versions.VerticalAlignment=VerticalAlignment.Center;
            versions.ToolTip="版本与更新";System.Windows.Automation.AutomationProperties.SetName(versions,"版本与更新");Ui.Put(top,versions,1);
            var homeLink=Ui.Button("我的项目",ShowHome,"nav-home",home?"on":"quiet");
            homeLink.VerticalAlignment=VerticalAlignment.Center;Ui.Put(top,homeLink,2);
            if(intro){
                var first=Ui.Text("第一行代码",14,Ui.Amber,true);
                first.Margin=new Thickness(14,0,0,0);Ui.Put(top,first,3);
            }else if(!home){
                var map=Ui.Button(board?"清单技能树":"章节技能树",()=>{if(board)ShowMap(BoardFocus(),true);else ShowMap(state.selected);},"nav-map",lab||product?"quiet":"on");
                map.VerticalAlignment=VerticalAlignment.Center;map.Margin=new Thickness(5,0,0,0);Ui.Put(top,map,3);
                bool complete=state.Done(board?"board":"chapters");
                var myProduct=Ui.Button(board&&state.delivery!=null?"发布检查":complete?"我的作品":"试用作品",()=>{
                    if(board){if(!reviewing)OpenBoardProduct(state.delivery!=null||!complete,state.delivery!=null);}
                    else if(complete)OpenProduct();else if(!inProduct)OpenPreview();
                },"nav-product",product?"on":"quiet");
                myProduct.VerticalAlignment=VerticalAlignment.Center;myProduct.Margin=new Thickness(5,0,0,0);Ui.Put(top,myProduct,4);
            }
            if(nextVersion!=null){
                var available=Ui.Button("新版本 "+nextVersion.ToString(3),ShowCourseOptions,"program-update","on");
                available.HorizontalAlignment=HorizontalAlignment.Right;available.VerticalAlignment=VerticalAlignment.Center;available.Margin=new Thickness(0,0,10,0);Ui.Put(top,available,5);
            }
            saveLabel=Ui.Text(saveFailed?"●  未能保存本次进度":"●  进度保存在本机",12,saveFailed?Ui.Red:Ui.Dim);Ui.Put(top,saveLabel,6);
            var bar=new Border{Child=top,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Ui.B(Ui.Edge),Background=Ui.B("#13181E")};
            DockPanel.SetDock(bar,Dock.Top);shell.Children.Add(bar);
            body=Ui.Stack();body.Margin=new Thickness(24,18,24,18);body.MaxWidth=1510;
            pageScroll=Ui.Scroll(body);shell.Children.Add(pageScroll);
        }
        void ShowCourseOptions(){
            if(inCourseOptions)return;
            string exercise=videoDraft==null?null:videoDraft.id;
            bool wasHome=atHome,board=boardActive,wasFirst=firstCutVisible;
            bool wasReview=reviewing,wasAssignment=fromDelivery;var assignment=job;string previous=board&&current!=null?current.id:state.selected;bool lab=inLab,product=inProduct,preview=inProduct&&(board?boardSample:previewing);
            Begin(false,false,false,true);inCourseOptions=true;
            var back=Ui.Button("← 返回",()=>{if(wasFirst)OpenFirstCut();else if(wasHome)ShowHome();else if(board){if(product)OpenBoardProduct(preview,wasReview);else if(lab)OpenBoardLab(previous,wasAssignment);else ShowMap(previous,true);}else if(preview)OpenPreview(false,exercise);else if(product)OpenProduct();else if(lab)OpenLab(previous,assignment);else ShowMap(previous);},"course-back","quiet");
            back.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(Ui.Gap(back,6));
            body.Children.Add(Ui.Gap(Ui.Text("版本与更新",28,Ui.Ink,true),15));
            var p=Ui.Stack();
            var program=Ui.Text("",15,Ui.Ink,true);Ui.Id(program,"program-version");p.Children.Add(Ui.Gap(program,5));
            var reveal=Ui.Button("在文件夹中查看新版安装包",()=>{
                nextInstaller=courseText.NewerInstaller(out nextVersion);
                if(nextInstaller==null){program.Text="新版安装包已移走。可重新检查更新。";return;}
                if(!RevealSetup(nextInstaller))program.Text="新版安装包位于 "+nextInstaller;
            },"reveal-setup","quiet");
            reveal.HorizontalAlignment=HorizontalAlignment.Left;
            string home=AppDomain.CurrentDomain.BaseDirectory;
            string starter=Path.Combine(home,LocalChannel.LaunchFile),optOut=Path.Combine(home,LocalChannel.OptOut);
            bool installed=File.Exists(starter)&&File.Exists(Path.Combine(home,"course-source.txt"));
            string localEntry=Program.Managed?Program.Executable:null;
            var sync=Ui.Text("",14,Ui.Muted);Ui.Id(sync,"sync-status");
            var location=Ui.Text("",12,Ui.Dim);Ui.Id(location,"sync-source");
            var restart=Ui.Button("保存并重启更新",()=>{
                Flush();
                if(saveFailed){sync.Text="草稿尚未保存，暂不重启。";return;}
                try{
                    bool pending;
                    sync.Text=LocalChannel.Check(home,false,out pending);
                    if(!pending)return;
                    var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(starter,"--restart"){
                        WorkingDirectory=home,UseShellExecute=false});
                    if(process!=null){process.Dispose();Close();}
                }catch(Exception){sync.Text="更新未启动，当前版本和草稿已保留。";}
            },"sync-restart","primary");
            var auto=Ui.Button("",null,"sync-toggle","quiet");
            auto.HorizontalAlignment=HorizontalAlignment.Left;restart.HorizontalAlignment=HorizontalAlignment.Left;
            if(localEntry!=null){
                p.Children.Add(Ui.Gap(sync,5));p.Children.Add(Ui.Gap(location,6));
                var controls=new WrapPanel();
                var show=Ui.Button("打开程序所在文件夹",()=>{
                    if(!File.Exists(localEntry)||!ShowInExplorer(localEntry))sync.Text="请检查固定入口是否还在原来的文件夹。";
                },"show-entry","on");
                show.Margin=new Thickness(0,0,10,0);controls.Children.Add(show);controls.Children.Add(auto);
                p.Children.Add(Ui.Gap(controls,8));
                if(Program.Desktop!=null){
                    var linkInfo=Ui.Text("",13,Ui.Muted);Ui.Id(linkInfo,"desktop-link-status");
                    var restore=Ui.Button("创建桌面快捷方式",null,"desktop-link-create","quiet");
                    restore.HorizontalAlignment=HorizontalAlignment.Left;
                    Action<string> display=stateName=>{
                        linkInfo.Text=DesktopEntry.Message(stateName);
                        linkInfo.Foreground=Ui.B(stateName=="linked"?Ui.Jade:Ui.Amber);
                        restore.Visibility=stateName=="missing"||stateName=="denied"?Visibility.Visible:Visibility.Collapsed;
                    };
                    restore.Click+=(s,e)=>{Program.DesktopState=Program.Desktop.Install();display(Program.DesktopState);};
                    display(Program.Desktop.Inspect());
                    p.Children.Add(Ui.Gap(linkInfo,5));
                    p.Children.Add(Ui.Gap(restore,6));
                }
                p.Children.Add(Ui.Gap(Ui.Text("更新时可以继续练习，重新打开枝火即可使用新版本。",13,Ui.Muted),6));
            }else if(installed){
                p.Children.Add(Ui.Gap(sync,5));p.Children.Add(Ui.Gap(location,5));
                var line=new WrapPanel();line.Children.Add(restart);line.Children.Add(auto);
                p.Children.Add(Ui.Gap(line,8));
            }
            Action refreshSync=()=>{
                if(localEntry!=null){
                    var local=Program.ActiveVersion();
                    var active=Program.Self.GetName().Version;
                    bool hold=File.Exists(optOut);
                    auto.Content=hold?"恢复本机同步":"暂停本机同步";
                    program.Text="当前版本   "+active.ToString(3);
                    location.Text="固定入口    "+localEntry;
                    reveal.Visibility=Visibility.Collapsed;
                    sync.Text=local==null?"更新校验失败，当前窗口仍可使用。":
                        (hold?"已暂停后续同步    ·    ":"")+
                        (local==active?"下次启动仍是 "+local.ToString(3)+"，与当前版本一致。":"新版本 "+local.ToString(3)+" 已就绪，重新打开枝火即可使用。");
                    sync.Foreground=Ui.B(local==active&&!hold?Ui.Jade:Ui.Amber);
                    return;
                }
                if(!installed)return;
                bool paused=File.Exists(optOut),pending=false;
                auto.Content=paused?"开启启动时自动更新":"关闭启动时自动更新";
                string prefix=paused?"手动更新":"启动时自动更新";
                location.Text="";
                try{
                    location.Text="本机发布文件  "+LocalChannel.Source(home);
                    string message=LocalChannel.Check(home,false,out pending);
                    sync.Text=prefix+"    ·    "+message;
                    sync.Foreground=Ui.B(pending?Ui.Amber:Ui.Muted);
                }catch(Exception){
                    sync.Text=prefix+"    ·    无法读取或验证发布文件，保留当前版本。";
                    sync.Foreground=Ui.B(Ui.Red);
                }
                restart.Visibility=pending?Visibility.Visible:Visibility.Collapsed;
                if(pending)reveal.Visibility=Visibility.Collapsed;
            };
            auto.Click+=(s,e)=>{
                try{
                    if(File.Exists(optOut))File.Delete(optOut);else File.WriteAllText(optOut,"manual");
                    refreshSync();
                }catch(Exception){sync.Text="未能保存更新偏好，原设置保持不变。";}
            };
            p.Children.Add(reveal);Ui.Rule(p);
            var heading=Ui.Text("",18,Ui.Ink,true);Ui.Id(heading,"course-revision");p.Children.Add(Ui.Gap(heading,7));
            var status=Ui.Text("",14,Ui.Muted);Ui.Id(status,"course-status");p.Children.Add(Ui.Gap(status,6));
            var source=Ui.Text("",12,Ui.Muted);Ui.Id(source,"course-source");p.Children.Add(Ui.Gap(source,12));
            var actions=new WrapPanel();
            Action refreshLabels=()=>{
                course=courseText.Current;heading.Text="JavaScript 课程 · 第 "+course.textRevision+" 版";status.Text=courseText.Status;
                source.Text=String.IsNullOrEmpty(courseText.Source)?"课程来源  随应用提供":"课程文件  "+courseText.Source;
                program.Text="枝火 "+Program.Self.GetName().Version.ToString(3)+(nextVersion==null?"":"  ·  发现本机安装包 "+nextVersion.ToString(3));
                reveal.Visibility=nextInstaller==null?Visibility.Collapsed:Visibility.Visible;refreshSync();
            };
            actions.Children.Add(Ui.Button("检查更新",()=>{courseText.Refresh();nextInstaller=courseText.NewerInstaller(out nextVersion);refreshLabels();},"check-course","primary"));
            actions.Children.Add(Ui.Button("选择课程文件…",()=>{
                var chooser=new Microsoft.Win32.OpenFileDialog{Filter="枝火课程文件 (*.json)|*.json",CheckFileExists=true,Title="选择本机课程文件"};
                if(chooser.ShowDialog(this)==true){courseText.Select(chooser.FileName);refreshLabels();}
            },"select-course","quiet"));
            actions.Children.Add(Ui.Button("使用内置课程",()=>{courseText.UseBuiltIn();refreshLabels();},"reset-course","quiet"));
            p.Children.Add(actions);refreshLabels();
            var card=Ui.Card(p,Ui.Panel,16);card.MaxWidth=720;card.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(card);
        }
        // Reveal a fixed, validated path in the Windows shell. The app never executes the selected file.
        internal Func<string,bool> RevealSetup=ShowInExplorer;
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern int SHParseDisplayName(string name,IntPtr context,out IntPtr pidl,uint flags,IntPtr attributes);
        [DllImport("shell32.dll")] static extern int SHOpenFolderAndSelectItems(IntPtr folder,uint count,IntPtr children,uint flags);
        static bool ShowInExplorer(string path){
            IntPtr item=IntPtr.Zero;
            try{return SHParseDisplayName(path,IntPtr.Zero,out item,0,IntPtr.Zero)==0&&SHOpenFolderAndSelectItems(item,0,IntPtr.Zero,0)==0;}
            finally{if(item!=IntPtr.Zero)Marshal.FreeCoTaskMem(item);}
        }
    }
}
