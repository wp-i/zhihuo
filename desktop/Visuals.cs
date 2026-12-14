using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Zhihuo {
    internal static class Ui {
        internal const string Bg="#10151B", Panel="#1A212A", Inset="#111820", Edge="#333F4B", Ink="#F4F0E8",
            Muted="#B3BCC3", Dim="#929EA8", Amber="#F1B776", Jade="#86D2AE", Red="#F0A595";
        internal static readonly FontFamily Sans=new FontFamily("Microsoft YaHei UI, Segoe UI");
        internal static readonly FontFamily Mono=new FontFamily("Consolas, Microsoft YaHei UI");
        static readonly Dictionary<string,SolidColorBrush> colors=new Dictionary<string,SolidColorBrush>();
        static Style buttonStyle;
        internal static SolidColorBrush B(string hex){
            SolidColorBrush b;if(!colors.TryGetValue(hex,out b)){b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();colors[hex]=b;}return b;
        }
        internal static Pen Pen(string hex,double width=1){var p=new Pen(B(hex),width);p.Freeze();return p;}
        internal static void Id(FrameworkElement el,string value){AutomationProperties.SetAutomationId(el,value);}
        internal static TextBlock Text(string value,double size=14,string color=Ink,bool bold=false,bool mono=false){
            return new TextBlock{Text=value??"",FontFamily=mono?Mono:Sans,FontSize=size,Foreground=B(color),LineHeight=Math.Ceiling(size*(mono?1.4:1.52)),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        }
        internal static T Gap<T>(T el,double bottom=8) where T:FrameworkElement {el.Margin=new Thickness(0,0,0,bottom);return el;}
        internal static StackPanel Stack(){return new StackPanel();}
        internal static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
        internal static Border Card(UIElement child,string fill=Panel,double pad=16,double radius=8,string edge=Edge){
            return new Border{Child=child,Background=B(fill),BorderBrush=B(edge),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad)};
        }
        internal static Grid Cols(params double[] specs){
            var g=new Grid();foreach(var w in specs)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w<0?new GridLength(-w,GridUnitType.Star):w==0?GridLength.Auto:new GridLength(w)});return g;
        }
        internal static void Put(Grid g,UIElement e,int col){Grid.SetColumn(e,col);g.Children.Add(e);}
        internal static Button Button(string label,Action action,string id=null,string kind="default"){
            if(buttonStyle==null)buttonStyle=(Style)XamlReader.Parse(
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='outer' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='7' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' RecognizesAccessKey='False'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='outer' Property='BorderBrush' Value='#B78E64'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='outer' Property='Opacity' Value='.76'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='outer' Property='BorderBrush' Value='#F3C499'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.52'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
            bool primary=kind=="primary",quiet=kind=="quiet",on=kind=="on";
            var b=new Button{Content=label,Style=buttonStyle,FontFamily=Sans,FontSize=14,FontWeight=primary?FontWeights.SemiBold:FontWeights.Normal,
                Padding=new Thickness(quiet?8:14,quiet?5:9,quiet?8:14,quiet?5:9),Cursor=System.Windows.Input.Cursors.Hand,
                BorderThickness=new Thickness(1),BorderBrush=B(primary?"#E7B381":quiet?"#00000000":on?"#6B503A":"#454F59"),
                Background=B(primary?Amber:quiet?"#00000000":on?"#3A3028":"#252D35"),
                Foreground=B(primary?"#291E14":on?"#FFD4A5":quiet?Muted:Ink),VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center};
            if(id!=null)Id(b,id);
            if(action!=null)b.Click+=(s,e)=>action();
            return b;
        }
        internal static TextBox Field(string text,string id,Action<string> onChange,bool mono=true) {
            var box=new TextBox{Text=text??"",FontFamily=mono?Mono:Sans,Background=B(Inset),Foreground=B(Ink),
                BorderBrush=B("#4A555F"),BorderThickness=new Thickness(1),Padding=new Thickness(9,7,9,7),CaretBrush=B(Amber),
                SelectionBrush=B("#68543D"),FontSize=14,VerticalContentAlignment=VerticalAlignment.Center};
            Id(box,id);box.TextChanged+=(s,e)=>onChange(box.Text);return box;
        }
        static Style scrollBarStyle;
        internal static ScrollViewer Scroll(UIElement content){
            if(scrollBarStyle==null)scrollBarStyle=(Style)XamlReader.Parse(@"
                <Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>
                  <Style.Triggers>
                    <Trigger Property='Orientation' Value='Vertical'>
                      <Setter Property='Width' Value='10'/>
                      <Setter Property='Background' Value='Transparent'/>
                      <Setter Property='Template'>
                        <Setter.Value>
                          <ControlTemplate TargetType='ScrollBar'>
                            <Grid Background='Transparent' Margin='2,1'>
                              <Track Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
                                <Track.DecreaseRepeatButton>
                                  <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/>
                                </Track.DecreaseRepeatButton>
                                <Track.Thumb>
                                  <Thumb MinHeight='24' Background='#526070'>
                                    <Thumb.Template>
                                      <ControlTemplate TargetType='Thumb'>
                                        <Border CornerRadius='3' Background='{TemplateBinding Background}'/>
                                      </ControlTemplate>
                                    </Thumb.Template>
                                  </Thumb>
                                </Track.Thumb>
                                <Track.IncreaseRepeatButton>
                                  <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/>
                                </Track.IncreaseRepeatButton>
                              </Track>
                            </Grid>
                          </ControlTemplate>
                        </Setter.Value>
                      </Setter>
                    </Trigger>
                  </Style.Triggers>
                </Style>");
            var scroll=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
            scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=scrollBarStyle;
            return scroll;
        }
        internal static void Rule(Panel parent){parent.Children.Add(new Border{Height=1,Background=B(Edge),Margin=new Thickness(0,9,0,10)});}
        static readonly Dictionary<string,string> glyphs=new Dictionary<string,string>{
            {"brand","M12,22 L12,10 M12,15 L4,8 4,3 10,8 M12,11 L18,3 21,4 19,11 12,17"},
            {"trim","M4,6 L4,18 M20,6 L20,18 M4,12 L20,12 M8,8 L4,12 8,16 M16,8 L20,12 16,16"},
            {"object","M9,4 L7,4 7,9 4,12 7,15 7,20 9,20 M15,4 L17,4 17,9 20,12 17,15 17,20 15,20"},
            {"digits","M3,4 L10,4 10,20 3,20 Z M15,4 L21,4 21,12 15,12 15,20 22,20"},
            {"line","M3,6 L12,6 M3,12 L16,12 M3,18 L21,18 M17,4 L21,7 17,10"},
            {"clock","M12,3 A9,9 0 1 1 11.99,3 M12,6 L12,12 16,14"},
            {"layers","M3,6 L10,6 12,9 21,9 M3,12 L9,12 11,15 21,15 M3,18 L7,18 9,21 21,21"},
            {"film","M3,6 L21,6 21,19 3,19 Z M3,10 L21,10 M8,6 L11,10 M14,6 L17,10 M8,15 L16,15"},
            {"lock","M6,10 L18,10 18,20 6,20 Z M8,10 L8,7 A4,4 0 0 1 16,7 L16,10 M12,14 L12,16"},
            {"check","M4,12 L9,17 20,6"}};
        internal static Geometry Shape(string name){return Geometry.Parse(glyphs[name]);}
        internal static FrameworkElement Glyph(string name,double size,string color){
            var c=new Canvas{Width=24,Height=24};c.Children.Add(new Path{Data=Shape(name),Stroke=B(color),StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});
            return new Viewbox{Width=size,Height=size,Child=c,VerticalAlignment=VerticalAlignment.Center};
        }
    }

}
