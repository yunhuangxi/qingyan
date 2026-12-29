using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Threading;
using System.Text;
using Microsoft.Win32;
public partial class Shell{
 public List<StartupRow> bootRows;int histMode,windowMode;List<Row> cachedProcs,cachedNetwork;bool autoProcs=true,autoNet=true;
 public static string ExportCell(string p){
 var value=(p??"").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");
 var start=value.TrimStart();
 return start.Length>0&&"=+-@".IndexOf(start[0])>=0?"'"+value:value;}
 void Export(){
 if(filtering)throw new Exception("正在更新筛选结果，请稍后导出。");
 var selectedOnly=RowSelectionPage&&(table.SelectedItems.Count>1||explicitPageSelection);
 var current=selectedOnly?SelectedRows():(rowSnapshot??FilterRows().ToList()).ToArray();
 var dlg=new SaveFileDialog{FileName="清晏清单-"+C.Day+".txt",Filter="制表符文本|*.txt"};
 if(dlg.ShowDialog()!=true)return;
 File.WriteAllLines(dlg.FileName,new[]{"名称\t类别\t状态\t说明\t路径\t日期"}.Concat(current.Select(RowText)),Encoding.UTF8);Status("已保存"+(selectedOnly?"所选":"筛选后")+"的 "+current.Length+" 条记录，含本机路径，请妥善保管");}
 public async void Capture(){
 WindowState old=WindowState;WindowState=WindowState.Minimized;await Task.Delay(3500);var win=WindowWatch.Capture();WindowState=old;Activate();if(win==null){Status("没有捕获可读取的应用窗口",true);return;}
 windowMode=0;Go(4);LoadRows(new[]{win});Status("已捕获，请核对窗口标题与所属程序后添加规则");}
 void Pop(){
 Heading("弹窗拦截","捕获后核对窗口来源再拦截。放行规则优先，只自动关闭独立推广组件。",Btn("3.5 秒后捕获鼠标下的窗口",Capture,1));
 void group(int i){windowMode=i;Go(4);}
 TabStrip(3,windowMode,Btn("当前窗口",()=>group(0),windowMode==0?3:0),Btn("拦截与放行",()=>group(1),windowMode==1?3:0),Btn("最近记录",()=>group(2),windowMode==2?3:0),Btn("系统通知",()=>C.Launch("ms-settings:notifications")),Btn("网站推送",()=>Message("浏览器推送与网页广告","Edge   设置 → Cookie 和网站权限 → 通知\nChrome   设置 → 隐私和安全 → 网站设置 → 通知\n请在允许列表中撤销推送来源。网页内部广告和应用内嵌内容没有独立窗口，清晏不会关闭整个浏览器。")),Btn(Resident.Running&&opt.Pop?"守护已开启":"检查守护",()=>Go(10),2));
 void origin(){string p=Selected().Path;if(!C.Local(p))throw new Exception("请从当前窗口或规则中选择来源");Go(3);filter.Text=Path.GetFileName(p);}
 if(windowMode==0){Results(new[]{"窗口标题|Name|2.7","识别|Kind|1.2","进程|Value|1.1","程序|Note|1.7"},false,Btn("拦截同类窗口",()=>WindowAction("拦截"),1),Btn("始终放行",()=>WindowAction("放行")),Btn("关闭一次",()=>WindowAction("关闭")),Locate(),Btn("查找启动来源",origin),Btn("卸载来源",()=>C.Launch("ms-settings:appsfeatures")),Sign());LoadRows(WindowWatch.All());}
 else if(windowMode==1){
 List<Rule> rules;
 try{rules=WindowWatch.ReadRules();}
 catch(Exception e){Results(null,false,Btn("重新读取",()=>group(1)),Btn("备份并重置规则",()=>{
 if(!Dialog("重置窗口规则","将异常规则保存为独立备份并重置列表。原有的放行和拦截规则将失效。","备份并重置"))return;
 string file=C.Data("rules.json");File.Copy(file,file+"."+Guid.NewGuid().ToString("N")+".bak");C.Put("rules.json",new Rule[0]);group(1);}));Status(e.Message,true);return;}
 Results(null,false,Btn("移走独立推广组件",IsolateComponents),Btn("删除规则",()=>RemoveRules(rules)),Btn("查找启动来源",origin),Locate());
 LoadRows(RuleRows(rules));}
 else{Results();LoadRows(C.Logs().Where(x=>x.Kind=="窗口守护"));}}
 Row appTarget;
 Action refreshApps,reloadApps;
 Action<Row,DeleteBatch,string> finishSoftwareDelete;
 bool resumeFolders,showPossible;
 string appQuery="",appDeleteText="",appDeleteDetails="",appFailedFile="";
 void Apps(){
 int mode=0;
 AppFolders folders=null;
 var scopeLine=T("",13,"teal");var folderBar=new DockPanel{Visibility=Visibility.Collapsed,Margin=M(0,0,0,7)};
 var locateFailed=Btn("定位未删文件",()=>{goBackAfterBrowse();Visit(appFailedFile);},3);
 locateFailed.Visibility=C.Local(appFailedFile)?Visibility.Visible:Visibility.Collapsed;
 var outcome=T(appDeleteText,12,"sub");var receipt=new DockPanel{Margin=M(0,0,0,8),Visibility=appDeleteText==""?Visibility.Collapsed:Visibility.Visible};
 Button changes=null,candidates=null,refresh=null,installed=null,missing=null,unknown=null,backups=null,remove=null,restore=null,uninstall=null,thorough=null,related=null,erase=null,deep=null,locate=null,copy=null;
 candidates=Btn("同名候选",()=>{showPossible=!showPossible;displayFolders(false);},3);
 reloadApps=()=>{if(mode==3)traces(true);else if(mode==4)render(4,C.Logs().Where(x=>x.Kind=="安装变动"),"已刷新安装变动记录",true);else reload(mode,"",true);};
 refresh=Btn("刷新应用",reloadApps);
 void render(int kind,IEnumerable<Row> rows,string message,bool keepFilter=false){
  if(kind!=mode){
   listSort="";pageN=0;foreach(var c in table.Columns)c.SortDirection=null;
   if(kind!=3&&mode!=3)keepFilter=true;
  }
  mode=kind;
  refresh.Content=kind==3?"重新核对":"刷新应用";
  folderBar.Visibility=kind==3?Visibility.Visible:Visibility.Collapsed;
  if(kind!=3){resumeFolders=false;showPossible=false;}
  foreach(var b in new[]{thorough,uninstall,related,erase,deep,locate,copy,remove,restore})b.Visibility=Visibility.Collapsed;
  void show(params Button[] buttons){foreach(var b in buttons)b.Visibility=Visibility.Visible;}
  erase.Content=kind==0?"删除安装目录":"强制删除文件夹";
  if(kind==0)show(thorough,uninstall,related,deep,locate,erase);
  if(kind==1)show(remove,related,copy);
  if(kind==5)show(thorough,uninstall,related,copy);
  if(kind==2)show(restore);
  if(kind==3)show(erase,deep,locate,copy);
  void mark(Button b,bool active)=>MarkTab(b,active);
  mark(installed,kind==0);mark(missing,kind==1);mark(unknown,kind==5);mark(backups,kind==2);mark(changes,kind==4);
  var headers=kind==5?new[]{"软件名称","登记范围","核实状态","安装日期","版本 / 发行方"}:kind==1?new[]{"软件名称","状态","登记范围","原版本","核对结果"}:kind==2?new[]{"原软件名称","备份类型","原版本","备份时间","发行方"}:kind==3?new[]{"目录名称","来源","实测大小","文件数","关联依据"}:kind==4?new[]{"安装变动","类型","时间","记录时间","说明"}:new[]{"软件名称","登记范围","登记估算","安装日期","版本 / 发行方"};
  for(int i=0;i<headers.Length;i++)table.Columns[i].Header=headers[i];
  table.Columns[2].SortMemberPath=kind==0||kind==3?"Size":"Value";
  if(!keepFilter&&filter.Text!="")filter.Clear();if(keepFilter){source=rows.ToList();Query();}else LoadRows(rows);Status(message);
 }
 void reload(int kind,string message="",bool keep=false){
  if(page!=5||busy)return;
  Run(w=>Tuple.Create(Programs.Inventory(),AppRegistry.Backups()),result=>{
   var inv=result.Item1;var saved=result.Item2;
   unknown.ToolTip=inv.Unverified.Count+" 条登记暂时无法确认";missing.ToolTip=inv.Stale.Count+" 条记录的目录或程序路径失效";backups.ToolTip=saved.Count+" 条可恢复的登记";
   string explain=kind==5?"缺少路径或无法核实，可能包含 Windows Installer 组件。保留登记。":kind==1?"显示失效或已移除目录的登记。只允许移除证据完整的记录。":kind==2?"恢复会写回原注册表项，不会重装软件。":"已排除 "+inv.Stale.Count+" 条失效记录，另有 "+inv.Unverified.Count+" 条待核实。选择「关联目录」查看实测占用。";
   if(inv.Errors>0)explain+="  另有 "+inv.Errors+" 处登记未能完整读取。";
   render(kind,kind==1?(IEnumerable<Row>)inv.Stale:kind==2?(IEnumerable<Row>)saved:kind==5?inv.Unverified:inv.Installed,message==""?explain:message,keep);
  });
 }
 void write(bool undo){
  SystemSelection(undo?SystemTask.Restore:SystemTask.Remove,report=>reload(undo?2:1,report.Summary,true));
 }
 void displayFolders(bool keep){
  if(folders==null||appTarget==null)return;
  if(folders.Possible.Count==0)showPossible=false;
  candidates.Visibility=folders.Possible.Count>0?Visibility.Visible:Visibility.Collapsed;
  candidates.Content=showPossible?"返回明确关联":"同名候选  "+folders.Possible.Count;
  scopeLine.Text=appTarget.Name+"    /    "+(showPossible?"仅名称一致，归属未核实":folders.Summary);scopeLine.ToolTip=scopeLine.Text;
  render(3,showPossible?folders.Possible:folders.Confirmed,showPossible?"同名不足以确认归属，请自行判断。":"实测为文件逻辑大小。已排除共享目录，跳过链接及未能访问的项目。",keep);
 }
 void traces(bool keep=false,string message=""){
  var app=appTarget;if(app==null)throw new Exception("请先选定软件");
  Run(w=>Programs.InspectApp(app,w),result=>{
   folders=result;displayFolders(keep);
   if(message!="")Status(appDeleteText!=""&&appDeleteText.EndsWith(message)?(appFailedFile!=null&&appFailedFile!=""?"可定位未删文件，在文件管理里右键查看占用进程。":"已重新核对目录。文件大小按逻辑长度统计，实际释放的磁盘空间可能不同。"):message);
  },true);
 }
 void relatedTo(Row app){
  if(!appDeleteText.StartsWith(app.Name+"    /    ",StringComparison.OrdinalIgnoreCase)){
   appFailedFile=appDeleteText=appDeleteDetails="";receipt.Visibility=Visibility.Collapsed;
  }
  appTarget=app;showPossible=false;traces();
 }
 void last(){
  var prior=C.Get<Row>("remnant.json");if(string.IsNullOrWhiteSpace(prior.Name))throw new Exception("尚未发起卸载或删除安装目录。");
  relatedTo(prior);
 }
 void goBackAfterBrowse(){
  resumeFolders=mode==3;appQuery=filter.Text;
 }
 void remember(Row app){
  if(!string.IsNullOrEmpty(app.Name))C.Put("remnant.json",app);
 }
 finishSoftwareDelete=(app,batch,msg)=>{
  string dest=batch.RemotePath??batch.Plans.FirstOrDefault()?.Target??app.Path;
  bool removed=batch.Done.Trees.Contains(dest??"");
  string errors=string.Join("\n",batch.Failed.Concat(batch.Plans.SelectMany(z=>z.Reasons)).Take(12));
  if(removed&&C.Eq(app.Path,dest)){
   try{Programs.RememberRemoved(app);remember(app);}catch(Exception ex){errors+="\n未能保存复查记录   "+C.Human(ex);}
  }
  appFailedFile=batch.RemoteBlocked??batch.Plans.Select(z=>z.FirstBlockedFile).FirstOrDefault(C.Local);
  locateFailed.Visibility=C.Local(appFailedFile)?Visibility.Visible:Visibility.Collapsed;
  appDeleteText=app.Name+"    /    "+msg;
  appDeleteDetails=appDeleteText+"\n\n"+dest+(errors==""?"":"\n\n未删原因与路径\n"+errors);
  outcome.Text=appDeleteText;outcome.ToolTip=appDeleteDetails;outcome.Foreground=B(errors==""?"teal":"amber");
  receipt.Visibility=Visibility.Visible;
  if(mode==3||!removed&&(batch.Plans.Count>0||batch.RemotePath!=null)){appTarget=app;traces(mode==3,msg);}
  else if(removed)reload(0,msg,true);
  else Status(C.Limit(errors,110),true);
 };
 Heading("软件管理","筛选后可批量彻底卸载。确认一次，依次处理卸载、专属目录、残留与失效登记。",refresh);
 var exportApps=Btn("导出清单",Export);
 installed=Btn("已安装",()=>reload(0));missing=Btn("失效记录",()=>reload(1));unknown=Btn("待核实",()=>reload(5));backups=Btn("记录备份",()=>reload(2));
 TabStrip(5,0,installed,missing,unknown,backups,changes=Btn("安装变动",()=>render(4,C.Logs().Where(x=>x.Kind=="安装变动"),"此处展示历史事件，当前状态以刷新后的列表为准。")),Btn("复查上次卸载",last),Btn("检查应用更新",()=>{if(Dialog("检查应用更新","调用系统 WinGet 联网查询可用版本。根据系统设置访问软件源，不安装任何更新。","查询"))Run(w=>Programs.Updates(),s=>Message("可用更新",s));}),exportApps);
 Place(folderBar,candidates,Dock.Right);folderBar.Children.Add(scopeLine);Top(folderBar);
 Place(receipt,Btn("收起",()=>{receipt.Visibility=Visibility.Collapsed;appDeleteText=appDeleteDetails=appFailedFile="";},2),Dock.Right);
 Place(receipt,Btn("处理明细",()=>Message("处理明细",appDeleteDetails),2),Dock.Right);
 Place(receipt,locateFailed,Dock.Right);receipt.Children.Add(outcome);Top(receipt);
 thorough=Btn("一键彻底卸载",()=>{
  var startMode=mode;
  SystemSelection(SystemTask.Thorough,report=>{
   receipt.Visibility=Visibility.Collapsed;appDeleteText=appDeleteDetails=appFailedFile="";
   reload(startMode,report.Summary,true);
  });
 },1);
 thorough.ToolTip="卸载成功后自动复查。只删除确认清单中可核实的专属文件，先备份再清理失效登记。";
 uninstall=Btn("卸载与复查",()=>{
  var startMode=mode;
  var apps=ChosenRows();
  SystemSelection(SystemTask.Uninstall,report=>{
   if(apps.Length==1&&(report.Success>0||report.Pending>0))Safe(()=>remember(apps[0]));
   reload(startMode,report.Summary,true);
  });
 });
 related=Btn("关联目录",()=>relatedTo(Selected()));
 erase=Btn("强制删除文件夹",()=>{
  var targets=ChosenRows();
  if(targets.Length>1){
   receipt.Visibility=Visibility.Collapsed;appDeleteText=appDeleteDetails=appFailedFile="";
   DeleteProducts(targets,mode==3?appTarget:null,msg=>{if(mode==3)traces(true,msg);else reload(0,msg,true);});
   return;
  }
  var r=Selected();
  if(mode==0){
   if(!r.HasInstallFolder||!Directory.Exists(r.Path)||!Programs.SafeAppPath(r.Path,r,source)){relatedTo(r);return;}
   DeleteTargets(new[]{r.Path},true,null,r);
  }else if(mode==3&&r is AppFolder measured)DeleteTargets(new[]{r.Path},true,null,appTarget,measured);
 },4);
 deep=Btn("深度检查目录",()=>{
  if(SelectedCount>1){
   var marked=SelectedRows();
   var paths=marked.Where(row=>C.Local(row.Path)&&row.Path.Length>3&&
     (mode==0?row.HasInstallFolder&&Programs.SafeAppPath(row.Path,row,source):mode==3&&row is AppFolder))
    .Select(row=>row.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   if(paths.Length==0)throw new Exception("所选记录没有可核对的独立安装目录。");
   if(paths.Any(x=>x.Contains(";")))throw new Exception("路径含分号，无法安全地合并扫描范围。");
   if(marked.Length>paths.Length&&!Dialog("批量检查目录","共选中 "+marked.Length+" 项，将扫描 "+paths.Length+" 个独立目录，跳过未核实、共享或重复的目录。","开始扫描"))return;
   goBackAfterBrowse();scope=string.Join(";",paths);Go(2);Index();return;
  }
  var z=Selected();
  if(mode==0&&(!z.HasInstallFolder||!Programs.SafeAppPath(z.Path,z,source))){relatedTo(z);return;}
  if(!C.Local(z.Path)||!Directory.Exists(z.Path))throw new Exception("目录不可用，请重新核对。");
  goBackAfterBrowse();scope=z.Path;Go(2);Index();
 });
 locate=Btn("浏览目录",()=>{var path=Selected().Path;goBackAfterBrowse();Visit(path);});copy=CopyPath();
 remove=Btn("备份并移除",()=>write(false),1);restore=Btn("恢复记录",()=>write(true),1);
 Results(new[]{"软件名称|Name|2.5","登记范围|Kind|1.15","登记大小|Value|1.05","安装日期|When|1.55","版本 / 发行方|Note|2.15"},false,
 thorough,uninstall,remove,restore,related,erase,deep,locate,copy);
 foreach(var b in new[]{remove,restore,erase})b.Visibility=Visibility.Collapsed;
 void updateActions(){
  bool multi=SelectedCount>1;
  exportApps.Content=multi||explicitPageSelection?"导出所选":"导出清单";deep.Content=multi?"批量检查目录":"深度检查目录";
  int count=SelectedCount;
  foreach(var button in new[]{related,locate})button.IsEnabled=count==1;
  foreach(var button in new[]{thorough,uninstall,erase,remove,restore,copy,deep})button.IsEnabled=count>0;
  thorough.Content=multi?"一键彻底卸载  "+count:"一键彻底卸载";
  uninstall.Content=multi?"批量卸载  "+count:"卸载与复查";
  erase.Content=multi?"批量删除目录  "+count:mode==0?"删除安装目录":"强制删除文件夹";
  remove.Content=multi?"批量备份并移除  "+count:"备份并移除";
  restore.Content=multi?"批量恢复登记  "+count:"恢复记录";
 }
 explicitChanged=updateActions;
 table.SelectionChanged+=(s,e)=>{if(s==table)updateActions();};
 refreshApps=()=>{if((mode<=2||mode==5)&&page==5&&!busy&&SelectedCount<=1&&IsActive&&IsEnabled&&OwnedWindows.Count==0)reload(mode,"",true);};
 int first=appLanding;appLanding=0;
 if(first==0&&resumeFolders&&appTarget!=null){resumeFolders=false;filter.Text=appQuery;traces(true);}
 else reload(first);
 }
 int appLanding;
 TextBlock[] processFacts;int sampleVersion;System.Windows.Controls.DataGrid sampling;
 async void Sample(bool procs){
 var oldTable=table;if(sampling==oldTable||busy)return;sampling=oldTable;var version=++sampleVersion;
 try{var list=await Task.Run(()=>procs?Machine.Procs():Machine.Connections());if(version!=sampleVersion||table!=oldTable||busy||processDialog||table.SelectedItems.Count>1)return;
 if(procs)cachedProcs=list;else cachedNetwork=list;source=procs?FilterOwners(list):list;
 if(procs&&processFacts!=null){
  largestWorkingSet=source.Count==0?1:source.Max(z=>z.Size);
  Fact(processFacts[0],NumberOf(source.Count));
  Fact(processFacts[1],source.Any(z=>z.Value.StartsWith("CPU "))?Math.Min(100,source.Sum(z=>z.Cpu)).ToString("0.0")+"%":"采样中",false,true);
  Fact(processFacts[2],C.Fmt(source.Sum(z=>z.Size)));processFacts[2].ToolTip="各进程工作集之和，可能重复计入共享内存。内存条以当前最大工作集为满格。";
  Fact(processFacts[3],C.Fmt(source.Sum(z=>z.Rate))+"/s");
 }
 Query();}
 catch(Exception e){if(version==sampleVersion&&table==oldTable)Status(e.Message,true);}finally{if(version==sampleVersion)sampling=null;}}
 void Processes(){
 Button toggle=null;
 toggle=Btn(autoProcs?"暂停刷新":"继续刷新",()=>{autoProcs=!autoProcs;toggle.Content=autoProcs?"暂停刷新":"继续刷新";sampleVersion++;sampling=null;if(autoProcs)Sample(true);});
 Heading("进程监控","按 CPU、内存或读写速率排序。按住 Ctrl 或 Shift 可选择多个进程。",toggle);
 OwnerBar();processFacts=Readouts("进程数","CPU 合计","工作集合计","读写合计");Results(new[]{"程序|Name|2.1","进程号|Kind|1.2","CPU|Value|1.3","内存|When|1.3","I/O 速率|Note|2.6"},false,Btn("正常关闭",()=>StopApp(false),1),Btn("强制结束",()=>StopApp(true),4),Btn("浏览程序目录",()=>Visit(Selected().Path)),Btn("刷新列表",()=>Sample(true)),Sign(),CopyPath());
 if(cachedProcs!=null)LoadRows(FilterOwners(cachedProcs));Sample(true);pulse=()=>{if(autoProcs&&!processDialog&&table.SelectedItems.Count<=1)Sample(true);};}
 void Network(){
 Button toggle=null,activeTab=null,rulesTab=null;bool showingRules=false;
 void tabs(bool rules){
  MarkTab(activeTab,!rules);MarkTab(rulesTab,rules);
  string[] h=rules?new[]{"程序","类型","规则状态","限制路径",""}:new[]{"程序","协议","状态","远端或监听地址","本地端点"};
  for(int n=0;n<h.Length;n++)table.Columns[n].Header=h[n];
  table.Columns[4].Visibility=rules?Visibility.Collapsed:Visibility.Visible;
  fitResults?.Invoke();
 }
 void connections(){showingRules=false;tabs(false);sampleVersion++;sampling=null;toggle.Content=autoNet?"暂停刷新":"继续刷新";if(cachedNetwork!=null)LoadRows(cachedNetwork);else LoadRows(new Row[0]);Sample(false);}
 toggle=Btn(autoNet?"暂停刷新":"继续刷新",()=>{if(showingRules){autoNet=true;connections();return;}autoNet=!autoNet;toggle.Content=autoNet?"暂停刷新":"继续刷新";sampleVersion++;sampling=null;if(autoNet)Sample(false);});
 Heading("网络管理","本机 TCP 与 UDP 端点。速率汇总活动网卡，应用限制仅管理清晏创建的出站规则。",toggle);
 var flow=Readouts("接收速率","发送速率","累计接收","累计发送");
 TabStrip(2,0,activeTab=Btn("查看连接",connections),rulesTab=Btn("已设规则",rules),Btn("系统防火墙",()=>Launch("mmc.exe",C.Quote(C.Sys("wf.msc"))),2));
 long[] first=Machine.Counters(),last=first;DateTime then=DateTime.Now;
 void rules(){var all=Machine.Rules(false);var active=Machine.Rules();showingRules=true;tabs(true);sampleVersion++;sampling=null;toggle.Content="继续刷新";LoadRows(all.Select(p=>new Row(Path.GetFileName(p),"出站规则",active.Contains(p)?"已启用":"已停用",p,p)));Status("规则列表已暂停刷新。选择应用可撤销限制。");}
 void change(bool add){SystemSelection(add?SystemTask.Block:SystemTask.Unblock,result=>{rules();Status(result.Summary);});}
 Results(new[]{"程序|Name|1.45","协议|Kind|.8","状态|Value|1.2","远端或监听地址|Note|2.4","本地端点|Extra|1.7"},false,
 Btn("阻止出站",()=>change(true),4),Btn("撤销限制",()=>change(false)),Locate(),CopyPath());
 if(cachedNetwork!=null)LoadRows(cachedNetwork);Sample(false);
 pulse=()=>{var now=DateTime.Now;var b=Machine.Counters();double t=Math.Max(.1,(now-then).TotalSeconds);Fact(flow[0],C.Fmt(Math.Max(0,(long)((b[0]-last[0])/t)))+"/s",false,true);
 Fact(flow[1],C.Fmt(Math.Max(0,(long)((b[1]-last[1])/t)))+"/s");Fact(flow[2],C.Fmt(Math.Max(0,b[0]-first[0])));Fact(flow[3],C.Fmt(Math.Max(0,b[1]-first[1])));then=now;last=b;if(autoNet&&!showingRules)Sample(false);};}
 void Health(){
 Heading("系统体检","读取系统防护、存储设备健康状态、防火墙与重启标记。修复和还原点操作需要管理员权限。",Btn("重新检查",()=>Go(8),1));
 var facts=Readouts("检查项目","存储设备","重启提示");
 void sfc(bool fix){if(Dialog(fix?"系统文件检查与修复":"验证系统文件",fix?"Windows 将使用 SFC 检查并尝试修复受保护的系统文件。建议先创建还原点。":"使用 Windows SFC 只读检查受保护的系统文件，运行时请保持窗口开启。","开始"))Run(w=>Machine.Integrity(fix,w),x=>Message("系统文件检查",x));}
 Results(null,false,Btn("验证完整性",()=>sfc(false)),Btn("检查并修复",()=>sfc(true)),Btn("创建还原点",()=>{if(Dialog("创建还原点","由系统保护功能建立本机还原点，需要已启用系统保护。","创建"))Run(w=>Machine.Point(),s=>Message("系统还原",s));}),Btn("系统保护",()=>Launch("SystemPropertiesProtection.exe")),Btn("系统更新",()=>C.Launch("ms-settings:windowsupdate")));
 Run(w=>Machine.Check(),records=>{
   var restart=records.FirstOrDefault(r=>r.Kind=="重启状态");
   foreach(var r in records)r.Warn=r.Value=="未开启"||r.Value=="待重启"||r.Value=="警告"||r.Value=="异常"||(r.Note??"").Contains("剩余不足");
   Fact(facts[0],records.Count+" 项");Fact(facts[1],records.Count(r=>r.Kind=="硬盘健康"&&r.Value!="未知"&&r.Value!="未读取")+" 个有报告");
   Fact(facts[2],restart?.Value??"未读取",restart?.Warn==true);LoadRows(records);
  });}
 void History(){
 Heading("恢复与记录","文件恢复区与 Defender 病毒隔离区相互独立。恢复到原位置，不覆盖新文件。",Btn("标为已读",()=>{C.Write(C.Data("read"),C.Now);Status("本地提醒已读");},3));
 if(resumePage>=0)Tools(Btn("返回上次页面  ·  "+pages[resumePage],()=>{int n=resumePage;resumePage=-1;Go(n);},1));
 void group(int n){histMode=n;Go(9);}
 TabStrip(3,histMode,Btn("活动记录",()=>group(0),histMode==0?3:0),Btn("文件恢复区",()=>group(1),histMode==1?3:0),Btn("启动变动",()=>group(2),histMode==2?3:0),Btn("安全历史",()=>C.Launch("windowsdefender://history")),Btn("系统还原",()=>Launch("rstrui.exe")));
 if(histMode==1){
 Results(new[]{"文件|Name|1.6","大小|Value|1","暂存时间|When|1.8","原始路径|Path|3"},false,Btn("恢复原件",()=>ApplyVault(false),1),Btn("永久清除这份备份",()=>ApplyVault(true)),CopyPath());
 var r=Vault.List();LoadRows(r);Status("恢复区共占用 "+C.Fmt(r.Sum(x=>x.Size))+"    ·    不会自动清空");}
 else{Results(new[]{"记录|Name|2.2","分类|Kind|1.2","时间|When|2","说明|Note|3"},false,Btn("导出当前清单",Export),Btn("启动项管理",()=>Go(3)),Btn("打开本地数据目录",()=>C.Launch(C.Root),2));
 LoadRows(C.Logs().Where(x=>histMode==0||x.Kind=="启动变动"||x.Kind=="启动管理"));}}
}
