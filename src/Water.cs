using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;
public class Water:FrameworkElement{
 public bool Light,Warn;public int Mode;
 protected override void OnRender(DrawingContext d){
 double w=ActualWidth,h=ActualHeight;if(w<2||h<2)return;
 var ink=Light?"#147C79":"#2EC4B6";string gold=Light?"#99773A":"#C8A96E";string jade=Warn?"#E09F3E":ink;
 Brush b(string hex,double opacity=1){var x=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)){Opacity=opacity};x.Freeze();return x;}
 Pen pen(string hex,double opacity,double thick=1){var p=new Pen(b(hex,opacity),thick){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};p.Freeze();return p;}
 Point polar(double x,double y,double r,double a)=>new Point(x+Math.Cos(a)*r,y+Math.Sin(a)*r);
 void ring(double x,double y,double r,int n,double alpha){
 var c=new Point(x,y);d.DrawEllipse(null,pen(jade,.26*alpha),c,r,r);d.DrawEllipse(null,pen(jade,.18*alpha),c,r*.86,r*.86);
 for(int i=0;i<n;i++){double a=i*Math.PI*2/n;bool key=i%(n/12)==0;double inset=key?0.87:0.953;
 d.DrawLine(pen(key?gold:jade,(key?.85:.42)*alpha,key?1.5:.8),polar(x,y,r*inset,a),polar(x,y,r*.99,a));}}
 void mark(double x,double y,double size){
 d.PushTransform(new TranslateTransform(x-size/2,y-size/2));d.PushTransform(new ScaleTransform(size/128,size/128));
 d.DrawGeometry(null,pen(gold,.95,4.5),Geometry.Parse("M 81,10 A 57,57 0 1 1 47,10"));
 d.DrawGeometry(b(jade,.09),pen(jade,1,5.2),Geometry.Parse("M64,20 C58,36 29,52 34,76 C40,108 88,110 94,76 C99,53 70,36 64,20 Z"));
 d.DrawGeometry(null,pen(jade,1,5),Geometry.Parse("M34,76 C55,50 72,96 94,66"));
 d.DrawEllipse(b(gold),null,new Point(64,52),7,7);d.Pop();d.Pop();}
 if(Mode==1){mark(w/2,h/2,Math.Min(w,h));return;}
 d.PushClip(new RectangleGeometry(new Rect(0,0,w,h),16,16));
 if(Mode==2){ring(w*.22,h*.91,Math.Min(w*.78,h*.74),96,.42);ring(w*.22,h*.91,Math.Min(w*.62,h*.58),60,.35);}
 if(Mode==0){
 var center=new Point(w-Math.Min(w*.225,193),h*.465);double r=Math.Min(h*.374,w*.15);
 var gl=new RadialGradientBrush(((SolidColorBrush)b(jade)).Color,Colors.Transparent){Opacity=Light?.09:.19};
 d.DrawEllipse(gl,null,center,r*2.05,r*1.93);var rand=new Random(915);for(int i=0;i<68;i++){double x=w*(.40+.60*rand.NextDouble()),y=h*rand.NextDouble();double rad=.4+rand.NextDouble()*.9;d.DrawEllipse(b(i%4==1?gold:jade,.44),null,new Point(x,y),rad,rad);}
 ring(center.X,center.Y,r*1.1,120,.82);
 d.DrawEllipse(null,pen(gold,.32,1),center,r*.845,r*.845);
 d.DrawEllipse(b(jade,.026),pen(jade,.35),center,r*.75,r*.75);
 for(int i=0;i<4;i++){var p=polar(center.X,center.Y,r*.845,i*Math.PI/2);d.DrawEllipse(b(gold),null,p,2.2,2.2);}
 for(int i=0;i<16;i++){
 var geom=new StreamGeometry();using(var c=geom.Open()){
 double a=(-.94+.046*i)*Math.PI;c.BeginFigure(polar(center.X,center.Y,r*.68,a),false,false);
 c.ArcTo(polar(center.X,center.Y,r*.68,a+.128),new Size(r*.68,r*.68),0,false,SweepDirection.Clockwise,true,false);}
 d.DrawGeometry(null,pen(jade,.06+i*.05,1.5),geom);}
 d.DrawEllipse(new RadialGradientBrush(((SolidColorBrush)b(jade)).Color,Colors.Transparent){Opacity=.17},null,center,r*.71,r*.71);
 d.DrawImage(Shell.Stamp,new Rect(center.X-r*.57,center.Y-r*.57,r*1.14,r*1.14));
 for(int i=0;i<5;i++)d.DrawEllipse(null,pen(jade,.25-.038*i),new Point(center.X,center.Y+r*.78),r*(.55+i*.31),r*(.09+i*.067));
 }
 for(int k=0;k<(Mode==2?12:24);k++){
 var geo=new StreamGeometry();using(var c=geo.Open()){
 for(int i=0;i<=150;i++){double f=i/150.0;
 double y=h*(.87+.094*Math.Sin(f*9.4+k*.066)+.041*Math.Cos(19*f+k*.06)+k*.0055-.105*Math.Exp(-Math.Pow((f-.57)*7,2))+.038*Math.Sin(f*14-k*.06));var p=new Point(f*w,y);
 if(i==0)c.BeginFigure(p,false,false);else c.LineTo(p,true,false);}}
 d.DrawGeometry(null,pen(k==5||k==17?gold:jade,Mode==2?.14:k==5?.38:.13,.84),geo);}
 d.Pop();
 }}
