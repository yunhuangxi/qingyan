using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shell;
using System.Windows.Input;
using System.Windows.Data;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Markup;
using System.Reflection;
using System.Windows.Interop;
using Microsoft.Win32;
using WF=System.Windows.Forms;
public partial class Shell:Window{
 public string[] pages={"防护总览","病毒查杀","深度清理","启动管理","弹窗拦截","软件管理","进程监控","网络管理","系统体检","恢复与记录","偏好设置","AI 专清","文件管理"};
 string[] glyph={"\uE80F","\uEA18","\uE74D","\uE945","\uE7BA","\uECAA","\uE9D9","\uE968","\uE9F9","\uE81C","\uE713","\uE9D9"};
 public int page; public Options opt;public bool light;bool busy,closing,trayOnStart;Work job;
 DockPanel body;StackPanel rail;TextBlock footer;Border signal;List<Button> nav;ContentControl content;ProgressBar line;Button stop,pause;
 public DispatcherTimer timer;Action pulse;int ticks;
 public FontFamily serif,mono,icons=new FontFamily("Segoe MDL2 Assets");
 static Brush Hex(string h){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(h));b.Freeze();return b;}
 Brush B(string name)=>(Brush)FindResource(name);
 static Thickness M(double x=0,double y=0,double r=0,double b=0)=>new Thickness(x,y,r,b);
 public Shell(){
 // Shell is built before Application.Run. Bind the first async page to its STA dispatcher too.
 if(System.Threading.SynchronizationContext.Current==null)
  System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
 var launch=Environment.GetCommandLineArgs();
 if(C.Admin&&launch.Length==4&&launch[1]=="--admin"&&launch[2]=="--page"&&int.TryParse(launch[3],out int landing)&&landing>=0&&landing<pages.Length)page=landing;
 if(launch.Contains("--apps")||launch.Contains("--apps-restore")){page=5;appLanding=launch.Contains("--apps-restore")?2:1;}
 Activated+=async(s,e)=>{if(page!=5||busy||OwnedWindows.Count>0)return;var refresh=refreshApps;await Task.Delay(420);if(refresh!=null&&refresh==refreshApps&&page==5&&!busy)Safe(refresh);};
 Title="清晏";Icon=Stamp;opt=C.Opt;FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");FontSize=13;UseLayoutRounding=true;SnapsToDevicePixels=true;
 var uri=new Uri(Path.GetDirectoryName(C.Bin)+Path.DirectorySeparatorChar,UriKind.Absolute);serif=new FontFamily(uri,"./#Qingyan Serif, Noto Serif SC, SimSun");mono=new FontFamily(uri,"./#JetBrains Mono, Consolas, Microsoft YaHei UI");
 // WindowChrome supplies the rounded native window region. A layered HWND
 // would copy the entire high-DPI surface back to the CPU on every frame.
 WindowStartupLocation=WindowStartupLocation.CenterScreen;WindowStyle=WindowStyle.None;
 var sc=SystemParameters.WorkArea;Width=Math.Min(sc.Width-16,1272);Height=Math.Min(sc.Height-12,826);MinWidth=Math.Min(sc.Width-12,960);MinHeight=Math.Min(sc.Height-8,636);
 WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=41,GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false,ResizeBorderThickness=new Thickness(6),CornerRadius=new CornerRadius(15)});
 TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
 timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
 timer.Tick+=(s,e)=>{ticks++;if(busy&&job!=null)Status(job.Pause?"已暂停  ·  可继续或取消":job.Info);if(!busy&&ticks%4==0&&pulse!=null)Safe(pulse);
 if(!busy&&ticks%10==0&&opt.Theme=="跟随系统"&&light!=LightNow())Theme();};
 timer.Start();
 Closing+=(s,e)=>{if(!sessionEnding&&busy&&!closing){e.Cancel=true;Status("请先取消当前操作，或等待系统任务完成");return;}
 if(tracked&&!sessionEnding&&!closing&&opt.ConfirmExit&&!ConfirmClose()){e.Cancel=true;return;}
 closing=true;timer.Stop();};
 Loaded+=(s,e)=>{if(C.SettingsWarning)Status("配置异常，自动任务已暂停，请在偏好设置中核对并保存。",true);else if(Resident.OtherFolder())Status("其他目录的守护正在运行。请先退出旧托盘，再打开本版清晏。",true);else if(DesktopSession.Declined)Status("未授予管理员权限，当前以普通权限运行。",true);if(opt.Tray&&!C.Admin&&!trayOnStart){trayOnStart=true;Safe(()=>{Resident.Start();RefreshResident();});}};
 PreviewKeyDown+=(sender,e)=>SelectKey(e);
 PreviewKeyDown+=ChromeKeys;PreviewKeyDown+=Keys;
 PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&busy&&stop.Visibility==Visibility.Visible)job.Stop=true;
 if(e.Key==Key.F5&&!busy&&editorState==null){if(page==12)ReadDirectory(browserDir,false,true);else if(page==5&&reloadApps!=null)reloadApps();else if(page==3)LoadBoot();else if(page==6)Sample(true);else if(page!=10)Go(page);}
 if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control&&filter!=null){filter.Focus();filter.SelectAll();e.Handled=true;}};
 Theme();
 }
 bool LightNow()=>opt.Theme=="浅色"||opt.Theme=="跟随系统"&&C.Text(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",0))=="1";
 public void Theme(){
 var restore=editorState?.Invoke();
 light=LightNow();var app=Application.Current;
 using(var st=Assembly.GetExecutingAssembly().GetManifestResourceStream("theme"))app.Resources=(ResourceDictionary)XamlReader.Load(st);
 var names="bg card line teal gold amber ink sub muted chip sel bar deep well edge wash focus gridRule accentSoft tint onTeal".Split(' ');
 var hex=(light?"F3F6F8 FFFFFF D6E0E6 00766B 936522 985407 142D40 405E70 536E80 EBF1F5 D7F1EA EDF3F6 EAF0F3 FFFFFF C9D7DF 11007276 146EC8 E7EEF1 367976 2200766B FFFFFF":
 "0B1118 121D29 253545 4DD9C4 DABB84 F2B461 EBF2F6 ABBDCC 8DA5B9 1A2939 113D40 182637 101A25 0E1823 304257 13D7F4FF 8ACBFF 1D2C3A 79BFB8 2653D6C4 052B2A").Split(' ');
 for(int i=0;i<names.Length;i++)app.Resources[names[i]]=Hex("#"+hex[i]);Foreground=B("ink");Background=B("bg");
 var outer=new Border{Background=B("bg"),BorderBrush=B("line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(16)};
 Content=outer;var main=new DockPanel();outer.Child=main;
 PlaceRail(main);
 var right=new DockPanel{Margin=M(26,0,26,0)};main.Children.Add(right);right.SizeChanged+=(s,e)=>{if(e.WidthChanged){int pad=main.ActualWidth<1110?16:26;right.Margin=M(pad,0,pad,0);}};
 var title=new DockPanel{Height=52,Background=Brushes.Transparent,LastChildFill=false};Drag(title);
 Button cmd(string ic,string tip,Action action){var b=Btn("",action,2);WindowChrome.SetIsHitTestVisibleInChrome(b,true);Label(b,tip);b.Content=G(ic,13);b.Padding=new Thickness(10);b.Margin=M(3);b.ToolTip=tip;return b;}
 Place(title,cmd("\uE8BB","关闭界面",()=>Close()),Dock.Right);Place(title,cmd("\uE922","最大化或还原",Max),Dock.Right);
 Place(title,cmd("\uE921","最小化",()=>WindowState=WindowState.Minimized),Dock.Right);
 Place(title,cmd(light?"\uE708":"\uE706","切换明暗外观",()=>{if(!busy){opt.Theme=light?"墨蓝":"浅色";C.Save(opt);Theme();}}),Dock.Right);
 var adminButton=AdminButton();WindowChrome.SetIsHitTestVisibleInChrome(adminButton,true);
 adminButton.Background=Brushes.Transparent;adminButton.BorderBrush=Brushes.Transparent;adminButton.Margin=M(0,0,6,0);
 Place(title,adminButton,Dock.Right);NavigationTools(title);
 Place(right,title,Dock.Top);
 var foot=new DockPanel{Height=38};signal=new Border{Width=6,Height=6,Background=B("teal"),CornerRadius=new CornerRadius(4),Margin=M(1,0,10)};Place(foot,signal,Dock.Left);
 Place(foot,T("清晏   0.17.0",11,"muted",false,true),Dock.Right);
 batchInfo=Btn("批次结果",BatchDetails,3);batchInfo.Margin=M(6,0,10,0);batchInfo.Height=29;
 batchInfo.Visibility=lastBatch==null?Visibility.Collapsed:Visibility.Visible;Place(foot,batchInfo,Dock.Right);
 stop=Btn("取消",()=>{job.Stop=true;job.Pause=false;},2);pause=Btn("暂停",()=>{job.Pause=!job.Pause;pause.Content=job.Pause?"继续":"暂停";},2);
 stop.Visibility=pause.Visibility=Visibility.Collapsed;Place(foot,stop,Dock.Right);Place(foot,pause,Dock.Right);
 footer=T("本地运行",12,"sub");foot.Children.Add(footer);Place(right,foot,Dock.Bottom);
 line=new ProgressBar{Height=1,Background=B("line"),BorderThickness=new Thickness(0),Foreground=B("teal"),Minimum=0,Maximum=100};Place(right,line,Dock.Bottom);
 content=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,Margin=M(0,0,0,10)};right.Children.Add(content);
 Go(page);restore?.Invoke();
 }
 async void RefreshResident(){await Task.Delay(950);if(IsLoaded&&!busy&&page==0&&Resident.Running&&!Resident.OtherFolder()&&!C.SettingsWarning){Status("后台守护运行中  ·  数据保存在本机");if(trayText!=null)trayText.Text="运行中";}}
 void Drag(FrameworkElement e)=>RestoreDrag(e);
 void Max(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
 void Safe(Action a){try{a();}catch(Exception e){Status(C.Human(e),true);}}
 public void Status(string s,bool alert=false){footer.Text=s;footer.ToolTip=s;signal.Background=B(alert?"amber":"teal");}
 TextBlock T(string text,double size=13,string color="ink",bool book=false,bool code=false){
 var z=new TextBlock{Text=text??"",FontSize=size,Foreground=B(color),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 if(book){z.FontFamily=serif;TextOptions.SetTextFormattingMode(z,TextFormattingMode.Ideal);}if(code)z.FontFamily=mono;return z;}
 TextBlock G(string glyph,double size=16,string color="sub"){var z=T(glyph,size,color);z.FontFamily=icons;return z;}
 StackPanel H(params UIElement[] els){var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};foreach(var z in els)if(z!=null)p.Children.Add(z);return p;}
 StackPanel V(params UIElement[] els){var p=new StackPanel{VerticalAlignment=VerticalAlignment.Center};foreach(var z in els)if(z!=null)p.Children.Add(z);return p;}
 WrapPanel Wrap(params UIElement[] els){var p=new WrapPanel();foreach(var z in els)if(z!=null)p.Children.Add(z);return p;}
 Button Btn(string label,Action act,int mode=0){var b=new Button{Content=label,VerticalAlignment=VerticalAlignment.Center,Margin=M(0,0,7,5)};
 var art=ActionShape(label);if(art!=null)b.Tag=InkPath(art);b.Click+=(s,e)=>Safe(act);
 if(mode==1){b.Background=B("teal");b.Foreground=B("onTeal");b.BorderBrush=B("teal");b.FontWeight=FontWeights.SemiBold;}
 if(mode==2){b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;b.Foreground=B("sub");}
 if(mode==3){b.Background=B("sel");b.BorderBrush=B("sel");b.Foreground=B("teal");}if(mode==4){b.Foreground=B("amber");b.Background=light?Hex("#FFF5E7"):Hex("#2C2620");b.BorderBrush=light?Hex("#EBD8B7"):Hex("#4B3929");}return b;}
 Border Box(UIElement content,double pad=16){return new Border{Child=content,Padding=new Thickness(pad),CornerRadius=new CornerRadius(13),Background=B("card"),BorderBrush=B("line"),BorderThickness=new Thickness(1)};}
 ScrollViewer Scroll(UIElement el)=>new ScrollViewer{Content=el,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 static void Place(DockPanel panel,UIElement child,Dock dock){DockPanel.SetDock(child,dock);panel.Children.Add(child);}
 new void Top(UIElement child)=>Place(body,child,Dock.Top);
 void Bottom(UIElement child)=>Place(body,child,Dock.Bottom);
 void Heading(string h,string sub,params UIElement[] cmds){
 var dp=new DockPanel{Margin=M(0,2,0,16),Background=Brushes.Transparent};Drag(dp);
 if(cmds.Length>0){var bar=H(cmds);bar.Margin=M(8,4,-7,0);Place(dp,bar,Dock.Right);}
 var title=T(h,26,"ink",true);title.Margin=M(0,0,0,5);
 var help=T(sub,12.5,"sub");help.ToolTip=sub;help.TextWrapping=TextWrapping.Wrap;help.MaxHeight=39;
 dp.Children.Add(V(title,help));Top(dp);}
 void Tools(params UIElement[] buttons){var p=Wrap(buttons);p.Margin=M(0,0,0,8);Top(p);}
 void Launch(string name,string args="")=>C.Launch(C.Sys(name),args);
 bool Dialog(string caption,string msg,string yes="确定",bool cancel=true){
 var win=new Window{Title=caption,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,Width=562,SizeToContent=SizeToContent.Height,FontFamily=FontFamily,Foreground=B("ink")};
 var text=new TextBox{Text=msg,TextWrapping=TextWrapping.Wrap,IsReadOnly=true,BorderThickness=new Thickness(0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=64,MaxHeight=320,FontSize=13,Margin=M(0,18,0,20)};
 var accept=Btn(yes,()=>{win.DialogResult=true;},yes.Contains("永久删除")||yes=="强制结束"?4:1);var bar=H(cancel?Btn("取消",()=>win.Close(),2):null,accept);bar.HorizontalAlignment=HorizontalAlignment.Right;win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)win.Close();};
 var cap=T(caption,20,"ink",true);cap.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)win.DragMove();};
 var frame=Box(V(cap,text,bar),23);frame.BorderBrush=B("edge");win.Content=frame;Label(text,caption);return win.ShowDialog()==true;}
 void Message(string title,string info)=>Dialog(title,info,"关闭",false);
 public async void Run<TVal>(Func<Work,TVal> operation,Action<TVal> finish,bool canStop=false,bool allowBrowsing=false){
 if(busy){Status("已有操作在进行");return;}busy=true;job=new Work();line.IsIndeterminate=true;pause.Content="暂停";stop.Visibility=pause.Visibility=canStop?Visibility.Visible:Visibility.Collapsed;
 if(allowBrowsing)SetChecking(true);else content.IsEnabled=false;
 rail.IsEnabled=false;Status(allowBrowsing?"正在核对勾选范围，可继续浏览…":"正在读取本地数据…");TVal val=default(TVal);Exception error=null;
 try{val=await Task.Run(()=>operation(job));}catch(Exception e){error=e;}
 finally{busy=false;line.IsIndeterminate=false;if(allowBrowsing)SetChecking(false);else content.IsEnabled=true;rail.IsEnabled=true;stop.Visibility=pause.Visibility=Visibility.Collapsed;}
 if(!IsLoaded&&closing)return;
 if(allowBrowsing&&(error!=null||job.Stop))RefreshChecks();
 if(error is OperationCanceledException){Status(allowBrowsing?"已取消，原有勾选保持不变":"操作已取消，部分数据未核验",true);return;}
 if(error!=null){Status(C.Human(error),true);C.Log("执行异常",C.Limit(C.Human(error),420));return;}
 Status(job.Stop?"已停止":"本地数据已更新");Safe(()=>finish(val));}
 public void Go(int index){
 if(!busy){editorState=null;restoreDraft=null;diskViews.Clear();StopFilter();rowActions=null;bulkMatches=null;bulkBar=null;bulkPage=bulkClass=bulkClear=null;scanControls=null;}
 if(busy)return;if(index!=6)owners=null;RememberScan();if(page==12&&filter!=null&&index!=12)browserFilter=filter.Text;page=index;RememberPage();refreshApps=null;reloadApps=null;pulse=null;ticks=0;filter=null;table=null;pick=null;body=new DockPanel();content.Content=body;
 for(int i=0;i<nav.Count;i++){
 PaintNav(nav[i],i,i==index);}
 if(crumb!=null)crumb.Text=(page==0?"工作台":page==2||page==5||page==11||page==12?"存储与应用":page==9||page==10?"管理":"监控与防护")+"    /    "+pages[page];
 Status(Resident.Running?"后台守护运行中  ·  数据保存在本机":C.Admin?"管理员窗口  ·  后台守护由普通权限进程运行":"本地模式  ·  不上传文件");
 switch(page){case 0:Home();break;case 1:Virus();break;case 2:Disk();break;case 3:Boot();break;case 4:Pop();break;case 5:Apps();break;case 6:Processes();break;case 7:Network();break;case 8:Health();break;case 9:History();break;case 10:Settings();break;case 11:AIView();break;case 12:BrowsePage();break;}
 }
 public TextBox filter;public DataGrid table;public Row pick;TextBlock info,number;Button next,prev;Action requery;List<Row> source;int pageN;const int pageSize=400;
 public void Query(int delta=0){
  if((page==2||page==11)&&PageSnapshot(delta))return;
  if(delta!=0&&rowSnapshot!=null&&!filtering&&rowSnapshotQuery==filter?.Text.Trim()){
   pageN=Math.Max(0,pageN+delta);ShowRows(rowSnapshot);return;
  }
  rowSnapshot=null;matchedSelection=null;
  pageN=Math.Max(0,pageN+delta);requery?.Invoke();
 }
 Action fitResults;
 Style GuideStyle(string key){
  var style=new Style(typeof(TextBlock));
  style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
  style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding(key)));
  if(key=="Software"||key=="Purpose"||key=="Verdict"){
   style.Setters.Add(new Setter(TextBlock.TextWrappingProperty,TextWrapping.Wrap));
   style.Setters.Add(new Setter(FrameworkElement.MaxHeightProperty,38.0));
   style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));
  }
  if(key=="Kind"||key=="Software")style.Setters.Add(new Setter(TextBlock.ForegroundProperty,B("teal")));
  if(key=="When"){style.Setters.Add(new Setter(TextBlock.FontFamilyProperty,mono));style.Setters.Add(new Setter(TextBlock.ForegroundProperty,B("sub")));}
  return style;
 }
 void Results(string[] heads=null,bool check=false,params UIElement[] btns){
 matchedSelection=null;explicitChanged=null;explicitPageSelection=false;
 rowSnapshot=null;listSort="";pageN=0;source=new List<Row>();var header=new DockPanel{Margin=M(0,0,0,10)};
 filter=new TextBox{Width=192,Height=32,Padding=M(5,0,5,0),ToolTip="Ctrl+F 搜索。空格组合条件，例如 软件:微信 类别:缓存。双引号可查数字片段。"};
 var localFilter=filter;var debounce=searchTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(135)};
 debounce.Tick+=(s,e)=>{debounce.Stop();if(filter==localFilter&&(!busy||checking))Query();};
 filter.TextChanged+=(s,e)=>{
  if(settingFilter||filter!=localFilter)return;
  pageN=0;
  if((page==2||page==11)&&disk!=null&&disk.Items.Count>20000){
   StopFilter();FilterPending();debounce.Start();
  }else if(RowSelectionPage&&source.Count>20000){StopFilter();FilterPending();UpdateRowSelection();debounce.Start();}
  else Query();
 };
 Label(filter,"搜索"+pages[page]);filter.Padding=M(26,0,25,0);
 var hint=T(page==5?"搜索软件或发行方":page==6?"搜索进程或 PID":page==7?"搜索程序或地址":page==3?"搜索名称或来源":page==12?"搜索当前目录":"搜索名称或类别",12,"muted");
 hint.IsHitTestVisible=false;hint.Margin=M(30,0,8,0);
 var g=new Grid();g.Children.Add(filter);g.Children.Add(hint);
 var lens=StrokeIcon(magnify,15,"sub");lens.IsHitTestVisible=false;lens.Margin=M(9,0,0,0);lens.HorizontalAlignment=HorizontalAlignment.Left;g.Children.Add(lens);
 var reset=Btn("",()=>{localFilter.Clear();localFilter.Focus();},2);reset.ToolTip="清除搜索  Esc";Label(reset,"清除搜索");
 reset.Content=StrokeIcon("M6 6L18 18M6 18L18 6",14,"sub");reset.Padding=M(4,4,4,4);reset.Margin=M(0,0,5,0);reset.HorizontalAlignment=HorizontalAlignment.Right;
 reset.Visibility=Visibility.Collapsed;g.Children.Add(reset);
 filter.TextChanged+=(s,e)=>{bool none=localFilter.Text.Length==0;hint.Visibility=none?Visibility.Visible:Visibility.Collapsed;reset.Visibility=none?Visibility.Collapsed:Visibility.Visible;};
 Place(header,g,Dock.Left);
 AddSearchScope(header);
 if(check&&(page==2||page==11))AddBulkBar(header);
 if(RowSelectionPage)AddRowSelection(header);
 if(page==3)foreach(var b in new[]{bootPage,bootClass,bootClear}){b.Margin=M(4,0);b.Padding=M(9,5,9,5);Place(header,b,Dock.Left);}
 header.SizeChanged+=(s,e)=>{if(e.WidthChanged&&localFilter==filter)localFilter.Width=e.NewSize.Width<820?160:Math.Min(282,Math.Floor(e.NewSize.Width*.25));};
 next=Btn("下页",()=>Query(1),2);prev=Btn("上页",()=>Query(-1),2);next.Margin=prev.Margin=M(0);next.Padding=prev.Padding=M(7,6,7,6);Place(header,next,Dock.Right);Place(header,prev,Dock.Right);
 number=T("",12,"sub");number.Margin=M(14,0,0,0);header.Children.Add(number);Top(header);
 var bottom=rowActions=new DockPanel{Margin=M(0,9,0,0)};
 if(btns.Length>0){
  var buttons=Wrap(btns);
  foreach(var b in btns.OfType<Button>()){b.Margin=M(0,3,6,2);b.Padding=M(10,6,10,6);}
  buttons.Margin=M(0,5,0,0);Place(bottom,buttons,Dock.Bottom);
 }
 info=T("选中一项查看详情，双击可展开完整信息",12,"sub");info.TextWrapping=FileModePage?TextWrapping.NoWrap:TextWrapping.Wrap;info.TextTrimming=TextTrimming.CharacterEllipsis;info.MaxHeight=41;
 var insight=T("",12.5,"teal");insight.TextTrimming=TextTrimming.CharacterEllipsis;insight.TextWrapping=TextWrapping.Wrap;insight.MaxHeight=41;insight.Visibility=Visibility.Collapsed;
 if(FileModePage){insight.Margin=M(0,3,0,0);Place(bottom,insight,Dock.Bottom);}
 var detail=Btn("详情",Details,2);detail.Margin=M(8,0,0,0);detail.Foreground=B("teal");detail.Padding=M(5,2,5,2);if(!FileModePage)Place(bottom,detail,Dock.Right);bottom.Children.Add(info);Bottom(bottom);
 var dg=table=new DataGrid{CanUserAddRows=false,CanUserDeleteRows=false,AutoGenerateColumns=false,Background=B("card"),BorderThickness=M(),Foreground=B("ink"),HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
 CanUserReorderColumns=false,HeadersVisibility=DataGridHeadersVisibility.Column,GridLinesVisibility=DataGridGridLinesVisibility.None,RowHeight=42,FontSize=13,RowHeaderWidth=0,SelectionMode=DataGridSelectionMode.Single,IsReadOnly=true,EnableRowVirtualization=true,EnableColumnVirtualization=false};
 Label(dg,pages[page]+"结果");
 VirtualizingPanel.SetVirtualizationMode(dg,VirtualizationMode.Recycling);
 if(check){
 var f=new FrameworkElementFactory(typeof(CheckBox));f.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty,new Binding("Name"){StringFormat="勾选 {0}"});f.SetBinding(CheckBox.IsCheckedProperty,new Binding("Chosen"){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});f.SetBinding(UIElement.IsEnabledProperty,new Binding("Allowed"));
 var cell=f;
 if(bulkBar!=null){
  cell=new FrameworkElementFactory(typeof(Grid));
  cell.SetBinding(UIElement.IsEnabledProperty,new Binding("IsEnabled"){Source=bulkBar});
  cell.AppendChild(f);
 }
 dg.Columns.Add(new DataGridTemplateColumn{Width=45,CellTemplate=new DataTemplate{VisualTree=cell},Header="选"});}
 string[] fields=heads??new[]{"项目|Name|2.2","类别|Kind|1.1","状态|Value|1.2","说明|Note|2.4"};
 foreach(string field in fields){var p=field.Split('|');
 var style=new Style(typeof(TextBlock));style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding(p[1])));
 if(p[1]=="When"){style.Setters.Add(new Setter(TextBlock.FontSizeProperty,11.7));}
 if(p[1]=="Kind")style.Setters.Add(new Setter(TextBlock.ForegroundProperty,B("teal")));
 if(p[1]=="Name"||p[1]=="Value"){
  var warn=new DataTrigger{Binding=new Binding("Warn"),Value=true};warn.Setters.Add(new Setter(TextBlock.ForegroundProperty,B("amber")));style.Triggers.Add(warn);
 }if(p[1]=="When"||p[1]=="Path"){style.Setters.Add(new Setter(TextBlock.FontFamilyProperty,mono));style.Setters.Add(new Setter(TextBlock.ForegroundProperty,B("sub")));}
 if(page==6&&(p[1]=="When"||p[1]=="Value")){
  dg.Columns.Add(Meter(p[0],p[1],double.Parse(p[2],System.Globalization.CultureInfo.InvariantCulture),style));continue;
 }
 if((FileModePage||page==5||page==6)&&p[1]=="Name"){dg.Columns.Add(NameTemplate(p[0],double.Parse(p[2],System.Globalization.CultureInfo.InvariantCulture),style));continue;}
 var binding=new Binding(p[1]);if(page==5&&p[1]=="When")binding.Converter=new InstalledDate();
 dg.Columns.Add(new DataGridTextColumn{Header=p[0],Binding=binding,Width=new DataGridLength(double.Parse(p[2],System.Globalization.CultureInfo.InvariantCulture),DataGridLengthUnitType.Star),ElementStyle=style,CanUserSort=true,SortMemberPath=p[1]=="Value"&&check?"Size":p[1]});}
 var normalWidths=dg.Columns.Select(c=>c.Width.IsStar?c.Width.Value:0).ToArray();
 void Fit(){
  if(dg.ActualWidth<150)return;
  bool large=page==2&&category=="大文件"&&normalWidths.Length==6;
  var widths=large?new double[]{0,2.38,1.83,0.01,1.76,3.15}:
   (page==2||page==11)&&normalWidths.Length==6&&(dg.Columns[4].Header as string??"").Contains("修改")&&dg.ActualWidth<855?
    new double[]{0,2.25,1.35,1.05,2.22,2.15}:normalWidths;double ratio=widths.Where((v,i)=>dg.Columns[i].Visibility==Visibility.Visible).Sum();
  var room=dg.ActualWidth-SystemParameters.VerticalScrollBarWidth-3-(check?45:0);
  for(int j=0;j<widths.Length;j++)if(widths[j]>0&&dg.Columns[j].Visibility==Visibility.Visible){
   var pixels=large&&j==3?88:Math.Floor((large?Math.Max(0,room-88):room)*widths[j]/ratio);
   if(dg.Columns[j].Width.IsStar||Math.Abs(dg.Columns[j].Width.Value-pixels)>1)dg.Columns[j].Width=new DataGridLength(pixels);
  }
 }
 fitResults=Fit;dg.SizeChanged+=(sender,args)=>{if(args.WidthChanged)Fit();};dg.Loaded+=(sender,args)=>Fit();
 dg.SelectionChanged+=(s,e)=>{pick=dg.SelectedItem as Row;string desc=pick==null?"选择记录查看路径和依据，双击展开详情":(pick.Path!=""&&!string.IsNullOrEmpty(pick.Path)?pick.Path+"   ·   ":"")+((pick.More??"").Replace("\n","   ")!=""?(pick.More??"").Replace("\n","   "):pick.Note);
 info.Text=FileModePage&&!string.IsNullOrEmpty(pick?.Path)?(dg.SelectedItems.Count>1?"已选中 "+dg.SelectedItems.Count+" 行     ·     ":"")+pick.Path:desc;info.ToolTip=C.Limit(desc,650);
 if(FileModePage){
  var guide=(pick as FileRow)?.File.Guide;
  if(pick is BrowserRow b&&!b.Folder){
   var f=new Item{P=b.Path,S=b.Size,Attr=b.Attr,Stamp=b.Stamp};
   guide=FileGuide.Describe(f,normalTab.Book?.ResolveOwner(f));
  }
  string hint=guide?.Summary;
  if(pick is FileRow file&&!file.Allowed)hint+="    ·    "+file.Note;
  if(pick is AI.Area a)hint=a.Detail??a.More;
  insight.Text=hint??"";insight.ToolTip=hint;insight.Visibility=string.IsNullOrEmpty(hint)?Visibility.Collapsed:Visibility.Visible;
  if(page==2&&category=="大文件"&&pick is FileRow)info.Text=pick.When+"    ·    "+info.Text;
 }
 };
 HookTable(dg);
 if(!FileModePage&&page!=6&&page!=7)PickMenu(dg,btns.OfType<Button>().Concat(new[]{detail}).ToArray());
 if(RowSelectionPage)dg.SelectionChanged+=(s,e)=>{if(dg==table){matchedSelection=null;explicitPageSelection=false;UpdateRowSelection();}};
 var host=new Grid();host.Children.Add(dg);
 var emptyTitle=T("",16,"ink",true);var emptyHint=T("",12,"sub");emptyHint.Margin=M(0,7,0,0);emptyTitle.Margin=M(0,12,0,0);
 var empty=V(NavMark(page,true),emptyTitle,emptyHint);empty.Margin=M(0,31,0,0);empty.Tag=new Action(()=>{
  bool query=localFilter.Text.Length>0;
  emptyTitle.Text=query?"没有匹配的项目":page==11&&disk==null?"查找旧环境与迭代版本":page==1?(virusView==2?"隔离区为空":virusView==3?"暂无防护事件":"暂无待处理的文件"):page==9?"暂无记录":page==4?"暂无可显示的窗口或规则":page==8?"正在检查本机状态":"此视图暂无项目";
  emptyHint.Text=query?"清除搜索或更换关键词":page==11&&disk==null?"选择「立即扫描」，也可先添加项目目录":page==1?(virusView==3?"可在 Windows 安全中心查看保护历史":virusView==2?"已隔离的文件可以在这里恢复或清除":"覆盖范围和未检查项目见「扫描报告」"):page==9?"操作完成后可在这里追溯结果":"可切换视图，或查看底部状态";
 });
 host.SizeChanged+=(s,e)=>{emptyHint.Visibility=host.ActualHeight>156?Visibility.Visible:Visibility.Collapsed;};
 empty.HorizontalAlignment=HorizontalAlignment.Center;empty.IsHitTestVisible=false;
 foreach(FrameworkElement elt in empty.Children)elt.HorizontalAlignment=HorizontalAlignment.Center;
 host.Children.Add(empty);dg.Tag=empty;
 body.Children.Add(Box(host,3));requery=()=>{
  if(filtering)StopFilter();
  var filtered=FilterRows();
  if(RowSelectionPage)BuildMatches(SortedRows(filtered),ShowRows);else ShowPage(filtered);
 };Query();
 }
 void LoadRows(IEnumerable<Row> rows){source=rows.ToList();pageN=0;Query();}
 IList<Row> rowSnapshot;string rowSnapshotQuery;
 void ShowPage(IEnumerable<Row> rows)=>ShowRows(rows as IList<Row>??rows.ToList());
 void ShowRows(IList<Row> rows){
  rowSnapshot=rows;rowSnapshotQuery=filter.Text.Trim();
  pageN=Math.Min(pageN,Math.Max(0,(rows.Count-1)/pageSize));
  int start=pageN*pageSize,stop=Math.Min(rows.Count,start+pageSize);
  var buffer=new List<Row>(stop-start);for(int i=start;i<stop;i++)buffer.Add(rows[i]);
  Display(buffer,rows.Count);
  if(page==3)BootCount();
 }
 void Display(List<Row> rows,int total){
 var previous=pick;bool live=page==6||page==7;
 var offset=live?FindBelow<ScrollViewer>(table)?.VerticalOffset??0:0;
 var retained=live?rows.FirstOrDefault(z=>previous!=null&&z.Key==previous.Key&&z.Extra==previous.Extra&&z.Kind==previous.Kind&&z.Path==previous.Path&&z.Name==previous.Name&&(page==6||z.Note==previous.Note)):
 rows.FirstOrDefault(z=>previous!=null&&z.Name==previous.Name&&z.Kind==previous.Kind&&z.Path==previous.Path);
 bool across=AcrossPages;
 explicitPageSelection=false;
 if(RowSelectionPage&&table.SelectedItems.Count>1)table.UnselectAll();
 table.ItemsSource=rows;pick=retained??(live?null:rows.FirstOrDefault());table.SelectedItem=pick;
 if(across)SelectMatches();
 if(RowSelectionPage)UpdateRowSelection();
 if(live&&offset>0)FindBelow<ScrollViewer>(table)?.ScrollToVerticalOffset(offset);
 if(live&&previous!=null&&pick==null)info.Text="原目标已离开当前列表，请重新选择。";
 if(table.Tag is FrameworkElement empty){empty.Visibility=total==0?Visibility.Visible:Visibility.Collapsed;if(total==0)(empty.Tag as Action)?.Invoke();}
 int n=Math.Max(1,(total+pageSize-1)/pageSize);prev.IsEnabled=pageN>0;next.IsEnabled=pageN+1<n;prev.Visibility=next.Visibility=n>1?Visibility.Visible:Visibility.Collapsed;number.Text=n==1?$"{total:N0} 项":$"{pageN+1} / {n} 页   ·   {total:N0} 项";
 number.ToolTip=number.Text;
 if(page==5&&n>1){
  number.Margin=M(6,0,0,0);
  number.Text=$"{pageN+1}/{n}  ·  {total:N0} 项";
 }
 if(page==2||page==11){
  if(n>1)number.Text=$"{pageN+1} / {n} 页   ·   {total:N0} 项";
  SyncBulkBar(total);CountSelected();
 }
 if(total==0){info.Text=filter.Text.Length>0?"按 Esc 清除搜索":"当前列表为空";info.ToolTip=null;}}
 Row Selected(){
  if(filtering)throw new Exception("正在更新筛选结果。");
  if(pick==null||table==null||!table.SelectedItems.Contains(pick))throw new Exception("请先选择一项");
  if(SelectedCount>1)throw new Exception("此操作一次处理一项，请单独选择目标。");
  return pick;
 }
 void Details(){if(RowSelectionPage&&SelectedCount>1){var rows=ChosenRows();Message("所选详情  ·  "+rows.Length+" 项",string.Join("\n\n",rows.Select(z=>RowText(z)+"\n"+z.More)));return;}var x=Selected();if(x is AI.Area area){current.AreaView=category;current.AreaPage=pageN;current.AreaQuery=filter.Text;EnterReview("工作区文件",area.FilesGroup.Source??area.FilesGroup,area.FilesGroup.Source!=null);return;}if(x is ReviewRow branch){OpenBranch(branch);return;}Message("项目详情",string.Join("\n",new[]{x.Name,x.Kind+"     "+x.Value+"     "+x.When,x.Note,x.Path,"",x.More}.Where(a=>a!=null)));}
 Button Locate()=>Btn("定位文件",()=>C.Reveal(Selected().Path));
 Button Sign()=>Btn("签名核验",VerifySignatures);
 Button CopyPath()=>Btn("复制路径",CopyPaths,2);
 string Folder(string title="选择文件夹"){
 using(var d=new WF.FolderBrowserDialog{Description=title,ShowNewFolderButton=true})return d.ShowDialog()==WF.DialogResult.OK?d.SelectedPath:"";}
}
