using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Data;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Shell;
public partial class Shell{
 static BitmapImage stampImage;
 public static BitmapImage Stamp{
  get{if(stampImage==null)using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("jade")){
   var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=stream;b.EndInit();b.Freeze();stampImage=b;}
  return stampImage;}
 }
 // Split each mark into a silhouette and a second optically aligned detail.
 static readonly string[] paths={
  "M3 11L11 3Q12 2 13 3L21 11V19Q21 21 19 21H5Q3 21 3 19Z",
  "M12 2C15 4 18 5 21 5V11Q21 18 12 22Q3 18 3 11V5Q7 5 12 2Z",
  "M18 3L12 10M9 8L16 13L12 18Q9 22 2 20Q5 18 5 14ZM6 12L13 17",
  "M5 18A9.5 9.5 0 1 1 19 18Q18 19 17 19H7Q6 19 5 18Z",
  "M5 3H19Q22 3 22 6V16Q22 19 19 19H5Q2 19 2 16V6Q2 3 5 3ZM2 8H22",
  "M4 3H9Q10 3 10 4V9Q10 10 9 10H4Q3 10 3 9V4Q3 3 4 3ZM3 15Q3 14 4 14H9Q10 14 10 15V20Q10 21 9 21H4Q3 21 3 20ZM15 14H20Q21 14 21 15V20Q21 21 20 21H15Q14 21 14 20V15Q14 14 15 14Z",
  "M2 16V6Q2 3 5 3H19Q22 3 22 6V16Q22 18 20 18H4Q2 18 2 16ZM8 21H16M12 18V21",
  "M12 2A10 10 0 1 0 12 22A10 10 0 1 0 12 2ZM12 2C6 7 6 17 12 22C18 17 18 7 12 2Z",
  "M7 4H5Q3 4 3 6V19Q3 21 5 21H19Q21 21 21 19V6Q21 4 19 4H17M8 2H16V6H8Z",
  "M3 10A9.1 9.1 0 1 1 4 17M3 4V10H9",
  "M2 6H6M11 6H22M2 12H14M19 12H22M2 18H6M11 18H22",
  "M10 3Q11 11 19 12Q11 13 10 21Q9 13 1 12Q9 11 10 3Z",
  folderStroke
 };
 static readonly string[] detailPaths={
  "M9 16H15","M8 12L11 15L16.5 9","M17 16H22M15 20H19M5 4V8M3 6H7",
  "M11 14L17 8M6 11H7M11 6V7M17 13H18","M10 11L14 15M14 11L10 15",
  "M17.5 2L22 6.5L17.5 11L13 6.5Z","M5 11H8L10 7L13 14L15 10H19","M2 12H22",
  "M6 13H9L11 10L13 16L15 13H18","M12 7V12L16 14",
  "M6 6A2.5 2.5 0 1 0 11 6A2.5 2.5 0 1 0 6 6M14 12A2.5 2.5 0 1 0 19 12A2.5 2.5 0 1 0 14 12M6 18A2.5 2.5 0 1 0 11 18A2.5 2.5 0 1 0 6 18",
  "M18 2V8M15 5H21M19 16V20M17 18H21","M6 15H11"
 };
 FrameworkElement NavMark(int index,bool on=false){
  var grid=new Grid{Height=24,Width=24};
  void layer(string data,string key,double thick,bool tint){
   var p=new System.Windows.Shapes.Path{Data=InkPath(data),Stroke=B(key),StrokeThickness=thick,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
   if(tint)p.Fill=B("tint");
   grid.Children.Add(p);
  }
  layer(paths[index],on?"teal":"sub",1.75,on&&index!=2&&index!=10);
  layer(detailPaths[index],on?"gold":"accentSoft",1.95,false);
  return new Viewbox{Width=20,Height=20,Child=grid,VerticalAlignment=VerticalAlignment.Center};
 }
 void PlaceRail(DockPanel main){
  sidebar=new Border{Width=196,Background=B("deep"),BorderBrush=B("line"),BorderThickness=M(0,0,1),CornerRadius=new CornerRadius(16,0,0,16)};
  var col=new DockPanel{Margin=M(11,0,11,11)};sidebar.Child=col;
  brandName=V(T("清 晏",24,"ink",true),T("Q I N G Y A N",9.5,"gold",false,true));
  brandName.Margin=M(11,0,0,0);
  var brand=H(new Image{Source=Stamp,Width=42,Height=42},brandName);
  brand.Height=83;brand.Background=Brushes.Transparent;Drag(brand);Place(col,brand,Dock.Top);
  rail=V();rail.VerticalAlignment=VerticalAlignment.Top;nav=new System.Collections.Generic.List<Button>();
  for(int i=0;i<pages.Length;i++){int action=i;
   var n=Btn("",()=>Go(action),2);n.HorizontalContentAlignment=HorizontalAlignment.Stretch;n.Margin=M(0,1,0,1);n.Padding=M(0);n.Height=38;nav.Add(n);}
  var labels=new System.Collections.Generic.List<TextBlock>();
  void section(string name,params int[] ids){
   var line=new DockPanel{Margin=M(12,7,12,5)};
   var label=T(name,11.5,"muted");labels.Add(label);label.Margin=M(0,0,10,0);
   Place(line,label,Dock.Left);line.Children.Add(new Border{Height=1,Background=B("line")});
   rail.Children.Add(line);
   foreach(int i in ids)rail.Children.Add(nav[i]);
  }
  rail.Children.Add(nav[0]);
  section("存储与应用",12,2,11,5);
  section("监控与防护",6,7,3,1,4,8);
  section("管理",9,10);
  col.Children.Add(Scroll(rail));
  fitRail=()=>{
   if(!ReferenceEquals(col.Parent,sidebar))return;
   sidebar.Width=folded?72:main.ActualWidth>0&&main.ActualWidth<1120?172:196;
   brandName.Visibility=folded?Visibility.Collapsed:Visibility.Visible;
   brand.Margin=M(folded?3:9,0,0,0);
   var available=col.ActualHeight>0?col.ActualHeight:Height-14;
   brand.Height=available<715?66:82;
   foreach(var label in labels)label.Visibility=folded?Visibility.Collapsed:Visibility.Visible;
   double h=Math.Max(27,Math.Min(48,Math.Floor((available-brand.Height-(folded?44:95))/13)-2));
   for(int i=0;i<nav.Count;i++){nav[i].Height=h;if(nav[i].Content!=null&&(nav[i].ToolTip!=null)!=folded)PaintNav(nav[i],i,page==i);}
  };
  col.SizeChanged+=(s,e)=>fitRail?.Invoke();main.SizeChanged+=(s,e)=>fitRail?.Invoke();Place(main,sidebar,Dock.Left);fitRail();
 }
 void PaintNav(Button item,int i,bool hot){
  item.Background=hot?B("sel"):Brushes.Transparent;item.BorderThickness=M();
  var text=T(pages[i],14,hot?"teal":"sub");text.FontWeight=hot?FontWeights.SemiBold:FontWeights.Normal;text.Margin=M(13,0,0,0);
  item.Content=H(new Border{Width=3,Height=17,Margin=M(0,0,folded?11:13),Background=hot?B("teal"):Brushes.Transparent,CornerRadius=new CornerRadius(2)},NavMark(i,hot),folded?null:text);
  item.ToolTip=folded?pages[i]:null;
  Label(item,pages[i]);System.Windows.Automation.AutomationProperties.SetItemStatus(item,hot?"当前页面":"");
 }
 void RestoreDrag(FrameworkElement area){
  Point? start=null;
  area.MouseLeftButtonDown+=(s,a)=>{
   if(ParentOf<Button>(a.OriginalSource as DependencyObject)!=null)return;
   if(a.ClickCount==2){start=null;Max();return;}
   start=a.GetPosition(this);
  };
  area.MouseLeftButtonUp+=(s,a)=>start=null;
  area.MouseMove+=(s,a)=>{
   if(a.LeftButton!=MouseButtonState.Pressed){start=null;return;}
   if(!start.HasValue)return;
   Point curr=a.GetPosition(this);if((curr-start.Value).Length<4)return;start=null;
   if(WindowState==WindowState.Maximized){
    var pos=PointToScreen(curr);double ratio=curr.X/ActualWidth;
    var dev=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
    var pt=dev.Transform(pos);WindowState=WindowState.Normal;
    Left=pt.X-Width*ratio;base.Top=pt.Y-Math.Min(24,curr.Y);
   }
   C.Safe(()=>{DragMove();return true;});
  };
 }
 public class Symbol:IValueConverter{
  static readonly System.Collections.Generic.Dictionary<string,ImageSource> iconsByType=new System.Collections.Generic.Dictionary<string,ImageSource>();
  public object Convert(object value,Type type,object p,CultureInfo culture){
   var r=value as Row;if(r==null)return null;
   bool folder=r is ReviewRow||r is MarkedFolder||r is AI.Area||r is BrowserRow dir&&dir.Folder;
   string e=Files.Ext(r.Path??"");string key=folder?"dir":Inspector.Picture(e)?"img":Inspector.Media(e)?"media":"|.rar|.zip|.7z|.tar|.gz|".Contains("|"+e+"|")?"zip":e==".pdf"?"pdf":e==".exe"?"exe":"file";
   if(iconsByType.TryGetValue(key,out var cached))return cached;
   var drawing=new DrawingGroup();using(var ctx=drawing.Open()){
    Brush color=Hex(key=="dir"?"#E9BD70":key=="media"?"#AC9AEF":key=="pdf"?"#EF907D":key=="img"?"#50C9AA":key=="exe"?"#67A5E8":"#84ACD0");
    var ink=new Pen(Hex("#245876"),1.6);ink.Freeze();
    ctx.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
    if(folder){
     ctx.DrawGeometry(Hex("#B77C37"),null,Geometry.Parse("M2 6Q2 4 4 4H9L12 7H20Q22 7 22 9V19H2Z"));
     ctx.DrawRoundedRectangle(Hex("#FCEAC7"),null,new Rect(3,8,17,6),1,1);
     ctx.DrawGeometry(color,null,Geometry.Parse("M1.5 10H22.5L21 19Q21 20 19 20H4Q2 20 2 18Z"));
    }else if(key=="exe"){
     ctx.DrawRoundedRectangle(Hex("#3D6999"),null,new Rect(2,2,20,20),5,5);
     ctx.DrawRoundedRectangle(Hex("#E1EFFF"),null,new Rect(5,6,14,12),1.6,1.6);
     ctx.DrawLine(new Pen(Hex("#658DB6"),1.6),new Point(5,9),new Point(19,9));
     ctx.DrawRoundedRectangle(Hex("#658DB6"),null,new Rect(7,11,3,5),.8,.8);
    }else{
     ctx.DrawGeometry(color,null,Geometry.Parse("M5 2H14L20 8V22H5Z"));
     ctx.DrawGeometry(Hex("#E5F5FF"),null,Geometry.Parse("M14 2V8H20Z"));
     if(key=="media")ctx.DrawGeometry(Brushes.White,null,Geometry.Parse("M10 10L16 14L10 18Z"));
     else if(key=="img")ctx.DrawGeometry(Brushes.White,null,Geometry.Parse("M7 18L11 12L13 15L15 13L18 18Z"));
     else ctx.DrawGeometry(null,ink,Geometry.Parse(key=="zip"?"M10 2V15M9 15H12V18H9Z":"M8 12H17M8 16H15"));
    }
   }
   var img=new DrawingImage(drawing);img.Freeze();iconsByType.Add(key,img);return img;
  }
  public object ConvertBack(object v,Type t,object p,CultureInfo c)=>Binding.DoNothing;
 }
 DataGridColumn NameTemplate(string title,double width,Style style){
  var panel=new FrameworkElementFactory(typeof(DockPanel));
  bool app=page==5||page==6;var icon=new FrameworkElementFactory(app?typeof(SmallIcon):typeof(Image));icon.SetValue(FrameworkElement.WidthProperty,20.0);icon.SetValue(FrameworkElement.HeightProperty,20.0);
  icon.SetValue(FrameworkElement.MarginProperty,M(0,0,9,0));if(!app)icon.SetBinding(Image.SourceProperty,new Binding{Converter=new Symbol()});panel.AppendChild(icon);
  var name=new FrameworkElementFactory(typeof(TextBlock));name.SetValue(FrameworkElement.StyleProperty,style);name.SetBinding(TextBlock.TextProperty,new Binding("Name"));name.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);panel.AppendChild(name);
  return new DataGridTemplateColumn{Header=title,CellTemplate=new DataTemplate{VisualTree=panel},SortMemberPath="Name",CanUserSort=true,Width=new DataGridLength(width,DataGridLengthUnitType.Star)};
 }
}
