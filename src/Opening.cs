using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public partial class Shell {
 Opening opening;
 internal void Introduce(string[] args){
  if(opening!=null || !Opening.Wanted(args,SystemParameters.ClientAreaAnimation,SystemParameters.HighContrast))return;
  var root=(Border)Content;
  var dashboard=root.Child;
  try {
   // The dashboard is already loading. Keep it mounted throughout the dissolve.
   var art=new Opening(this);
   var host=new Grid();
   root.Child=null;
   host.Children.Add(dashboard);
   host.Children.Add(art);
   root.Child=host;
   opening=art;
  } catch(Exception e) {
   if(dashboard is FrameworkElement view && view.Parent is Grid host)host.Children.Remove(dashboard);
   root.Child=dashboard;
   C.Log("跳过片头",C.Human(e));
  }
 }
 protected override void OnPreviewKeyDown(KeyEventArgs e){
  if(opening!=null){
   opening.Dismiss();
   if(e.Key==Key.Escape||e.Key==Key.Space||e.Key==Key.Enter)e.Handled=true;
  }
  base.OnPreviewKeyDown(e);
 }
 // One overlay per foreground launch. Background work and the in-app elevation
 // handoff never mount it. No global rendering event or idle animation survives.
 sealed class Opening:Grid {
  public static bool Wanted(string[] args,bool motion,bool contrast)=>
   motion&&!contrast&&(args.Length==0||(args.Length==1&&args[0]=="--admin"));
  internal const double Duration=1.76;
  readonly Shell owner;
  readonly DispatcherTimer watchdog;
  readonly Stopwatch time=new Stopwatch();
  readonly LakeLight art;
  readonly Border plate;
  readonly TextBlock hint;
  readonly bool lightweight;
  bool finished,subscribed;
  double previousTick;
  TimeSpan lastFrame=TimeSpan.MinValue;

  public Opening(Shell window){
   owner=window;
   BitmapImage lake=new BitmapImage();
   using(var stream=typeof(Shell).Assembly.GetManifestResourceStream("overture")){
    lake.BeginInit();
    lake.CacheOption=BitmapCacheOption.OnLoad;
    lake.StreamSource=stream;
    lake.EndInit();
    lake.Freeze();
   }
   var paint=new ImageBrush(lake){Stretch=Stretch.UniformToFill};
   paint.Freeze();
   Background=Hex("#0B1923");
   plate=new Border{Background=paint};
   Children.Add(plate);
   SizeChanged+=(s,e)=>Clip=new RectangleGeometry(new Rect(e.NewSize),15,15);
   lightweight=RenderCapability.Tier==0||RenderOptions.ProcessRenderMode==RenderMode.SoftwareOnly;
   art=new LakeLight(window.serif,window.mono,lightweight);
   Children.Add(art);
   if(lightweight)art.AddHighlights(this);
   hint=new TextBlock{Text="点击跳过   Esc",FontSize=12,Foreground=Hex("#B1D9E7E5"),
     HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,26,20)};
   Children.Add(hint);
   System.Windows.Automation.AutomationProperties.SetName(this,"清晏启动画面，按 Esc 跳过");
   // Prevent a stranded overlay if the display goes away during startup.
   watchdog=new DispatcherTimer(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromSeconds(2.6)};
   watchdog.Tick+=(s,e)=>Dismiss();
   PreviewMouseDown+=(s,e)=>{e.Handled=true;Dismiss();};
   Loaded+=Begin;
   Unloaded+=(s,e)=>Dismiss();
  }
  void Begin(object sender,RoutedEventArgs e){
   if(finished||watchdog.IsEnabled)return;
   if(owner.WindowState==WindowState.Minimized){Dismiss();return;}
   owner.StateChanged+=OnState;
   owner.Closed+=Closed;
   owner.ContentRendered+=Ready;
   watchdog.Start();
  }
  void Ready(object sender,EventArgs e){
   owner.ContentRendered-=Ready;
   if(finished||subscribed)return;
   subscribed=true;
   CompositionTarget.Rendering+=Frame;
  }
  void OnState(object s,EventArgs e){if(owner.WindowState==WindowState.Minimized)Dismiss();}
  void Closed(object s,EventArgs e)=>Dismiss();
  void Frame(object s,EventArgs e){
   var now=((RenderingEventArgs)e).RenderingTime;
   if(now==lastFrame||finished)return;
   lastFrame=now;
   if(!time.IsRunning){time.Start();return;}
   // Carry on from the last drawn position after a scheduling stall. Don't
   // race through the missed phases; the watchdog still bounds total time.
   double elapsed=time.Elapsed.TotalSeconds;
   double t=art.Seconds+Math.Min(.050,elapsed-previousTick);
   previousTick=elapsed;
   if(t>=(lightweight?1.2:Duration)){Dismiss();return;}
   SetTime(t);
  }
  internal void SetTime(double t){
   art.Seconds=t;
   if(lightweight){art.Trace(t);return;}
   art.InvalidateVisual();
   hint.Opacity=art.Opacity=1-LakeLight.Ease(t,1.23,1.51);
   plate.Opacity=1-.79*LakeLight.Ease(t,1.31,1.63);
   Opacity=1-LakeLight.Ease(t,1.47,Duration);
  }
  public void Dismiss(){
   if(finished)return;
   finished=true;
   watchdog.Stop();
   owner.ContentRendered-=Ready;
   if(subscribed){CompositionTarget.Rendering-=Frame;subscribed=false;}
   time.Stop();
   owner.StateChanged-=OnState;
   owner.Closed-=Closed;
   owner.opening=null;
   if(Parent is Grid host)host.Children.Remove(this);
  }
 }

 // WPF renders only the light, lettering and water strokes each frame.
 // The illustrated silk landscape is a separate, stationary background.
 sealed class LakeLight:FrameworkElement {
  internal double Seconds;
  static readonly Brush gold=Hex("#FFDA89"),foam=Hex("#BAFFED"),white=Hex("#FFF7DD");
  static readonly Brush amber=Glow(255,184,78),jade=Glow(74,240,212);
  static readonly Pen thread=Hair(gold,1.15);
  static readonly Pen warmWater=Reflection(255,214,136),coolWater=Reflection(160,255,235);
  // A group-opacity push per ripple or mote would create more than 150
  // intermediate surfaces every frame. Reuse frozen brushes with varying alpha.
  static readonly Brush[] glints=Palette(gold),crests=Palette(foam),points=Palette(white);
  static readonly Brush[] sunlight=Palette(amber),mist=Palette(jade);
  static Brush[] Palette(Brush source){
   var colors=new Brush[65];
   for(int i=0;i<colors.Length;i++){
    Brush brush=source.Clone();
    brush.Opacity=i/64.0;
    brush.Freeze();colors[i]=brush;
   }
   return colors;
  }
  static int Shade(double a)=>(int)(Math.Max(0,Math.Min(1,a))*64+.5);
  static Pen Reflection(byte r,byte g,byte b){
   var brush=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
   byte[] alpha={0,8,102,23,152,78,220,52,195,32,93,8,0};
   for(int i=0;i<alpha.Length;i++)
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(alpha[i],r,g,b),i/(alpha.Length-1.0)));
   return Hair(brush,1.05);
  }
  readonly Geometry[] letters;
  readonly PathGeometry side;
  readonly Point[] outline=new Point[49];
  static Pen Hair(Brush ink,double width){
   var p=new Pen(ink,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
   p.Freeze();
   return p;
  }
  static Brush Glow(byte r,byte g,byte b){
   var gradient=new RadialGradientBrush();
   gradient.GradientStops.Add(new GradientStop(Color.FromArgb(220,r,g,b),0));
   gradient.GradientStops.Add(new GradientStop(Color.FromArgb(64,r,g,b),.38));
   gradient.GradientStops.Add(new GradientStop(Color.FromArgb(0,r,g,b),1));
   gradient.Freeze();
   return gradient;
  }
  // On systems without acceleration keep the lake and wordmark still. Only
  // the small highlights move, so no full-window dissolve is needed.
  readonly bool still;
  readonly TranslateTransform[] lights=new TranslateTransform[2];
  internal void AddHighlights(Grid host){
   for(int i=0;i<2;i++){
    lights[i]=new TranslateTransform();
    var core=new Border{Width=5,Height=5,CornerRadius=new CornerRadius(3),Background=white};
    host.Children.Add(new Border{Width=38,Height=38,Background=amber,Child=core,
      HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
      RenderTransform=lights[i]});
   }
   SizeChanged+=(s,e)=>Trace(Seconds);
  }
  internal void Trace(double t){
   var scale=Math.Min(ActualWidth/1070,ActualHeight/810);
   double offset=.172*Math.Max(ActualHeight,ActualWidth/1.5);
   side.GetPointAtFractionLength(Ease(t,0,1.14),out Point p,out Point tangent);
   lights[0].X=-p.X*scale;lights[1].X=p.X*scale;
   lights[0].Y=lights[1].Y=offset+(p.Y-385)*scale;
  }
  public LakeLight(FontFamily book,FontFamily code,bool lightweight){
   still=lightweight;
   // Keep the title sharp across mixed DPI screens. Draw outlines at the
   // final scale rather than resampling a texture with baked-in lettering.
   Geometry Type(string text,FontFamily family,double size){
    var type=new FormattedText(text,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
      new Typeface(family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),size,white,1.0);
    var outline=type.BuildGeometry(new Point(0,0));
    var box=outline.Bounds;
    var centered=new GeometryGroup{Transform=new TranslateTransform(-box.X-box.Width/2,-box.Y-box.Height/2)};
    centered.Children.Add(outline);centered.Freeze();
    return centered;
   }
   letters=new[]{Type("清",book,57),Type("晏",book,57),Type("Q I N G Y A N",code,13)};
   // One half of the actual jade badge, in its original 128-unit coordinates.
   side=PathGeometry.CreateFromGeometry(Geometry.Parse("M 0,3 C 14,17 34,23 52,26 Q 58,26 58,34 C 60,79 44,106 0,126"));
   side.Freeze();
   for(int i=0;i<outline.Length;i++)side.GetPointAtFractionLength(i/48.0,out outline[i],out Point tangent);
  }
  internal static double Ease(double t,double from,double to){
   double u=Math.Max(0,Math.Min(1,(t-from)/(to-from)));
   return u*u*(3-2*u);
  }
  static void Light(DrawingContext d,Brush ink,double x,double y,double w,double h,double alpha){
   if(alpha<=.001)return;
   var tone=ink==amber?sunlight:ink==jade?mist:points;
   d.DrawEllipse(tone[Shade(alpha)],null,new Point(x,y),w,h);
  }
  void Seal(DrawingContext d,double t){
   var reveal=Ease(t,.03,.74);
   var trace=Ease(t,0,.76);
   var shine=1-Ease(t,.65,1.12);
   Light(d,jade,0,66,163,136,.10+.17*reveal);
   d.PushOpacity(.07+.93*reveal);
   d.DrawImage(Stamp,new Rect(-64,0,128,128));
   d.Pop();
   if(shine<=0)return;
   // Paired glints travel down the two sides of the shield at equal arc length.
   side.GetPointAtFractionLength(trace,out Point point,out Point tangent);
   for(int i=-1;i<=1;i+=2){
    d.PushTransform(new ScaleTransform(i,1));
    d.PushOpacity(shine);
    var path=new StreamGeometry();
    using(var g=path.Open()){
     g.BeginFigure(new Point(0,3),false,false);
     int n=(int)(trace*48);
     for(int k=1;k<=n;k++)g.LineTo(outline[k],true,true);
     g.LineTo(point,true,true);
    }
    path.Freeze();
    d.DrawGeometry(null,thread,path);
    Light(d,amber,point.X,point.Y,19,19,.9);
    d.DrawEllipse(white,null,point,2.1,2.1);
    d.Pop();
    d.Pop();
   }
  }
  void Title(DrawingContext d,double t){
   for(int i=0;i<2;i++){
    double fade=Ease(t,.25+.10*i,.78+.10*i);
    d.PushOpacity(fade);
    d.PushTransform(new TranslateTransform((2*i-1)*(38-4*fade),0));
    d.DrawGeometry(HexTitle,null,letters[i]);
    d.Pop();d.Pop();
   }
   double spread=Ease(t,.51,1.04);
   d.PushOpacity(spread);
   d.PushTransform(new TranslateTransform(0,57));
   d.DrawGeometry(gold,null,letters[2]);
   for(int i=-1;i<=1;i+=2){
    double edge=i*(65+44*spread);
    d.DrawLine(thread,new Point(65*i,0),new Point(edge,0));
    d.DrawEllipse(gold,null,new Point(edge,0),1.6,1.6);
   }
   d.Pop();d.Pop();
  }
  static readonly Brush HexTitle=Hex("#F5FBF6");
  static void Lake(DrawingContext d,double t){
   // Perspective compresses each wave in depth. Offset phases across the
   // reflection break the light into short, independently shimmering facets.
   var intensity=Ease(t,.04,.83);
   Light(d,amber,0,0,178,18,.42*intensity);
   Light(d,jade,0,0,281,42,.35*intensity);
   Light(d,amber,0,34,43,112,intensity*.22);
   for(int i=0;i<122;i++){
    double depth=(i+.5)/122;
    double y=1+depth*depth*202;
    double phase=i*2.39996+t*(2.3+1.6*Math.Sin(i*7.11));
    double x=(.76*Math.Sin(i*i*1.33)+.24*Math.Cos(phase))*(9+depth*42);
    double a=Ease(t,.21*depth,.21*depth+.7)*(1-.85*depth)*(.53+.34*Math.Sin(phase));
    double length=(2.5+4*depth)*(1+.73*Math.Sin(phase*.69));
    int level=Shade(a);
    if(level>0)d.DrawRectangle((i%4==0?crests:glints)[level],null,
      new Rect(x-length,y-.5,2*length,i%4==0?.82:1.15));
   }
   for(int i=0;i<3;i++){
    double age=t-.09-.31*i;
    if(age<=0)continue;
    double distance=Math.Sqrt(age);
    double power=Ease(age,0,.16)*(1-Ease(age,.35,1.42));
    if(power<=0)continue;
    double width=distance*193;
    double height=distance*22;
    d.PushOpacity(.71*power);
    d.DrawEllipse(null,i==1?warmWater:coolWater,new Point(0,94),width,height);
    d.Pop();
    Light(d,i==1?amber:jade,0,94+height,width*.52,3,.53*power);
    Light(d,i==1?amber:jade,0,94-height,width*.64,2,.37*power);
   }
  }
  protected override void OnRender(DrawingContext d){
   double h=ActualHeight,w=ActualWidth;
   if(h<1||w<1)return;
   double scale=Math.Min(w/1070,h/810);
   double horizon=h*.5+(.672-.5)*Math.Max(h,w/1.5);
   double t=still?1.12:Seconds;
   d.PushTransform(new TranslateTransform(w*.5,horizon));
   d.PushTransform(new ScaleTransform(scale,scale));
   Lake(d,t);
   // A few warm flecks rising in the mist, away from the letterforms.
   for(int i=0;i<18;i++){
    double phase=i*2.39996;
    double offset=1.1+Math.Sin(i*7.8);
    double y=-(30+137*offset+t*(14+offset*9));
    double x=(i%2==0?-1:1)*(110+38*offset+39*Math.Sin(phase+t*.44));
    double a=(.44+.36*Math.Sin(phase+t*3.8))*Ease(t,.02,.54);
    Light(d,amber,x,y,4,4,a);
    Light(d,white,x,y,.68,.68,a);
   }
   d.PushTransform(new TranslateTransform(0,-385));
   Seal(d,t); d.Pop();
   d.PushTransform(new TranslateTransform(0,-186));
   Title(d,t); d.Pop();
   // Highlight the little gold moon in the badge when the seal closes.
   Light(d,amber,10,-346,36,36,Ease(t,.52,.77)*(1-Ease(t,.77,1.36)));
   d.Pop(); d.Pop();
  }
 }
}
