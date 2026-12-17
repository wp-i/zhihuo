using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Zhihuo {
    // Compare the same frame of the edited and unedited film. Playback uses
    // source time, matching the full chapter editor, including the 12 s in-point.
    internal sealed class CutPreview : Border {
        readonly Clip[] sample;
        readonly int goal,original,rest;
        int edited;
        bool useEdit,pending;
        internal event Action<bool> Compared;
        readonly NightShot shot=new NightShot{CropToFit=true};
        readonly TextBlock scene,clock,arrival,length,caption;
        readonly Button before,after,replay;
        readonly Grid viewport,rail;
        readonly Border pointer;
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(48)};
        readonly Stopwatch watch=new Stopwatch();
        double cursor;
        int Cut {get{return useEdit?edited:original;}}
        int FocusTime {get{return edited>0?edited:goal;}}

        internal CutPreview(Clip[] clips,int target){
            sample=clips;goal=target;
            original=(int)(clips[0].outSec-clips[0].inSec);
            rest=(int)clips.Skip(1).Sum(c=>c.outSec-c.inSec);
            Background=Ui.B("#151E28");BorderBrush=Ui.B(Ui.Edge);
            BorderThickness=new Thickness(1);CornerRadius=new CornerRadius(12);
            var panel=new Grid();Child=panel;
            for(int i=0;i<3;i++)panel.RowDefinitions.Add(new RowDefinition{
                Height=i==1?new GridLength(1,GridUnitType.Star):GridLength.Auto});
            var top=Ui.Cols(-1,0,0);
            caption=Ui.Text("夜游短片",17,Ui.Ink,true);Ui.Put(top,caption,0);
            before=Ui.Button("原片",()=>Compare(false),"first-original");
            after=Ui.Button("我的版本",()=>Compare(true),"first-edited");
            foreach(var b in new[]{before,after}){
                b.Padding=new Thickness(12,6,12,6);b.FontSize=13;
                b.Margin=new Thickness(6,0,0,0);b.VerticalAlignment=VerticalAlignment.Center;
            }
            Ui.Put(top,before,1);Ui.Put(top,after,2);panel.Children.Add(Ui.Gap(top,12));
            viewport=new Grid{MinHeight=168,MaxHeight=300};
            Grid.SetRow(viewport,1);panel.Children.Add(viewport);
            Ui.Id(shot,"first-frame");viewport.Children.Add(shot);
            var overlay=Ui.Cols(0,-1,0);
            overlay.Margin=new Thickness(10);overlay.VerticalAlignment=VerticalAlignment.Top;
            scene=Ui.Text("",13,Ui.Ink,true);Ui.Id(scene,"first-scene");
            clock=Ui.Text("",14,Ui.Ink,true,true);Ui.Id(clock,"first-clock");
            Ui.Put(overlay,Ui.Card(scene,"#DB111A26",6,6,"#505A7085"),0);
            Ui.Put(overlay,Ui.Card(clock,"#DB111A26",6,6,"#505A7085"),2);
            viewport.Children.Add(overlay);

            var foot=Ui.Stack();Grid.SetRow(foot,2);panel.Children.Add(foot);
            rail=Ui.Cols(-1,3,-1,3,-1);rail.Height=17;
            rail.Margin=new Thickness(2,13,2,6);rail.SizeChanged+=(s,e)=>MovePointer();
            for(int i=0;i<3;i++){
                Ui.Put(rail,new Border{Height=7,CornerRadius=new CornerRadius(2),
                    Background=Ui.B(new[]{Ui.Amber,Ui.Jade,"#6586A8"}[i])},i*2);
            }
            pointer=new Border{Width=3,Background=Ui.B("#F8FCFF"),CornerRadius=new CornerRadius(1),
                HorizontalAlignment=HorizontalAlignment.Left,IsHitTestVisible=false};
            Grid.SetColumnSpan(pointer,5);rail.Children.Add(pointer);foot.Children.Add(rail);
            var controls=Ui.Cols(0,-1,0);
            replay=Ui.Button("▶  看切换",Play,"first-play","quiet");
            replay.Padding=new Thickness(2,5,6,5);replay.Foreground=Ui.B(Ui.Amber);
            replay.ToolTip="播放电车出场前后的画面";Ui.Put(controls,replay,0);
            arrival=Ui.Text("",14,Ui.Ink,true);Ui.Id(arrival,"first-arrival");
            arrival.HorizontalAlignment=HorizontalAlignment.Center;Ui.Put(controls,arrival,1);
            length=Ui.Text("",13,Ui.Muted);Ui.Id(length,"first-total");Ui.Put(controls,length,2);
            foot.Children.Add(controls);
            timer.Tick+=(s,e)=>{
                double time=Math.Max(0,Cut-2)+watch.Elapsed.TotalSeconds;
                if(time>=Cut+2){Stop();Seek(FocusTime);}
                else Seek(time);
            };
            Unloaded+=(s,e)=>Stop();
        }

        internal void Fit(double height,bool small){
            Padding=new Thickness(small?10:16);
            caption.FontSize=small?14:17;
            viewport.MinHeight=Math.Max(small?110:175,Math.Min(small?200:285,height-(small?263:338)));
            viewport.MaxHeight=small?225:305;
            arrival.FontSize=small?12:14;length.FontSize=small?12:13;
            replay.FontSize=small?12:14;
            rail.Margin=new Thickness(2,small?5:13,2,small?2:6);
        }
        void Play(){
            if(timer.IsEnabled){Stop();Seek(FocusTime);return;}
            replay.Content="■  停止";Seek(Math.Max(0,Cut-2));watch.Restart();timer.Start();
        }
        void Stop(){
            timer.Stop();watch.Reset();replay.Content="▶  看切换";
        }
        internal void MarkPending(bool editedSinceRun){
            pending=editedSinceRun;
            caption.Text=pending&&useEdit?"上次结果":"夜游短片";
        }
        internal void Show(int seconds){
            edited=seconds;after.IsEnabled=edited>0;SelectCut(edited>0);
        }
        void Compare(bool mine){
            SelectCut(mine);
            if(Compared!=null)Compared(mine);
        }
        void SelectCut(bool changed){
            Stop();useEdit=changed;
            MarkPending(pending);
            foreach(var b in new[]{before,after}){
                bool active=useEdit==(b==after);
                b.Foreground=Ui.B(active?Ui.Amber:Ui.Muted);
                b.Background=Ui.B(active?"#3A3028":Ui.Inset);
                b.BorderBrush=Ui.B(active?"#856143":Ui.Edge);
            }
            rail.ColumnDefinitions[0].Width=new GridLength(Cut,GridUnitType.Star);
            for(int i=1;i<3;i++)
                rail.ColumnDefinitions[i*2].Width=new GridLength(sample[i].outSec-sample[i].inSec,GridUnitType.Star);
            arrival.Text="电车出场  "+Exercises.Stamp(Cut);
            length.Text="全片  "+Exercises.Stamp(Cut+rest);
            Seek(FocusTime);
        }
        void MovePointer(){
            // Account for the two narrow gaps between shots.
            var width=Math.Max(0,rail.ActualWidth-6);
            pointer.Margin=new Thickness(width*cursor/(Cut+rest)+(cursor>=Cut?3:0),0,0,0);
        }
        void Seek(double t){
            cursor=t;
            bool street=t>=Cut;
            shot.Seek(street?1:0,street?sample[1].inSec+t-Cut:sample[0].inSec+t);
            scene.Text=street?"02   街头电车":"01   江面夜景";
            clock.Text=Exercises.Stamp((long)t);
            AutomationProperties.SetName(shot,(useEdit?"我的版本":"原片")+" "+clock.Text+" "+scene.Text);
            MovePointer();
        }
    }
}
