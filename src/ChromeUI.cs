using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Automation;

public partial class Shell{
 static readonly Dictionary<string,Geometry> strokes=new Dictionary<string,Geometry>();
 static Geometry InkPath(string data){
  if(!strokes.TryGetValue(data,out var art)){art=Geometry.Parse(data);art.Freeze();strokes.Add(data,art);}
  return art;
 }
 const string magnify="M17.6 10.3A7.3 7.3 0 1 1 3 10.3A7.3 7.3 0 1 1 17.6 10.3M15.7 15.7L21 21";
 const string refreshStroke="M20 4V10H14M4 20V14H10M4 9A8.2 8.2 0 0 1 19.6 8M20 15A8.2 8.2 0 0 1 4.4 16";
 const string checkStroke="M4 12L9 17L20 6";
 const string folderStroke="M2 18V6Q2 4 4 4H9L12 7H20Q22 7 22 9V18Q22 20 20 20H4Q2 20 2 18ZM2 10H22";
 const string plusStroke="M5 12H19M12 5V19";
 const string binStroke="M3 6H21M9 6V3H15V6M6 6L7 20Q7 21 8 21H16Q17 21 17 20L18 6M10 10V17M14 10V17";
 const string scanStroke="M3 9V5Q3 3 5 3H9M15 3H19Q21 3 21 5V9M3 15V19Q3 21 5 21H9M15 21H19Q21 21 21 19V15M3 12H21";
 static string ActionShape(string s){
  switch(s){
   case "快速扫描":case "立即扫描":case "开始扫描":case "扫描此处":case "全盘扫描":case "3.5 秒后捕获鼠标下的窗口":return scanStroke;
   case "刷新":case "刷新列表":case "刷新应用":case "重新扫描":case "重新检查":case "更新病毒库":return refreshStroke;
   case "新增":case "新建文件夹":case "添加目录":case "添加项目":return plusStroke;
   case "选择目录":case "浏览目录":case "浏览程序目录":case "打开":case "关联目录":case "定位文件":return folderStroke;
   case "保存设置":case "保存计划":case "启用所选":case "始终放行":return checkStroke;
   case "预览":case "开关影响":return "M2 12Q12 -3 22 12Q12 27 2 12ZM15 12A3 3 0 1 1 9 12A3 3 0 1 1 15 12";
   case "复制":case "复制路径":return "M8 8H20V21H8ZM4 15V3H15";
   case "删除所选":case "删除勾选":case "删除安装目录":case "强制删除文件夹":case "永久清除这份备份":case "删除规则":return binStroke;
   case "禁用所选":case "阻止出站":case "拦截同类窗口":return "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12M6 6L18 18";
   
   case "设置计划":case "扫描计划":return "M3 6H21V21H3ZM7 3V8M17 3V8M3 11H21M7 15H10M14 15H17";
   case "一键彻底卸载":return "M4 4L12 8L20 4M4 4L12 1L20 4V12M4 4V15L10 18M12 8V15M14 16L20 22M14 22L20 16";
   case "申请管理员权限":case "已获管理员权限":case "Windows 安全中心":case "保护历史":return "M12 2Q8 5 4 5V11Q4 18 12 22Q20 18 20 11V5Q16 5 12 2ZM8 12L11 15L16 9";
   case "强制结束":case "正常关闭":return "M6 6L18 18M6 18L18 6";
   case "展开明细":case "详细属性":return "M3 5H21M3 12H15M3 19H12M17 11L21 15L17 19";
   default:return null;
  }
 }
 void MarkTab(Button b,bool selected){
  b.Style=(Style)FindResource("strip");b.Padding=M(10,0,10,0);b.Margin=M(0,0,3,0);
  b.Background=Brushes.Transparent;b.Foreground=B(selected?"teal":"sub");b.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
  AutomationProperties.SetItemStatus(b,selected?"当前视图":"");
 }
 readonly List<Button> diskViews=new List<Button>();
 void TabStrip(int tabs,int selected,params UIElement[] elements){
  var strip=Wrap();strip.VerticalAlignment=VerticalAlignment.Center;
  for(int i=0;i<elements.Length;i++){
   if(elements[i] is Button button){
    if(i<tabs)MarkTab(button,i==selected);
    else{button.Padding=M(9,4,9,4);button.Margin=M(3,1,0,3);button.FontSize=12.5;
     if(button.FontWeight!=FontWeights.SemiBold){button.Background=Brushes.Transparent;button.BorderBrush=Brushes.Transparent;button.Foreground=B("sub");}}
   }
   strip.Children.Add(elements[i]);
  }
  var box=new Border{Child=strip,BorderBrush=B("line"),BorderThickness=M(0,0,0,1),Margin=M(0,0,0,12)};Top(box);
 }
 void ScanStrip(params Button[] buttons){
  diskViews.Clear();var strip=Wrap();
  foreach(var b in buttons){
   if(b==catButton||b==upButton||b==areaButton){b.Padding=M(10,5,10,5);b.Margin=M(0,0,5,3);}
   else if(!AiPage||aiTabs.ContainsValue(b)){MarkTab(b,false);if(!AiPage)diskViews.Add(b);}
   else{b.Padding=M(9,5,9,5);b.Margin=M(4,0,0,3);b.FontSize=12.5;}
   strip.Children.Add(b);
  }
  Top(new Border{Child=strip,BorderBrush=B("line"),BorderThickness=M(0,0,0,1),Margin=M(0,0,0,9)});
 }
 FrameworkElement StrokeIcon(string data,double size,string brush){
  var c=new Canvas{Width=24,Height=24};c.Children.Add(new System.Windows.Shapes.Path{Data=InkPath(data),Stroke=B(brush),StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
  return new Viewbox{Width=size,Height=size,Child=c,VerticalAlignment=VerticalAlignment.Center};
 }
 static void Label(DependencyObject u,string text){AutomationProperties.SetName(u,text);}
 static readonly string[] findTerms={"首页 状态 安全 保护 磁盘空间","威胁 隔离 杀毒 安全 快速扫描 Defender","缓存 垃圾 查重 重复 大文件 扫描 空间 文件夹","自启 开机 登录 禁用 服务 任务","广告 推送 窗口 放行","应用 卸载 安装 注册表 残留 删除","任务管理器 结束 CPU 内存 占用","连接 流量 网速 出站 防火墙","硬盘 健康 修复 还原点","日志 活动 恢复区 记录 备份","管理员 托盘 外观 主题 设置 后台 守护","Codex Antigravity 迭代 测试环境 专清 清理计划","资源管理器 浏览 预览 文件夹 磁盘"};
 Border sidebar;
 StackPanel brandName;
 bool folded;
 Action fitRail;
 TextBlock crumb;
 Button finder;
 void LayoutRail(){folded=!folded;fitRail?.Invoke();}
 Button ChromeButton(string path,string name,Action act){
  var button=Btn("",act,2);button.ToolTip=name;Label(button,name);
  button.Content=StrokeIcon(path,17,"sub");button.Padding=M(8,6,8,6);button.Margin=M(0);WindowChrome.SetIsHitTestVisibleInChrome(button,true);return button;
 }
 void NavigationTools(DockPanel title){
  var toggle=ChromeButton("M3 4H21V20H3ZM10 4V20M6 9H7M6 13H7","收起或展开侧栏  Ctrl+\\",LayoutRail);
  Place(title,toggle,Dock.Left);
  crumb=T("",12,"muted");crumb.Margin=M(6,0,0,0);Place(title,crumb,Dock.Left);
  finder=Btn("",Jump,2);finder.ToolTip="按页面或操作名称查找  Ctrl+K";Label(finder,"查找功能");
  finder.Content=H(StrokeIcon(magnify,15,"sub"),T("  查找功能   ",12,"sub"),T("Ctrl K",11,"muted",false,true));
  finder.Padding=M(9,5,9,5);finder.Margin=M(0,0,10,0);WindowChrome.SetIsHitTestVisibleInChrome(finder,true);Place(title,finder,Dock.Right);
 }
 void Jump(){
  if(busy)return;
  var win=new Window{Owner=this,Title="查找功能",Width=506,WindowStartupLocation=WindowStartupLocation.CenterOwner,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,SizeToContent=SizeToContent.Height,FontFamily=FontFamily,Foreground=B("ink")};
  var input=new TextBox{Height=41,FontSize=15,Padding=M(12,0,12,0),Margin=M(0,10,0,8)};Label(input,"查找页面或操作");
  var listing=V();var list=Scroll(listing);list.MaxHeight=304;
  int cursor=0,result=-1;var entries=new List<Tuple<int,Button>>();
  void activate(int i){result=i;win.Close();}
  void select(int i){
   cursor=i;
   for(int k=0;k<entries.Count;k++)entries[k].Item2.Background=k==cursor?B("sel"):Brushes.Transparent;
   if(i>=0&&i<entries.Count)entries[i].Item2.BringIntoView();
  }
  void update(){
   listing.Children.Clear();entries.Clear();var s=input.Text.Trim();
   foreach(int n in new[]{0,2,11,5,12,6,1,3,4,7,8,9,10}){
    if((pages[n]+" "+findTerms[n]).IndexOf(s,StringComparison.CurrentCultureIgnoreCase)<0)continue;
    var b=Btn("",()=>activate(n),2);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Margin=M(0,1,0,1);
    var line=new DockPanel();Place(line,NavMark(n,true),Dock.Left);Place(line,T("   "+pages[n],14),Dock.Left);
    var detail=T(findTerms[n],12,"sub");detail.Margin=M(20,0);line.Children.Add(detail);b.Content=line;Label(b,pages[n]);listing.Children.Add(b);entries.Add(Tuple.Create(n,b));
   }
   if(entries.Count==0)listing.Children.Add(T("没有找到功能，可以换用「卸载」或「自启」查找。",13,"sub"));
   select(0);list.ScrollToTop();
  }
  input.TextChanged+=(s,e)=>update();
  win.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape){e.Handled=true;win.Close();}
   else if(entries.Count>0&&(e.Key==Key.Down||e.Key==Key.Up)){e.Handled=true;select((cursor+(e.Key==Key.Down?1:-1)+entries.Count)%entries.Count);}
   else if(e.Key==Key.Enter&&entries.Count>0&&input.IsKeyboardFocused){e.Handled=true;activate(entries[cursor].Item1);}
  };
  var top=new DockPanel();Place(top,Btn("关闭",()=>win.Close(),2),Dock.Right);top.Children.Add(T("查找功能",19,"ink",true));
  var hint=T("输入操作或页面名称     ↑ ↓ 选择     Enter 进入     Esc 关闭",12,"sub");hint.Margin=M(0,12,0,0);
  win.Content=Box(V(top,input,list,hint),18);win.Loaded+=(s,e)=>input.Focus();update();win.ShowDialog();
  if(result>=0&&result!=page)Go(result);
 }
 void ChromeKeys(object sender,KeyEventArgs e){
  if(Keyboard.Modifiers==ModifierKeys.Control){
   if(e.Key==Key.K){e.Handled=true;Safe(Jump);}
   if(e.Key==Key.OemBackslash||e.Key==Key.Oem5){e.Handled=true;LayoutRail();}
  }
  if(e.Key==Key.Escape&&filter!=null&&filter.IsKeyboardFocusWithin&&!busy){
   e.Handled=true;if(filter.Text!="")filter.Clear();else table?.Focus();
  }
 }

 TextBlock[] Readouts(params string[] captions){
  var strip=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=captions.Length};
  var values=new TextBlock[captions.Length];
  for(int i=0;i<captions.Length;i++){
   var cell=new DockPanel{Margin=M(14,0,8,0),VerticalAlignment=VerticalAlignment.Center};
   var title=T(captions[i],12,"sub");title.Margin=M(0,0,10,0);Place(cell,title,Dock.Left);
   var value=values[i]=T("读取中…",13.5,"ink");value.FontWeight=FontWeights.SemiBold;
   value.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding("Text"){Source=value});cell.Children.Add(value);
   strip.Children.Add(new Border{Child=cell,BorderBrush=B("edge"),BorderThickness=M(i>0?1:0,0,0,0)});
  }
  var box=Box(strip,0);box.Padding=M(0,13,0,13);box.CornerRadius=new CornerRadius(10);box.Margin=M(0,0,0,12);Top(box);
  return values;
 }
 void Fact(TextBlock value,string text,bool warn=false,bool accent=false){
  value.Text=text;value.Foreground=B(warn?"amber":accent?"teal":"ink");
 }
 static string NumberOf(long n)=>n.ToString("N0");
 void PickMenu(DataGrid grid,Button[] commands){
  grid.PreviewMouseRightButtonDown+=(sender,e)=>{
   if(busy||filtering||table!=grid){e.Handled=true;return;}
   var hit=ParentOf<DataGridRow>(e.OriginalSource as DependencyObject);if(hit==null)return;
   if(!hit.IsSelected){grid.UnselectAll();hit.IsSelected=true;}
   pick=hit.Item as Row;
   var menu=new ContextMenu{PlacementTarget=grid,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint,Background=B("card"),Foreground=B("ink"),MinWidth=175};
   foreach(var b in commands){
    if(b.Visibility!=Visibility.Visible||!(b.Content is string name)||name.Contains("▾"))continue;
    var option=new MenuItem{Header=name,IsEnabled=b.IsEnabled,Padding=M(10,6,10,6),Background=B("card"),Foreground=b.Foreground==B("amber")?B("amber"):B("ink")};
    var chosen=pick;
    option.Click+=(o,a)=>{
     if(!busy&&!filtering&&table==grid&&b.IsEnabled&&b.IsVisible&&ReferenceEquals(chosen,pick))
      b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
     else Status("列表已更新，请重新选择。",true);
    };
    menu.Items.Add(option);
   }
   if(menu.Items.Count>0){e.Handled=true;menu.IsOpen=true;}
  };
 }
}
