using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Zhihuo {
    // All three shots are native, offline vector scenes. Time is the source clip's time.
    internal sealed class NightShot : FrameworkElement {
        static readonly DrawingGroup[] plates=new DrawingGroup[3];
        int scene;
        double time;
        internal bool CropToFit {get;set;}
        internal void Seek(int number,double seconds){scene=number%3;time=seconds;InvalidateVisual();}
        static Point P(double x,double y){return new Point(x,y);}
        static void Box(DrawingContext dc,string color,double x,double y,double w,double h){
            dc.DrawRectangle(Ui.B(color),null,new Rect(x,y,w,h));
        }
        static void Bar(DrawingContext dc,string color,double x,double y,double a,double b,double width){
            dc.DrawLine(Ui.Pen(color,width),P(x,y),P(a,b));
        }
        static void Glow(DrawingContext dc,double x,double y,double r,string color){
            var brush=new RadialGradientBrush(Ui.B(color).Color,Colors.Transparent);
            dc.DrawEllipse(brush,null,P(x,y),r,r);
        }
        static DrawingGroup Plate(int n){
            var result=new DrawingGroup();
            using(var dc=result.Open()){
                var sky=new LinearGradientBrush(Ui.B(n==0?"#152456":n==1?"#14295C":"#101D42").Color,Ui.B(n==0?"#FB935F":n==1?"#6AB5CE":"#C98DA2").Color,90);
                dc.DrawRectangle(sky,null,new Rect(-35,0,870,284));
                var rnd=new Random(n*27+841);
                for(int i=0;i<85;i++)dc.DrawEllipse(Ui.B("#94D4F7FF"),null,P(rnd.Next(800),rnd.Next(113)),.8,.8);
                int moonX=n==2?560:245;
                Glow(dc,moonX,87,116,"#76FFE0AA");
                dc.DrawEllipse(Ui.B("#FFEAB6"),null,P(moonX,87),n==2?27:37,n==2?27:37);
                for(int i=0;i<16;i++){
                    int x=rnd.Next(-15,809),y=rnd.Next(50,133);
                    Bar(dc,"#36E8C4BE",x,y,x+rnd.Next(20,120),y,1.6);
                }
                for(int layer=0;layer<2;layer++){
                    for(int x=-32;x<832;){
                        int w=rnd.Next(15,47),y=rnd.Next(82+layer*19,159)+((x>190&&x<335)?27:0);
                        if(n==2)y+=27;
                        Box(dc,layer==0?"#354567":"#1B2A45",x,y,w,218-y);
                        if(x%3==0)Bar(dc,"#203557",x+8,y,x+8,y-14,2);
                        for(int a=x+4;a<x+w-4;a+=7)for(int b=y+5;b<202;b+=8)
                            if(rnd.Next(7)<3)Box(dc,rnd.Next(3)==0?"#E6B16D":"#6294AD",a,b,3,3);
                        x+=w+1;
                    }
                }
                if(n!=1){
                    Box(dc,"#101D34",-40,188,890,119);
                    for(int i=0;i<430;i++){
                        int x=rnd.Next(-30,840),y=rnd.Next(189,288);
                        string c=Math.Abs(x-moonX)<33&&i%2==0?"#BE7953":i%3==0?"#365C78":"#1D3A56";
                        Bar(dc,c,x,y,x+rnd.Next(3,19),y,1.6);
                    }
                }
                if(n==0){
                    for(int i=0;i<3;i++){
                        int x=471+i*42;
                        int y=new[]{78,32,60}[i];
                        Box(dc,"#15263D",x,y,35,188-y);
                        Box(dc,"#E78A69",x,y,35,3);
                        for(int j=y+6;j<184;j+=7)Box(dc,rnd.Next(4)>0?"#477796":"#E7A369",x+3,j,29,2);
                        Bar(dc,"#17314B",x+16,y,x+16,y-19,2);
                    }
                    Bar(dc,"#EFAD75",0,186,810,186,3);
                }else if(n==1){
                    Box(dc,"#182037",-40,184,890,132);
                    for(int x=-20;x<820;x+=149){
                        Box(dc,"#251F36",x,51,144,145);
                        for(int y=63;y<109;y+=22)for(int i=x+12;i<x+129;i+=22)
                            Box(dc,rnd.Next(4)==1?"#87554B":"#FFC370",i,y,15,15);
                        Box(dc,"#0E192B",x-4,105,149,9);
                        Box(dc,x%2==0?"#CF5D46":"#517E84",x,114,144,20);
                        for(int i=x+5;i<x+144;i+=29){
                            Box(dc,"#FFAE67",i,137,22,52);
                            Box(dc,"#C46949",i+3,141,16,38);
                            Bar(dc,"#FDC26D",i+4,144,i+4,180,2);
                        }
                        for(int i=0;i<8;i++)Box(dc,"#805649",x+rnd.Next(126),rnd.Next(206,277),rnd.Next(6,27),2);
                    }
                    for(int x=-36;x<850;x+=105){
                        double y=21+29*Math.Sin((x+130)/280.0);
                        Bar(dc,"#162137",x,y,x+105,21+29*Math.Sin((x+235)/280.0),2);
                        Bar(dc,"#39223A",x,y,x,y+17,2);
                        Glow(dc,x,y+23,48,"#B2F87038");
                        dc.DrawEllipse(Ui.B("#FE7B49"),null,P(x,y+23),11,14);
                        dc.DrawEllipse(Ui.B("#FFBE73"),null,P(x,y+23),5,14);
                    }
                    Bar(dc,"#78869B",0,241,820,241,2);Bar(dc,"#748698",0,258,820,258,2);
                }else{
                    for(int x=0;x<830;x+=400){
                        Bar(dc,"#1A2638",x,47,x,204,12);
                        for(int j=0;j<400;j+=10){
                            double h=57+j*(400-j)*.002;
                            Bar(dc,"#FFC287",x+j,h,x+j+10,57+(j+10)*(390-j)*.002,2);
                            if(j%20==0)Bar(dc,"#BD906D",x+j,h,x+j,155,1);
                        }
                    }
                    Bar(dc,"#112139",0,161,820,161,10);Bar(dc,"#FFBC79",0,155,820,155,2);
                }
            }
            result.Freeze();return result;
        }
        protected override void OnRender(DrawingContext dc){
            if(ActualWidth<=1||ActualHeight<=1)return;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),9,9));
            double sx=ActualWidth/800,sy=ActualHeight/280;
            if(CropToFit)sx=sy=Math.Max(sx,sy);
            dc.PushTransform(new TranslateTransform((ActualWidth-800*sx)/2,(ActualHeight-280*sy)/2));
            dc.PushTransform(new ScaleTransform(sx,sy));
            dc.PushTransform(new TranslateTransform(9*Math.Sin(time*.065),0));
            dc.DrawDrawing(plates[scene]??(plates[scene]=Plate(scene)));
            dc.Pop();
            if(scene==1){
                double x=840-(time*42+258)%1140;
                Box(dc,"#F9D591",x,131,246,86);Box(dc,"#268182",x,175,246,45);
                Box(dc,"#183147",x+4,138,238,34);
                for(int j=0;j<10;j++)Box(dc,"#FFE9A9",x+9+j*23,143,17,23);
                for(int j=0;j<2;j++){
                    dc.DrawEllipse(Ui.B("#101C29"),null,P(x+43+j*164,219),10,10);
                    Box(dc,"#133C4A",x+30+j*163,147,24,64);
                }
                Bar(dc,"#102539",x+112,131,x+140,100,3);
                Bar(dc,"#102539",x+140,100,x+94,78,3);Bar(dc,"#142235",0,78,820,78,1);
                Glow(dc,x,204,55,"#FFF5CC84");Box(dc,"#FFF3BC",x+1,201,7,7);
            }else{
                double x=(time*(scene==0?13:19)+126)%950-98,y=222+Math.Sin(time*2)*1.7;
                Box(dc,"#102034",x,y,107,9);Box(dc,"#FFE7B4",x+25,y-13,63,13);
                for(int j=0;j<6;j++)Box(dc,"#3C565C",x+29+9*j,y-11,6,9);
                Bar(dc,"#F3B672",x+22,y-14,x+94,y-14,3);
                for(int i=0;i<11;i++)Bar(dc,"#956F5E",x+8+i*3+Math.Sin(time*4+i)*7,y+13+i*2,x+61+i*2,y+13+i*2,1);
                for(int i=0;i<35;i++){
                    double dx=(i*127+8*Math.Sin(i+time*1.8))%800,dy=192+(i*31)%76;
                    Bar(dc,"#587E9C",dx,dy,dx+14+6*Math.Sin(time+i),dy,1.3);
                }
            }
            dc.Pop();dc.Pop();dc.Pop();
        }
    }

    internal sealed partial class Workshop {
        readonly DispatcherTimer filmTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(48)};
        readonly Stopwatch filmWatch=new Stopwatch();
        double cursor,firstFrame;
        long filmLength;
        long[] offsets;
        int[] artIds;
        Clip[] film;
        NightShot shot;
        TextBlock sceneName,clockLabel,mathLabel;
        Button play;
        Button[] chapterButtons;
        Slider seek;
        bool moving;
        void StopFilm(){
            filmTimer.Stop();filmWatch.Stop();filmTimer.Tick-=TickFilm;
            if(play!=null)play.Content="▶  播放";
        }
        void TickFilm(object sender,EventArgs e){
            if(!inProduct||boardActive||shot==null){StopFilm();return;}
            double next=firstFrame+filmWatch.Elapsed.TotalSeconds;
            if(next>=filmLength){StopFilm();next=filmLength;}
            SeekFilm(next,false);
        }
        void SeekFilm(double position,bool manual){
            if(shot==null||film==null||film.Length==0)return;
            cursor=Math.Min(filmLength,Math.Max(0,position));
            if(manual&&filmTimer.IsEnabled){firstFrame=cursor;filmWatch.Restart();}
            int i=Array.FindLastIndex(offsets,x=>x<=cursor);i=Math.Max(i,0);
            double source=film[i].inSec+cursor-offsets[i];highlightedClip=i;
            shot.Seek(artIds[i],source);
            sceneName.Text=(i+1).ToString("00")+"   "+film[i].title;
            clockLabel.Text=Exercises.Stamp((long)cursor)+" / "+Exercises.Stamp(filmLength);
            moving=true;seek.Value=cursor;moving=false;
            for(int j=0;j<chapterButtons.Length;j++){
                var b=chapterButtons[j];b.Background=Ui.B(i==j?"#3C3026":Ui.Inset);
                b.BorderBrush=Ui.B(i==j?"#C28F56":"#303944");b.Foreground=Ui.B(i==j?Ui.Amber:Ui.Muted);
            }
            string sum=i==0?"首章从 00:00 开始":i==1?"上一段保留 "+offsets[i]+" 秒":
                i<=4?String.Join(" + ",film.Take(i).Select(c=>c.outSec-c.inSec))+" = "+offsets[i]+" 秒":"前面共 "+offsets[i]+" 秒";
            mathLabel.Text=sum+"    ·    「"+film[i].title+"」从 "+Exercises.Stamp(offsets[i])+" 开始";
        }
        void DrawComposition(Clip[] clips){
            StopFilm();composition.Children.Clear();shot=null;
            film=clips.Where(c=>c.outSec>c.inSec).ToArray();
            if(film.Length==0){composition.Children.Add(Ui.Card(Ui.Text("没有有效片段。请让出点晚于入点。",14,Ui.Muted)));return;}
            offsets=new long[film.Length];filmLength=0;artIds=new int[film.Length];
            int k=0;
            var source=Clips("chapters");
            for(int j=0;j<clips.Length;j++){
                var c=clips[j];if(c.outSec<=c.inSec)continue;
                offsets[k]=filmLength;filmLength+=c.outSec-c.inSec;
                if(!sceneIds.ContainsKey(source[j]))sceneIds[source[j]]=j%3;
                artIds[k++]=sceneIds[source[j]];
            }
            highlightedClip=Math.Max(0,Math.Min(highlightedClip,film.Length-1));
            var stage=Ui.Stack();var viewport=new Grid{Height=218};
            shot=new NightShot();viewport.Children.Add(shot);
            var line=Ui.Cols(0,-1,0);line.Margin=new Thickness(13);line.VerticalAlignment=VerticalAlignment.Top;
            sceneName=Ui.Text("",14,Ui.Ink,true);sceneName.MaxWidth=290;sceneName.TextWrapping=TextWrapping.NoWrap;sceneName.TextTrimming=TextTrimming.CharacterEllipsis;
            Ui.Id(sceneName,"playing-title");Ui.Put(line,Ui.Card(sceneName,"#DA111925",7,6,"#33798998"),0);
            var total=Ui.Text("示意动画   ·   "+Exercises.Stamp(filmLength),12,Ui.Ink);Ui.Id(total,"total-length");
            Ui.Put(line,Ui.Card(total,"#D5131924",7,6,"#33798998"),2);viewport.Children.Add(line);stage.Children.Add(viewport);
            var controls=Ui.Cols(0,-1,0);controls.Margin=new Thickness(0,7,0,8);
            play=Ui.Button("▶  播放",()=>{
                if(filmTimer.IsEnabled){StopFilm();return;}
                if(cursor>=filmLength)SeekFilm(0,false);
                firstFrame=cursor;filmWatch.Restart();filmTimer.Tick+=TickFilm;filmTimer.Start();play.Content="Ⅱ  暂停";
            },"play-video","quiet");play.Foreground=Ui.B(Ui.Amber);Ui.Put(controls,play,0);
            seek=new Slider{Minimum=0,Maximum=filmLength,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,14,0)};
            seek.ValueChanged+=(s,e)=>{if(!moving&&s==seek)SeekFilm(seek.Value,true);};Ui.Id(seek,"seek-video");Ui.Put(controls,seek,1);
            clockLabel=Ui.Text("",13,Ui.Ink,false,true);Ui.Id(clockLabel,"playing-clock");Ui.Put(controls,clockLabel,2);stage.Children.Add(controls);
            var jumps=new WrapPanel();chapterButtons=new Button[film.Length];
            for(int i=0;i<film.Length;i++){
                int at=i;
                var b=Ui.Button(Exercises.Stamp(offsets[i])+"   "+film[i].title,()=>SeekFilm(offsets[at],true),"chapter-"+i);
                b.Margin=new Thickness(0,0,7,4);b.Padding=new Thickness(10,6,10,6);b.FontSize=13;b.MaxWidth=255;b.ToolTip=film[i].title;
                jumps.Children.Add(b);chapterButtons[i]=b;
            }
            stage.Children.Add(jumps);mathLabel=Ui.Text("",13,Ui.Muted);mathLabel.Margin=new Thickness(0,4,0,0);Ui.Id(mathLabel,"chapter-math");stage.Children.Add(mathLabel);
            composition.Children.Add(Ui.Card(stage,"#131C25",12,10));
            SeekFilm(offsets[highlightedClip],false);
        }
    }
}
