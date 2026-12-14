using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Zhihuo {
    // A single cached drawing for the night walk. Changing the selection redraws only the paths.
    internal sealed class NightMap : FrameworkElement {
        readonly Course course;
        readonly Func<string,string> status;
        DrawingGroup scene;
        string selected;
        internal NightMap(Course c,Func<string,string> status){
            course=c;this.status=status;IsHitTestVisible=false;
            SizeChanged+=(s,e)=>{scene=null;InvalidateVisual();};
        }
        internal void Select(string id){selected=id;InvalidateVisual();}
        internal static Point Place(Lesson lesson,double w,double h){
            double start=Math.Min(78,h*.14),end=h-Math.Min(108,Math.Max(82,h*.17));
            return new Point(w*(.17+.33*lesson.lane),end-(end-start)*lesson.tier/2);
        }
        static Color ColorOf(string hex){return Ui.B(hex).Color;}
        static void Hills(DrawingContext dc,double w,double h,double horizon,double depth,string color,int seed){
            var path=new StreamGeometry();var random=new Random(seed);
            using(var ctx=path.Open()){
                ctx.BeginFigure(new Point(0,h),true,true);
                double drift=0;
                for(int i=0;i<=120;i++){
                    double x=i/120.0;
                    drift=drift*.81+(random.NextDouble()-.5)*depth*.22;
                    double ridge=.4*Math.Sin(x*17+seed)+.25*Math.Sin(x*30)+Math.Abs(x-.5)*1.45;
                    ctx.LineTo(new Point(x*w,horizon-depth*ridge+drift),true,false);
                }
                ctx.LineTo(new Point(w,h),true,false);
            }
            dc.DrawGeometry(Ui.B(color),null,path);
        }
        internal static DrawingGroup Landscape(double w,double h){
            var group=new DrawingGroup();
            using(var dc=group.Open()){
                var sky=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
                sky.GradientStops.Add(new GradientStop(ColorOf("#101B2A"),0));
                sky.GradientStops.Add(new GradientStop(ColorOf("#203446"),.55));
                sky.GradientStops.Add(new GradientStop(ColorOf("#685044"),.81));
                sky.GradientStops.Add(new GradientStop(ColorOf("#15222A"),1));
                dc.DrawRectangle(sky,null,new Rect(0,0,w,h));
                var luminous=new RadialGradientBrush(ColorOf("#35E8A260"),ColorOf("#00E8A260"));
                dc.DrawEllipse(luminous,null,new Point(w*.50,h*.77),w*.52,h*.25);
                var random=new Random(94);
                for(int i=0;i<w*h/2200;i++){
                    var star=new Point(random.NextDouble()*w,random.NextDouble()*h*.65);
                    double radius=random.NextDouble()*.9+.2;
                    dc.DrawEllipse(Ui.B(i%7==0?"#B7FFE5BD":"#6286ACBC"),null,star,radius,radius);
                }
                Hills(dc,w,h,h*.73,h*.14,"#293744",42);
                Hills(dc,w,h,h*.79,h*.095,"#202F39",75);
                double shore=h*.89;
                for(double x=0;x<w;){
                    double width=random.Next(8,28);
                    double height=h*(.035+random.NextDouble()*.095+Math.Abs(x/w-.5)*.11);
                    var color=Ui.B(random.Next(3)==0?"#13232E":"#172731");
                    dc.DrawRectangle(color,null,new Rect(x,shore-height,width,height+1));
                    if(random.Next(5)==0)dc.DrawRectangle(color,null,new Rect(x+width*.22,shore-height-5,width*.57,6));
                    for(double y=shore-height+5;y<shore-2;y+=6)
                        for(double col=x+3;col<x+width-2;col+=5)
                            if(random.Next(7)==0)dc.DrawRectangle(Ui.B(random.Next(3)==0?"#92F5BA73":"#54748D99"),null,new Rect(col,y,2,2));
                    x+=width;
                }
                dc.DrawRectangle(new LinearGradientBrush(ColorOf("#1D303B"),ColorOf("#101A23"),90),null,new Rect(0,shore,w,h-shore));
                for(int i=0;i<w/8;i++){
                    double x=random.NextDouble()*w;
                    for(int j=0;j<random.Next(2,9);j++){
                        double y=shore+random.NextDouble()*(h-shore);
                        dc.DrawLine(Ui.Pen(i%7==0?"#4BB58C62":"#323E6270",1),new Point(x,y),new Point(x+random.Next(2,17),y));
                    }
                }
                dc.DrawRectangle(Ui.B("#2306121B"),null,new Rect(0,0,w,h));
            }
            group.Freeze();return group;
        }
        protected override void OnRender(DrawingContext dc){
            double w=ActualWidth,h=ActualHeight;if(w<=0||h<=0)return;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h),10,10));
            if(scene==null)scene=Landscape(w,h);
            dc.DrawDrawing(scene);
            foreach(var lesson in course.lessons)foreach(var dep in lesson.deps){
                var a=Place(course.Get(dep),w,h);var b=Place(lesson,w,h);
                a.Y-=27;b.Y+=51;
                var path=new StreamGeometry();
                using(var ctx=path.Open()){
                    double middle=b.Y+(a.Y-b.Y)*.39;
                    ctx.BeginFigure(a,false,false);
                    ctx.BezierTo(new Point(a.X,middle),new Point(b.X,middle),b,true,false);
                }
                bool earned=status(dep)=="done",focus=dep==selected||lesson.id==selected;
                dc.DrawGeometry(null,Ui.Pen("#99101924",6),path);
                string color=earned?"#86C6A7":focus?"#DBA870":"#627787";
                dc.DrawGeometry(null,Ui.Pen(color,earned||focus?2:1.45),path);
                if(a.Y-b.Y>24){
                    var center=new Point((a.X+b.X)/2,(a.Y+b.Y)*.5-(a.Y-b.Y)*.0825);
                    dc.DrawEllipse(Ui.B("#182631"),Ui.Pen(color,1.3),center,3,3);
                }
            }
            if(selected!=null){
                var center=Place(course.Get(selected),w,h);
                var halo=new RadialGradientBrush(ColorOf("#45FFD69F"),ColorOf("#00F0AF72"));
                dc.DrawEllipse(halo,null,center,83,74);
            }
            dc.Pop();
        }
    }

    internal sealed class Seal : FrameworkElement {
        readonly Lesson lesson;
        readonly string status;
        internal bool Selected;
        internal Seal(Lesson lesson,string status){this.lesson=lesson;this.status=status;Width=72;Height=72;}
        static Geometry Polygon(double radius,int sides){
            var shape=new StreamGeometry();
            using(var ctx=shape.Open()){
                for(int i=0;i<sides;i++){
                    double a=i*2*Math.PI/sides-Math.PI/2;
                    var p=new Point(36+radius*Math.Cos(a),36+radius*Math.Sin(a));
                    if(i==0)ctx.BeginFigure(p,true,true);else ctx.LineTo(p,true,false);
                }
            }
            return shape;
        }
        protected override void OnRender(DrawingContext dc){
            bool done=status=="done",locked=status=="locked",final=lesson.tier==2;
            string edge=done?"#9DE0BF":locked?"#8295A6":"#F9C38B";
            string fill=done?"#224F43":locked?"#273949":"#694422";
            var center=new Point(36,36);
            if(Selected){
                dc.DrawEllipse(Ui.B("#3219130F"),Ui.Pen("#FFD29A",1.2),center,34,34);
                for(int i=0;i<4;i++){
                    double a=i*Math.PI/2;
                    dc.DrawLine(Ui.Pen("#FFE2B5",2),new Point(36+31*Math.Cos(a),36+31*Math.Sin(a)),new Point(36+37*Math.Cos(a),36+37*Math.Sin(a)));
                }
            }
            int sides=final?6:4;
            var gradient=new LinearGradientBrush(Ui.B(fill).Color,Ui.B("#111D2A").Color,80);
            dc.DrawGeometry(gradient,Ui.Pen(edge,1.6),Polygon(30,sides));
            dc.DrawGeometry(null,Ui.Pen(locked?"#465966":done?"#437C66":"#AA7F4D",1),Polygon(25,sides));
            dc.PushTransform(new TranslateTransform(25,25));dc.PushTransform(new ScaleTransform(.92,.92));
            dc.DrawGeometry(null,Ui.Pen(locked?"#B9CAD5":edge,1.85),Ui.Shape(lesson.symbol));dc.Pop();dc.Pop();
            if(done||locked){
                dc.DrawEllipse(Ui.B("#15202A"),Ui.Pen(edge),new Point(54,53),9,9);
                dc.PushTransform(new TranslateTransform(48,47));dc.PushTransform(new ScaleTransform(.5,.5));
                dc.DrawGeometry(null,Ui.Pen(edge,2.2),Ui.Shape(done?"check":"lock"));dc.Pop();dc.Pop();
            }
        }
    }

    internal sealed class SkillMap : Grid {
        sealed class Node {
            internal Lesson Lesson;
            internal Button Button;
            internal Seal Seal;
            internal Border Caption;
            internal string Status;
        }
        readonly List<Node> nodes=new List<Node>();
        readonly NightMap drawing;
        internal SkillMap(Course course,string selected,Func<string,string> status,Action<string> choose,Action<string> enter,HashSet<string> fresh){
            ClipToBounds=true;drawing=new NightMap(course,status);Children.Add(drawing);
            var canvas=new Canvas();Children.Add(canvas);
            foreach(var lesson in course.lessons){
                string id=lesson.id,mode=status(id);
                var stack=Ui.Stack();var seal=new Seal(lesson,mode);stack.Children.Add(seal);
                string color=mode=="done"?Ui.Jade:mode=="ready"?"#FFD6A1":"#C6D2DE";
                var title=Ui.Text(lesson.name,14,color,true);title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
                title.HorizontalAlignment=HorizontalAlignment.Center;
                var caption=Ui.Card(title,"#ED15212C",0,6,"#50566B79");
                caption.Padding=new Thickness(10,4,10,4);caption.Margin=new Thickness(0,-1,0,0);stack.Children.Add(caption);
                var b=Ui.Button("",()=>choose(id),"node-"+id,"quiet");
                b.Content=stack;b.Padding=new Thickness(0);b.Width=148;
                b.ToolTip=lesson.branch+"  ·  "+lesson.name+"  ·  "+lesson.minutes+" 分钟";
                b.MouseDoubleClick+=(s,e)=>{if(mode!="locked"){e.Handled=true;enter(id);}};
                b.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&mode!="locked"){e.Handled=true;enter(id);}};
                AutomationProperties.SetName(b,lesson.name+"，"+(mode=="ready"?"可练习":mode=="done"?"已点亮":"未解锁"));
                canvas.Children.Add(b);nodes.Add(new Node{Lesson=lesson,Button=b,Seal=seal,Caption=caption,Status=mode});
                if(fresh.Contains(id)&&SystemParameters.ClientAreaAnimation)
                    seal.BeginAnimation(OpacityProperty,new DoubleAnimation(.35,1,new Duration(TimeSpan.FromMilliseconds(650))){AutoReverse=true,RepeatBehavior=new RepeatBehavior(2),FillBehavior=FillBehavior.Stop});
            }
            Select(selected);
            SizeChanged+=(s,e)=>{
                double width=Math.Min(170,ActualWidth*.32);
                foreach(var node in nodes){
                    var p=NightMap.Place(node.Lesson,ActualWidth,ActualHeight);
                    node.Button.Width=width;node.Caption.MaxWidth=width-5;
                    Canvas.SetLeft(node.Button,p.X-width/2);Canvas.SetTop(node.Button,p.Y-37);
                }
            };
        }
        internal void Select(string id){
            drawing.Select(id);
            foreach(var node in nodes){
                bool selected=node.Lesson.id==id;
                node.Seal.Selected=selected;node.Seal.InvalidateVisual();
                node.Caption.BorderBrush=Ui.B(selected?"#D6A570":"#50566B79");
                node.Caption.Background=Ui.B(selected?(node.Status=="done"?"#16362E":"#382D23"):"#ED15212C");
            }
        }
    }
}
