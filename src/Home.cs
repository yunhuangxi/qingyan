using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;
using System.Threading.Tasks;
public partial class Shell{
 public GuardState def;TextBlock trayText;
 static System.Windows.Media.Imaging.BitmapImage imageLake;
 static ImageSource Lake{
  get{
   if(imageLake==null){
    using(var stream=typeof(Shell).Assembly.GetManifestResourceStream("lake")){
     var image=new System.Windows.Media.Imaging.BitmapImage();image.BeginInit();
     image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;image.DecodePixelWidth=1750;
     image.StreamSource=stream;image.EndInit();image.Freeze();imageLake=image;
    }
   }return imageLake;
  }
 }
 Border Landscape(UIElement content,double height){
  var frame=new Border{Background=new ImageBrush(Lake){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Center},CornerRadius=new CornerRadius(15),Height=height};
  var shades=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
  void stop(string color,double offset)=>shades.GradientStops.Add(new GradientStop(((SolidColorBrush)Hex(color)).Color,offset));
  stop("#DF06192A",0);stop("#8A07192A",.34);stop("#0006192A",.63);
  frame.Child=new Border{CornerRadius=frame.CornerRadius,Background=shades,Child=content};
  return frame;
 }
 public async void Home(){
  var landing=body;var stack=V();stack.VerticalAlignment=VerticalAlignment.Top;body.Children.Add(Scroll(stack));
  var top=new DockPanel{Margin=M(0,3,1,15)};
  Place(top,T(DateTime.Now.ToString("yyyy 年 M 月 d 日   dddd",System.Globalization.CultureInfo.GetCultureInfo("zh-CN")),13,"sub"),Dock.Right);
  top.Children.Add(T("防护总览",27,"ink",true));stack.Children.Add(top);
  var badge=T("Microsoft Defender",13);badge.Foreground=Hex("#F1D598");badge.FontWeight=FontWeights.SemiBold;
  var dot=new Border{Width=7,Height=7,CornerRadius=new CornerRadius(5),Margin=M(0,0,10,0),Background=Hex("#F1D598")};
  var head=T("正在核对防护状态",32,"ink",true);head.Margin=M(0,9,0,7);head.Foreground=Hex("#F5FAFC");
  var desc=T("正在读取防护引擎与威胁记录",13);desc.Foreground=Hex("#CEE1EB");desc.TextWrapping=TextWrapping.Wrap;desc.MaxHeight=43;
  var button=Btn("快速扫描",()=>{Go(1);Antivirus(1);},1);button.Padding=M(20,9,20,9);button.Background=button.BorderBrush=Hex("#65DFCC");button.Foreground=Hex("#042B2A");
  var extra=Btn("查看详情   ›",()=>Go(1),2);extra.Foreground=Hex("#E2EFF6");
  var act=H(button,extra);act.Margin=M(0,22,0,0);
  var text=V(H(dot,badge),head,desc,act);text.Margin=M(32,0,0,0);text.HorizontalAlignment=HorizontalAlignment.Left;text.MaxWidth=410;
  var frame=Landscape(text,265);stack.Children.Add(frame);
  var shortcuts=new UniformGrid{Rows=1,Columns=4};
  var band=Box(shortcuts,5);band.Margin=M(0,15,0,16);stack.Children.Add(band);
  void Tile(int index,string name,string sub,string tone){
   var box=new DockPanel();var i=Box(NavMark(index,true),9);i.Background=B(tone);i.BorderThickness=M();i.VerticalAlignment=VerticalAlignment.Center;i.Margin=M(0,0,12,0);
   Place(box,i,Dock.Left);
   var h=T(name,14.5);h.FontWeight=FontWeights.SemiBold;h.Margin=M(0,0,0,5);var lbl=T(sub,12,"sub");box.Children.Add(V(h,lbl));
   var b=Btn("",()=>Go(index),2);b.Content=box;Label(b,name);b.ToolTip=sub;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=M(13,0,10,0);b.Margin=M(0);b.Height=82;shortcuts.Children.Add(b);
  }
  Tile(2,"深度清理",disk!=null?disk.Items.Count.ToString("N0")+" 个文件":"查重与空间分析","sel");
  Tile(11,"AI 专清","测试环境与旧版本","bar");
  Tile(12,"文件管理","浏览与预览","bar");
  Tile(6,"进程监控","资源占用与任务","bar");
  var panels=new Grid();
  panels.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.07,GridUnitType.Star)});panels.ColumnDefinitions.Add(new ColumnDefinition());
  var dl=V();dl.VerticalAlignment=VerticalAlignment.Top;var db=Box(dl,21);db.Margin=M(0,0,8,0);panels.Children.Add(db);
  var log=V();log.VerticalAlignment=VerticalAlignment.Top;var lb=Box(log,21);lb.Margin=M(8,0,0,0);Grid.SetColumn(lb,1);panels.Children.Add(lb);
  void section(Panel panel,string title,string action,int n){
   var row=new DockPanel{Margin=M(0,0,0,11)};var b=Btn(action+"  ›",()=>Go(n),2);b.Margin=M();b.Padding=M(8,3,8,3);b.Foreground=B("teal");Place(row,b,Dock.Right);
   row.Children.Add(T(title,18,"ink",true));panel.Children.Add(row);
  }
  section(dl,"磁盘空间","分析磁盘",2);section(log,"近期动态","全部记录",9);
  foreach(var d in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&C.Safe(()=>d.IsReady))){
   var free=C.Safe(()=>d.AvailableFreeSpace);var total=C.Safe(()=>d.TotalSize);if(total<=0)continue;
   double used=Math.Max(0,Math.Min(1,1.0-free/(double)total));
   var row=new DockPanel{Margin=M(0,4,0,10)};Place(row,T(C.Fmt(free)+" 可用  /  "+C.Fmt(total),12,"sub",false,true),Dock.Right);
   row.Children.Add(T(d.Name.Substring(0,2)+(C.Eq(d.Name,Path.GetPathRoot(Environment.SystemDirectory))?"   系统盘":"   本地磁盘"),13.5));
   var bar=new Grid{Height=6,Margin=M(0,0,0,8)};bar.Children.Add(new Border{Background=B("line"),CornerRadius=new CornerRadius(4)});
   var fill=new Border{Background=B(used>.9?"amber":"teal"),CornerRadius=new CornerRadius(4),HorizontalAlignment=HorizontalAlignment.Left};
   bar.Children.Add(fill);bar.SizeChanged+=(s,e)=>fill.Width=Math.Max(0,bar.ActualWidth*used);
   var btn=Btn("",()=>ReadDrive(d.Name),2);btn.Content=V(row,bar);btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;btn.Padding=M(6,4,6,4);btn.Margin=M(-6,1,-6,2);btn.ToolTip="浏览 "+d.Name+"   已用 "+used.ToString("P0");Label(btn,btn.ToolTip.ToString());dl.Children.Add(btn);
  }
  var q=T("正在读取…",12,"sub",false,true);
  var entries=C.Logs().Take(3).ToArray();
  void Event(string title,TextBlock value,string tone,string tooltip){
   var row=new DockPanel{MinHeight=35};Place(row,new Border{Width=6,Height=6,CornerRadius=new CornerRadius(4),Background=B(tone),Margin=M(2,0,12,0)},Dock.Left);
   value.Margin=M(7,0,0,0);Place(row,value,Dock.Right);
   var r=T(title,13);row.ToolTip=tooltip;row.Children.Add(r);log.Children.Add(row);
  }
  Event("最近快扫",q,"gold","Microsoft Defender 最近一次快速扫描");
  if(entries.Length==0){
   Event("清理规则",T("已加载",12,"sub"),"teal","使用本地规则");
   Event("后台守护",trayText=T(Resident.Running?"运行中":"未运行",12,"sub"),Resident.Running?"teal":"muted","可在偏好设置中调整");
  }else foreach(var a in entries)Event(a.Name,T(a.Value.Length>=16?a.Value.Substring(5,11):a.Value,12,"sub",false,true),a.Warn?"amber":"teal",a.Name+"\n"+a.Value);
  stack.Children.Add(panels);
  void FitHome(){
   double h=body.ActualHeight>10?body.ActualHeight:Height-100;
   frame.Height=Math.Max(205,Math.Min(330,h-403));text.MaxWidth=Math.Min(436,Math.Max(330,stack.ActualWidth*.44));
   bool tight=stack.ActualWidth<875;
   foreach(Button b in shortcuts.Children){b.Padding=tight?M(6,0,3,0):M(15,0,11,0);b.Height=h<605?66:82;}
   act.Margin=M(0,h<605?12:22,0,0);head.FontSize=tight?27:32;
  }
  body.SizeChanged+=(s,e)=>FitHome();FitHome();
  void ShowDef(GuardState x){
   head.Text=x.Status;desc.Text=C.Limit(x.Reason,64);desc.ToolTip=x.Reason;q.Text=x.Last;
   dot.Background=Hex(x.Alert||!x.Good?"#FFC26D":"#65DFCC");
   if(x.Alert||!x.Good)badge.Text="Microsoft Defender    ·    需关注";
   else badge.Text="Microsoft Defender";
  }
  if(def!=null)ShowDef(def);
  var live=await Task.Run(()=>Shield.Read()).ConfigureAwait(false);
  if(!Dispatcher.HasShutdownStarted)await Dispatcher.InvokeAsync(()=>{
   if(!closing&&ReferenceEquals(body,landing)){def=live;ShowDef(live);}
  });
 }
 void ReadDrive(string name){Visit(name);}
 void Antivirus(int n,string target=""){
 if(n==2&&!Dialog("全盘病毒扫描","Defender 将检查本机磁盘，可能持续数小时。执行期间清晏会等待引擎返回。可在 Windows 安全中心查看或停止扫描。","开始扫描"))return;
 Run(w=>Shield.Scan(n,target,w),x=>{Go(1);Status(x);});}
 Button Security()=>Btn("Windows 安全中心",()=>C.Launch("windowsdefender:"));
 void Virus(){
 Heading("病毒查杀","使用 Microsoft Defender 检查文件、更新安全情报和处理活动威胁。",Security());
 var state=Readouts("防护状态","病毒库","最近快扫","空闲快扫");
 Tools(Btn("快速扫描",()=>Antivirus(1),1),Btn("全盘扫描",()=>Antivirus(2)),Btn("扫描目录",()=>{var p=Folder();if(p!="")Antivirus(3,p);}),Btn("扫描文件",()=>{var d=new Microsoft.Win32.OpenFileDialog();if(d.ShowDialog()==true)Antivirus(3,d.FileName);}),Btn("更新病毒库",()=>Antivirus(0)),Btn("刷新",()=>Go(1),2));
 Results(new[]{"事件|Name|1.5","类别|Kind|1.1","时间|When|2","编号|Note|1.2"},false,Btn("病毒库详情",ShowIntelligence),Btn("处理活动威胁",ReviewThreats),Btn("保护历史",()=>C.Launch("windowsdefender://history")),Btn("扫描计划",()=>Go(10)));
 RefreshDef(state);
 var view=table;
 async void events(){
  try{var rows=await Task.Run(()=>Shield.Events());if(table==view)LoadRows(rows);}
  catch(Exception ex){if(table==view)Status(C.Human(ex),true);}
 }
 events();
 }
 async void RefreshDef(TextBlock[] fields){
  var d=await Task.Run(()=>Shield.Read());def=d;
  Fact(fields[0],d.Status,d.Alert||!d.Good,true);fields[0].ToolTip=d.Reason;
  Fact(fields[1],d.Database);Fact(fields[2],d.Last);Fact(fields[3],opt.Daily?"已设定":"未开启");
 }
}
