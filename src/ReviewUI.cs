using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
public partial class Shell{
 public class ScanTab{
 public Files Index;public ReviewBook Book;public AI Agent;public ReviewGroup Focus;
 public Dictionary<Item,FileRow> Pick=new Dictionary<Item,FileRow>();public string View="应用归类";
 public Dictionary<string,long> Marked=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
 public string QueryText="",OrderBy="",AreaView="项目占用",AreaQuery="",Project="";public int AreaPage;public bool Desc;public int SavedPage;public double Offset;
 public long PickBytes;public bool Loading;
 internal SelectionTotals Totals;
 }
 ScanTab normalTab=new ScanTab(),aiTab=new ScanTab();
 ScanTab current=>page==11?aiTab:normalTab;
 bool AiPage=>page==11;
 public Files disk{get=>current.Index;set=>current.Index=value;}
 Dictionary<Item,FileRow> selected=>current.Pick;
 string category{get=>current.View;set=>current.View=value;}
 Button catButton,upButton,detailButton,areaButton,aiDeleteLine;
 readonly Dictionary<string,Button> aiTabs=new Dictionary<string,Button>();
 void ResetDisk(){aiTab=new ScanTab();normalTab=new ScanTab();similar=null;}
 void Attach(ScanTab tab,Item f,FileRow row){
 row.PropertyChanged+=(o,e)=>{if(e.PropertyName!="Chosen")return;
 if(row.Chosen){
 if(row.Identity==null)try{row.Identity=Files.SelectionId(f);}
 catch(Exception ex){row.Chosen=false;Status(ex.Message,true);return;}
 if(!tab.Pick.ContainsKey(f)){tab.Pick[f]=row;tab.PickBytes+=f.S;tab.Totals=null;}
 }else if(tab.Pick.Remove(f)){tab.PickBytes-=f.S;tab.Totals=null;}
 if(!tab.Loading&&current==tab)CountSelected();};
 }
 FileRow Make(ScanTab tab,Item f){
 if(f.Guide==null)f.Guide=FileGuide.Describe(f,tab.Book?.ResolveOwner(f));
 if(tab.Pick.TryGetValue(f,out var existing)&&!existing.Compact)return existing;
 string reason=tab.Agent==null?Files.ManualReason(f,opt):null;
 var z=existing??new FileRow(f,opt,reason){Identity=f.EnvId??f.Suggested};
 if(existing!=null)z.Populate(f,opt,reason);
 if(tab.Agent==null){
  if(!z.Allowed)z.Note=reason;
  else if(f.Group==0&&f.Suggested==null)z.Note=f.Guide.Hint;
 }
 z.More=f.Guide.Summary+"\n依据  "+f.Guide.Evidence+"\n"+(f.Policy==0?"修改于 "+f.Time+(f.Group!=0?" · 已逐字节核对重复内容":""):z.More);
 if(existing==null)Attach(tab,f,z);return z;}
 void ToggleSuggested(ScanTab tab,ReviewGroup group,bool on){
 if(group==null)return;tab.Loading=true;
 try{foreach(var f in group.Ready){if(on&&!tab.Pick.ContainsKey(f))Make(tab,f).Chosen=true;
 if(!on&&tab.Pick.TryGetValue(f,out var old))old.Chosen=false;}}
 finally{tab.Loading=false;}}
 ScanTab InitTab(Files index,ReviewBook book,AI agent=null){
 var tab=new ScanTab{Index=index,Book=book,Focus=book.Root,Agent=agent};
 if(agent!=null){tab.View=agent.Environments.Count>0?"测试环境":agent.Iterations.Count>0?"测试与迭代":"应用归类";}
 if(opt.AutoPick&&agent==null)ToggleSuggested(tab,book.Root,true);return tab;}
 void ClearPicked(){
  if(busy)return;
  afterFilter=null;
  current.Marked.Clear();current.Pick=new Dictionary<Item,FileRow>();current.PickBytes=0;current.Totals=null;
  RefreshChecks();
 }
 void ReviewMode(string view,ReviewGroup to=null)=>EnterReview(view,to,false);
 void EnterReview(string view,ReviewGroup to,bool keepSearch){
 if(disk==null){Status("请先开始扫描",true);return;}
 current.OrderBy="";foreach(var c in table.Columns)c.SortDirection=null;category=view;current.Focus=to??current.Book?.Root;pageN=0;
 if(!keepSearch&&filter.Text!=""){settingFilter=true;try{filter.Clear();}finally{settingFilter=false;}}Query();
 if(view=="完全重复"&&!disk.DedupDone)Status("点击内容查重，对候选文件作完整比对。");
 if(view=="相似图片"&&similar==null)Pictures();}
 void OpenBranch(ReviewRow z){EnterReview("应用归类",z.Branch.Source??z.Branch,z.Branch.Source!=null);}
 void ParentGroup(){if(current.Book==null)return;
 var g=current.Focus;
 if(category=="工作区文件"){var tab=current;ReviewMode(tab.AreaView);filter.Text=tab.AreaQuery;pageN=tab.AreaPage;Query();return;}
 EnterReview("应用归类",category=="应用归类"&&g?.Parent!=null?g.Parent:current.Book.Root,category=="应用归类");}
 void SyncGroup(ReviewRow z){
 var g=z.Branch;z.Updating=true;
 if(g.Targets.Count>0){z.Chosen=g.Targets.All(p=>current.Marked.ContainsKey(p));z.When=z.Chosen?"已选整个文件夹":g.Targets.Count>1?g.Targets.Count+" 个文件夹":"整个文件夹";z.Notify("When");z.Updating=false;return;}
 var scope=g.Ready.Count>0?g.Ready:g.Data;
 int n=0;long amount=0;var picks=selected;
 if(picks.Count>0)foreach(var f in scope)if(picks.ContainsKey(f)){n++;amount+=f.S;}
 z.When=g.Ready.Count>0?(n==g.Ready.Count?"建议已选 ":"建议 "+n+"/"+g.Ready.Count+"  ")+C.Fmt(amount):n>0?"手选 "+n+" 项":AiPage?"手动选择":"无预选";
 z.Chosen=n>0&&n==scope.Count;z.Notify("When");z.Updating=false;}
 ReviewRow PreviewGroup(ReviewGroup g){
 string tip=g.Children.Count>0?string.Join("、",g.Children.Values.OrderByDescending(x=>x.Ready.Count>0).ThenByDescending(x=>x.Bytes).Select(x=>x.Name).Take(4)):g.Why;
 string note=g.Children.Count>0?g.Children.Count+" 类  ·  "+g.Data.Count.ToString("N0")+" 项":g.Data.Count.ToString("N0")+" 项";
 var z=new ReviewRow{Branch=g,Name=g.Name,Value=C.Fmt(g.Bytes),Kind=note,Size=g.Bytes,Path=g.Targets.Count==1?g.Targets.First():"",Note=tip,
 More=g.Targets.Count>0?"整夹删除包含目录中的其他内容。":tip+"    /    "+(g.Ready.Count>0?"勾选只影响建议项。":"手动选择此组文件。")+"双击查看下一级。",Allowed=g.Targets.Count>0||g.Ready.Count>0||g.Data.Count>0};
 if(SkipBranch(g)){
 z.Allowed=false;z.Note="含保护目录";z.More="已在偏好设置中保护，可展开查看其他文件。";}
 SyncGroup(z);
 z.PropertyChanged+=(s,e)=>{if(z.Updating||e.PropertyName!="Chosen")return;
 if(g.Targets.Count>0){current.Totals=null;foreach(var p in g.Targets){if(z.Chosen)current.Marked[p]=disk.Folders.TryGetValue(p,out var v)?v:g.Bytes;else current.Marked.Remove(p);}}
 else if(g.Ready.Count==0){MarkFiles(g,z.Chosen);}
 else if(g.Ready.Count>=pageSize)ChangeChecks(g.Ready,"本组建议",z.Chosen);
 else ToggleSuggested(current,g,z.Chosen);
 SyncGroup(z);CountSelected();};
 return z;}
 void MarkFiles(ReviewGroup g,bool on){
  ChangeChecks(g.Data,"本组",on);
 }
 void SetColumns(bool summary){
 if(table==null||table.Columns.Count!=6)return;
 string[] names=summary?new[]{"选",current.Focus==null||current.Focus.Level==0?"应用 / 项目":current.Focus.Children.Values.Any(x=>x.Children.Count>0)?"项目 / 位置":"文件类别","分类与数量","占用","选择范围","主要内容"}:new[]{"选","文件或目录","类别","大小","修改时间","说明"};
 if(!AiPage&&category=="目录占用")names=new[]{"选","文件夹","类型","占用","比例","统计范围"};
 if(AiPage&&(category=="项目占用"||category=="测试与迭代"))names=new[]{"选",category=="项目占用"?"工作子目录":"版本 / 测试包","所属项目","占用","最近修改","文件数 / 类型"};
 if(AiPage&&category=="测试环境")names=new[]{"选","项目","环境类型","占用","最近修改","状态与范围"};
 if(AiPage){
  if(areaButton!=null){
   areaButton.Visibility=current.Agent!=null&&category=="测试与迭代"?Visibility.Visible:Visibility.Collapsed;
   areaButton.Content=(current.Project==""?"所有项目":C.Limit(current.Project,14))+"  ▾";}
  foreach(var kv in aiTabs){bool active=category==kv.Key||category=="工作区文件"&&current.AreaView==kv.Key;
   var btn=kv.Value;MarkTab(btn,active);}
 }
 bool big=!AiPage&&category=="大文件";
 if(big)names=new[]{"选","文件名","所属软件","大小","用途","删除建议与影响"};
 var bind=big?new[]{"Software","Purpose","Verdict"}:new[]{"Kind","When","Note"};
 int fieldIndex=0;
 foreach(int col in new[]{2,4,5}){
  var c=table.Columns[col] as DataGridTextColumn;string key=bind[fieldIndex++];
  if(c==null||c.SortMemberPath==key)continue;
  c.Binding=new System.Windows.Data.Binding(key);c.SortMemberPath=key;
  c.ElementStyle=GuideStyle(key);
 }
 for(int i=0;i<names.Length;i++)table.Columns[i].Header=names[i];fitResults?.Invoke();
 if(!AiPage)foreach(var b in diskViews)MarkTab(b,(string)b.Content==(category=="完全重复"?"内容查重":category));
 if(catButton!=null)catButton.Content=(category=="应用归类"?"应用归类":category)+"  ▾";
 if(upButton!=null){upButton.Content=category=="工作区文件"?"‹  返回列表":category=="应用归类"&&current.Focus?.Level>1?"‹  返回上级":"‹  应用汇总";
 upButton.IsEnabled=disk!=null&&(AiPage?category=="工作区文件"||category=="应用归类"&&current.Focus?.Level>0:category!="应用归类"||current.Focus?.Level>0);upButton.Visibility=upButton.IsEnabled?Visibility.Visible:Visibility.Collapsed;}
 if(detailButton!=null){detailButton.Content=summary||category=="项目占用"||category=="测试与迭代"||category=="测试环境"?"展开明细":"项目详情";detailButton.Visibility=summary||category=="项目占用"||category=="测试与迭代"||category=="测试环境"?Visibility.Visible:Visibility.Collapsed;}
 }
 bool ReviewTable(string q){
 var g=current.Focus??current.Book?.Root;bool summary=category=="应用归类"&&(g==null||g.Level==0||g.Children.Count>0);
 SetColumns(summary);Metrics();
 if(!summary||g==null)return false;
 var search=new SearchQuery(q,false,current.Book);int version=queryVersion;
 Func<bool> cancelled=()=>System.Threading.Volatile.Read(ref queryVersion)!=version;
 IEnumerable<ReviewGroup> groups=g.Children.Values.Select(z=>search.Group(z,cancelled)).Where(z=>z!=null).OrderByDescending(x=>x.Ready.Count>0).ThenByDescending(x=>x.Ready.Sum(f=>f.S)).ThenByDescending(x=>x.Bytes);
 if(current.OrderBy!="")groups=SortedGroups(groups);
 BuildMatches(groups,ShowGroups);
 return true;}
 void ShowGroups(IList<ReviewGroup> items){
  bulkMatches=items;
  pageN=Math.Min(pageN,Math.Max(0,(items.Count-1)/pageSize));
  Display(items.Skip(pageN*pageSize).Take(pageSize).Select(x=>(Row)PreviewGroup(x)).ToList(),items.Count);
 }
 void Metrics(){
 if(stats==null)return;

 if(disk==null){stats.Text=AiPage?"扫描 Codex、Antigravity 的缓存与测试文件。其他位置的游戏请点「添加项目」。":"按应用合并缓存、旧安装包和疑似残留。指定文件夹时按子目录统计。";return;}
 if(AiPage){
 var a=current.Agent;string text;
 if(category=="测试环境")text=a.Environments.Count==0?"未找到可处理的安卓测试环境。可添加项目目录，或退出模拟器再扫描。":"仅手动清理    ·    超过 "+AI.Days(opt)+" 天未改仅供参考    ·    双击展开，按项目删除需确认";
 else if(category=="测试与迭代")text=a.Iterations.Count==0?"未找到测试包。可添加游戏目录或切换到可清理项。":a.Iterations.Count+" 组测试与迭代   ·   "+C.Fmt(a.Iterations.Values.Sum(x=>x.Size))+"   ·   双击展开，只处理列出的文件";
 else if(category=="项目占用")text="按工作目录归组，仅计算可清理内容。双击查看文件。";
 else if(category=="工作区文件")text=current.Focus.Name+"   ·   "+current.Focus.Data.Count+" 项";
 else text=category+"   ·   可处理 "+a.Book.Root.Data.Count.ToString("N0")+" 项   ·   "+C.Fmt(a.Book.Root.Bytes)+"   ·   建议 "+C.Fmt(a.Book.SuggestedBytes);
 stats.Text=text;stats.ToolTip=text+"\n"+disk.Scope;return;}
 if(category=="大文件"){
  stats.Text="按安装目录和文件类型判断    ·    选中查看完整影响    ·    可搜索软件、用途、删除建议";stats.ToolTip=stats.Text;return;}
 var g=current.Focus;string title=category=="应用归类"&&g!=null&&g.Level!=0?(g.Level>1?g.Parent.Name+"  ›  ":"")+g.Name:AiPage?"AI 工具":"当前结果";
 stats.Text=title+"    /    剩余 "+disk.Items.Count.ToString("N0")+" 项    ·    合计 "+C.Fmt(disk.Bytes)+"    ·    建议 "+C.Fmt(current.Book?.SuggestedBytes??0)+"    ·    跳过 "+disk.Issues.Count.ToString("N0");

 stats.ToolTip=stats.Text+"\n"+disk.Scope;}
 void CountSelected(){if(selectedInfo==null||page!=2&&page!=11||current.Loading)return;
 var totals=current.Totals??(current.Totals=new SelectionTotals(selected,current.PickBytes,current.Marked));
 int folders=totals.Folders,files=totals.Files;long bytes=totals.Bytes,folderBytes=totals.FolderBytes;
 int count=folders+files;
 if(bulkClear!=null)bulkClear.IsEnabled=count>0;
 selectedInfo.Visibility=count==0?Visibility.Collapsed:Visibility.Visible;selectedInfo.Foreground=B(count==0?"sub":"teal");selectedInfo.Text=count==0?"双击打开   ·   空格预览   ·   Delete 删除选中行   ·   Ctrl / Shift 多选":
 (folders>0?"已勾选 "+folders+" 个文件夹   "+C.Fmt(folderBytes)+"    ":"")+(files==0?"":"文件 "+files.ToString("N0")+" 项   "+C.Fmt(bytes))+(string.IsNullOrWhiteSpace(filter?.Text)?"    ·    跨页保留，已合并重叠路径":"    ·    含此前勾选。可在「更多操作」中只选本次结果");
 if(deleteMarked!=null){deleteMarked.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;deleteMarked.Content="删除勾选  "+count.ToString("N0");}
 if(AiPage&&aiDeleteLine!=null){aiDeleteLine.Content=category=="测试环境"?"删除所选环境":"删除所选";if(count>0&&category=="测试环境")deleteMarked.Content="删除勾选  "+count.ToString("N0")+" 文件";}
 if(AiPage&&aiDeleteLine!=null)aiDeleteLine.Visibility=count>0||category=="扫描报告"?Visibility.Collapsed:Visibility.Visible;
 if(markedList!=null)markedList.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
 if(unmark!=null)unmark.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;}
 void ShowFolderAction(){
 var r=Selected();if(r is ReviewRow group&&group.Branch.Targets.Count>0){DeleteTargets(group.Branch.Targets,true);return;}
 if(r.Kind=="空间占比")PlanFolder(r.Path);
 else if(r is FileRow file)PlanFolder(Path.GetDirectoryName(file.Path));
 else throw new Exception("请选择文件或目录。");}
 Button deleteMarked,unmark,markedList;
 void ResultArea(){
 displayedScan=current;
 scanControls=body.Children.OfType<DockPanel>().Cast<UIElement>().ToArray();
 stats=T("",12.5,"sub");stats.Margin=M(1,0,0,9);Top(stats);Metrics();
 selectedInfo=T("",12,"sub");selectedInfo.Margin=M(1,5,0,0);Bottom(selectedInfo);
 detailButton=Btn("展开明细",Details,3);
 var more=Btn("更多操作  ▾",()=>{},2);
 more.Click+=(s,e)=>{var acts=new Dictionary<string,Action>{{"移至回收站",()=>DoFiles("回收站")},{"迁移到其他磁盘",()=>DoFiles("迁移")},{"送入恢复区",()=>DoFiles("恢复区")},{"重选建议",()=>{if(current.Book==null)return;ClearPicked();ToggleSuggested(current,current.Book.Root,true);Query();}},{"导出未读与跳过清单",ExportIssues},{"定位选中文件",()=>C.Reveal(Selected().Path)},{"打开恢复区",()=>{histMode=1;Go(9);}}};
 if(category!="扫描报告"){
  acts["只选本页，替换旧勾选"]=()=>SelectRange(false,true,true);
  acts["只选本类筛选结果，替换旧勾选"]=()=>SelectRange(true,true,true);
 }
 if(!AiPage){acts["强制删除所选…"]=ForceSelected;
 if(selected.Count+current.Marked.Count>0)acts["强制删除勾选…"]=()=>DeleteCheckedCore(false,true);
 acts["查看归属与删除影响"]=Details;acts["相似图片"]=()=>ReviewMode("相似图片");acts["直接删除所选文件所在文件夹"]=ShowFolderAction;acts["按组保留一份，勾选本页重复副本"]=SelectDuplicates;
 acts["保护所在目录"]=()=>{var x=Selected() as FileRow;if(x==null)throw new Exception("请先展开并选择一个文件");string p=Path.GetDirectoryName(x.Path);opt.Exclusions+="|"+p;C.Save(opt);ResetDisk();Go(2);Status("已保护 "+p+"，请重新扫描。");};acts["打开系统存储清理"]=()=>C.Launch("ms-settings:storagesense");}
 if(!AiPage&&!C.Admin){
  if(selected.Count+current.Marked.Count>0)acts["以管理员权限删除勾选"]=()=>DeleteCheckedCore(true);
  acts["以管理员权限删除所选"]=()=>DeleteHighlightedCore(true);
 }
 Menu(more,acts);};
 deleteMarked=Btn("删除勾选",DeleteChecked,3);unmark=Btn("清空勾选",ClearPicked,2);
 deleteMarked.ToolTip="Ctrl+Delete 处理所有勾选，包含其他页和筛选前的勾选。Delete 仅处理高亮行。";
 Results(new[]{"文件或目录|Name|2.35","类别|Kind|1.42","大小|Value|1","修改时间|When|1.92","说明|Note|2.4"},true,
 detailButton,Btn("预览",PreviewSelected),Btn("打开",OpenSelected),aiDeleteLine=Btn("删除所选",DeleteHighlighted,4),deleteMarked,markedList=Btn("已勾选",()=>ReviewMode("已勾选"),2),unmark,more);
 requery=DiskPage;settingFilter=true;try{filter.Text=current.QueryText;}finally{settingFilter=false;}pageN=current.SavedPage;Query();RestorePosition();}
 void AISettings(){
 StopFilter();
 body.Children.Clear();filter=null;table=null;pick=null;
 Heading("AI 专清计划","使用本机时间。守护在后台检查计划，关机或睡眠错过后会在下次运行时补做。",Btn("返回专清",()=>Go(11)));
 var box=V();box.VerticalAlignment=VerticalAlignment.Top;
 var enabled=new CheckBox{Content="按计划自动清理已核实的过期缓存与交付副本",IsChecked=opt.AIEnabled,Margin=M(0,8,0,16)};
 var login=new CheckBox{Content="登录 Windows 时启动本版托盘",IsChecked=Resident.Login,Margin=M(24,8,0,16)};
 TextBox input(string s,int width=70)=>new TextBox{Text=s,Width=width,Height=34,Margin=M(9,0,12,0),FontFamily=mono};
 var every=input(opt.AIEvery.ToString());var age=input(opt.AIAge.ToString());var time=input(opt.AIClock,88);var first=input(AI.Next(opt,DateTime.Now).ToString("yyyy-MM-dd"),150);
 var folders=new TextBox{Text=(opt.AIFolders??"").Replace("|","\n"),MinHeight=62,MaxHeight=100,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,AcceptsReturn=true,Margin=M(0,8,0,12)};
 var dates=Wrap(T("每隔"),every,T("天      开始时间"),time,T("下次日期"),first,T("文件至少保留天数"),age);
 var tip=T("自动任务会永久清理符合规则的文件，独立于手动勾选。客户端运行中暂缓其缓存，计划时间后 24 小时内每 3 小时重试。",12,"sub");tip.TextWrapping=TextWrapping.Wrap;tip.Margin=M(0,14,0,10);
 var intro=T("可清理范围包含网页缓存、远端插件目录索引、旧编译缓存，以及已核实的冗余测试和发布副本。会话、记忆、工具依赖、虚拟磁盘与独有文件不会定时删除。",12,"sub");intro.TextWrapping=TextWrapping.Wrap;intro.Margin=M(0,0,0,16);
 var last=T("上次执行    "+C.Safe(()=>File.ReadAllText(C.Data("ai-result")),"尚无记录"),12,"sub");last.TextWrapping=TextWrapping.Wrap;last.Margin=M(0,16,0,0);
 void save(){
 if(!int.TryParse(every.Text,out int days)||days<1||days>365||!int.TryParse(age.Text,out int min)||min<1||min>3650)throw new Exception("间隔可设 1–365 天，保留期可设 1–3650 天");
 if(!DateTime.TryParseExact(first.Text.Trim()+" "+time.Text.Trim(),"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime d))throw new Exception("请按 yyyy-MM-dd 和 HH:mm 填写日期和时间");
 if(d<new DateTime(2000,1,1)||d.Year>9997)throw new Exception("请填写有效的计划日期");
 if(enabled.IsChecked==true&&d<=DateTime.Now){var now=DateTime.Now;d=d.AddDays(days*(1+Math.Floor((now-d).TotalDays/days)));}
 var extras=folders.Text.Split(new[]{'\n','\r',';','|'},StringSplitOptions.RemoveEmptyEntries).Select(x=>Files.Normalize(x.Trim())).Distinct().ToList();
 foreach(var p in extras)if(p.Length<=3||!Directory.Exists(p))throw new Exception("附加范围请指定存在的具体文件夹");
 if((login.IsChecked==true)!=Resident.Login)Resident.Login=login.IsChecked==true;
 var next=C.Parse<Options>(C.Js(opt));next.AIFolders=string.Join("|",extras);next.AIEnabled=enabled.IsChecked==true;next.AIEvery=days;next.AIAge=min;next.AIAnchor=d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);next.AIClock=d.ToString("HH:mm",CultureInfo.InvariantCulture);AI.Schedule(next,DateTime.Now,false);
 if(opt.AIFolders!=next.AIFolders||opt.AIAge!=next.AIAge)aiTab=new ScanTab();opt=next;Go(11);Status("已保存 AI 清理计划。"+(Resident.Running?"后台守护正在运行。":"请在偏好设置启用后台守护。"));}
 Label(every,"间隔天数");Label(age,"保留天数");Label(time,"开始时间");Label(first,"下次执行日期");
 TuneAIPlan(box,enabled,login,dates,tip,intro,folders,Wrap(Btn("保存计划",save,1),Btn("添加目录",()=>{var p=Folder();if(p!="")folders.AppendText((folders.Text.Length>0?"\n":"")+p);}),Btn("后台设置",()=>Go(10))),last);
 var pane=Scroll(box);body.Children.Add(pane);SaveDraft(pane,true,enabled,login,every,age,time,first,folders);}
 void AIView(){
 var nextDue=AI.Next(opt,DateTime.Now);var plan=opt.AIEnabled?"每 "+AI.Interval(opt)+" 天  "+opt.AIClock+"   ·   下次 "+nextDue.ToString("MM-dd HH:mm")+"   ·   保留 "+AI.Days(opt)+" 天":"自动计划已关闭";
 Heading("AI 专清",plan+(Resident.Running?"    /    守护运行中":"    /    守护未运行"),Btn("设置计划",AISettings),Btn("添加项目",AddAIProject,3),Btn("立即扫描",()=>AIIndex(false),1));
 if(disk==null){AIStart();return;}
 catButton=null;upButton=Btn("‹  应用汇总",ParentGroup);
 aiTabs.Clear();
 Button tab(string key,string title=null){return aiTabs[key]=Btn(title??key,()=>ReviewMode(key));}
 areaButton=Btn("所有项目  ▾",ProjectMenu,3);
 ScanStrip(upButton,tab("测试环境"),tab("测试与迭代"),areaButton,tab("项目占用"),tab("应用归类","可清理项"),tab("推荐项"),tab("扫描报告"),Btn("目录范围",ShowAIPlaces),Btn("清理建议项",()=>AIIndex(true),3));
 ResultArea();}
 void ChooseProject(string name){
  current.Project=name;ReviewMode("测试与迭代");}
 void ProjectMenu(){
  var options=new Dictionary<string,Action>{{"所有项目",()=>ChooseProject("")}};
  foreach(var g in current.Agent.Iterations.Values.GroupBy(x=>x.Kind).OrderByDescending(g=>g.Sum(x=>x.Size))){
   var name=g.Key;options[name+"    "+g.Count()+" 组    "+C.Fmt(g.Sum(x=>x.Size))]=()=>ChooseProject(name);}
  Menu(areaButton,options);}
 void AddAIProject(){
 var path=Folder("添加游戏或开发项目，扫描其中的测试与构建版本");if(path=="")return;
 path=Files.Normalize(path);if(path.Length<=3||!Directory.Exists(path))throw new Exception("请选择本地项目文件夹");
 Files.Guard(path);var next=C.Parse<Options>(C.Js(opt));
 next.AIFolders=string.Join("|",(opt.AIFolders??"").Split('|').Where(x=>x.Length>0).Concat(new[]{path}).Distinct(StringComparer.OrdinalIgnoreCase));
 C.Save(next);opt=next;AIIndex(false);}
 void SyncArea(AI.Area row){
  var group=row.FilesGroup;
  int count=selected.Count==0?0:group.Data.Count(f=>selected.ContainsKey(f));
  row.Note=count>0&&count<group.Data.Count?"已勾 "+count+" / "+group.Data.Count:row.OriginalNote;
  row.Notify("Note");row.Chosen=count==group.Data.Count;
 }
 AI.Area AreaRow(AI.Area original){
 var group=original.FilesGroup;
 var row=new AI.Area{Name=original.Name,Kind=original.Kind,Path=original.Path,TopFiles=true,
 Version=original.Version,Detail=original.Detail,FilesGroup=group,More=original.More,Size=original.Size,Value=original.Value,When=original.When,
 OriginalNote=original.Note,Allowed=true};
 SyncArea(row);
 row.PropertyChanged+=(s,e)=>{if(e.PropertyName=="Chosen"&&!current.Loading)MarkFiles(group,row.Chosen);};
 return row;
 }
 void AIIndex(bool quick){
 Run(w=>{var a=AI.Analyze(opt,w);return InitTab(a.Scan,a.Book,a);},tab=>{aiTab=tab;skipRemember=true;Go(11);Status("已识别 "+tab.Agent.Environments.Count+" 个测试环境项目，"+tab.Agent.Iterations.Count+" 组测试与迭代。不可操作项已隐藏，详情见扫描报告。");
 if(quick){if(tab.Book.Root.Ready.Count==0){Status("没有符合自动规则的过期文件。可检查“项目占用”与“测试与迭代”。");return;}ReviewMode("推荐项");ToggleSuggested(tab,tab.Book.Root,true);Query();DoFiles("永久删除");}},true);}
}
