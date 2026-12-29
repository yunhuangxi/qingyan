using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Text.RegularExpressions;
using System.Windows.Threading;
using System.Drawing;
using System.Windows.Media;
public partial class Shell{
 public string scope="";TextBox location;TextBlock stats,selectedInfo;
 Dictionary<Item,int> similar;
 string[] groups={"应用归类","全部文件","清理建议","完全重复","目录占用","扫描报告","相似图片","临时文件","浏览器缓存","应用缓存","开发缓存","日志与转储","旧安装包","疑似残留","长期未改","大文件","聊天缓存","回收站","系统更新","虚拟磁盘","模型文件","云端或链接","备份文件","系统缓存","空文件","隐藏文件","视频","音频","文档","已勾选"};
 void Disk(){
 Heading("深度清理","选中行可直接删除，勾选可跨页批量处理。双击查看内容。",Btn("指定文件夹删除",PickFolderForRemoval,2));
 if(scope=="")scope=opt.Roots!=""?opt.Roots:Path.GetPathRoot(Environment.SystemDirectory);
 var pathbar=new DockPanel{Margin=M(0,0,0,7)};
 location=new TextBox{Text=scope,Height=35,FontFamily=mono,Margin=M(0,0,9,5),ToolTip="例如 C:\\;D:\\资料   可手动输入多个本地路径"};
 location.TextChanged+=(s,e)=>scope=location.Text;
 Place(pathbar,Btn("开始扫描",Index,1),Dock.Right);
 Place(pathbar,Btn("选择目录",()=>{string p=Folder();if(p!="")location.Text=p;}),Dock.Right);
 Place(pathbar,Btn("本机全盘",()=>location.Text=string.Join(";",DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&d.IsReady).Select(x=>x.Name))),Dock.Right);
 pathbar.Children.Add(location);Top(pathbar);
 location.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Safe(Index);};
 Label(location,"扫描路径");
 if(disk==null){DiskStart();return;}
 var categories=catButton=Btn(category+"  ▾",()=>{},3);categories.MinWidth=114;
 void Switch(string g){EnterReview(g,null,g!="扫描报告"&&category!="扫描报告"&&g!="已勾选"&&category!="已勾选");}
 categories.Click+=(s,e)=>{
 var m=new ContextMenu{Background=B("card"),Foreground=B("ink"),MaxHeight=480,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,PlacementTarget=categories};
 foreach(string k in groups){var entry=new MenuItem{Header=k,Padding=M(14,5,14,5),Foreground=B("ink"),Background=B("card")};entry.Click+=(x,y)=>Switch(k);m.Items.Add(entry);}m.IsOpen=true;};
 upButton=Btn("‹  应用汇总",ParentGroup);ScanStrip(categories,upButton,Btn("内容查重",()=>{if(disk==null)throw new Exception("请先开始扫描");if(disk.DedupDone){Switch("完全重复");return;}
 Run(w=>{disk.Duplicates(w);return disk.Dup.Count;},n=>{
 foreach(var row in selected.Values.Where(x=>x.File.Group>0)){row.Kind=row.File.Type;row.Note="第 "+row.File.Group+" 组 · 已核验内容相同";}
 Switch("完全重复");Metrics();Status($"已比对 {disk.Compared:N0} 个文件，{n:N0} 组内容相同。理论冗余 {C.Fmt(disk.Reclaim)}，详见扫描报告。");},true);}),
 Btn("大文件",()=>Switch("大文件")),Btn("目录占用",()=>Switch("目录占用")),Btn("全部文件",()=>Switch("全部文件")),Btn("扫描报告",()=>Switch("扫描报告"),2));
 ResultArea();
 }
 void Menu(Button owner,Dictionary<string,Action> choices){
 var m=new ContextMenu{PlacementTarget=owner,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,Background=B("card"),Foreground=B("ink")};
 foreach(var kv in choices){var v=new MenuItem{Header=kv.Key,Foreground=B("ink"),Background=B("card"),Padding=M(12,6,12,6)};v.Click+=(s,e)=>Safe(kv.Value);m.Items.Add(v);}m.IsOpen=true;}
 void ExportIssues(){
 if(disk==null)throw new Exception("请先开始扫描");var save=new Microsoft.Win32.SaveFileDialog{Filter="文本|*.txt",FileName="清晏扫描报告-"+C.Day+".txt"};
 if(save.ShowDialog()!=true)return;
 File.WriteAllLines(save.FileName,new[]{stats.Text,"未能进入的目录，其内部数量未知。下表按当前扫描阶段记录。","类别\t原因\t路径"}.Concat(disk.Issues.Select(x=>x.Kind+"\t"+x.Name+"\t"+x.Path)),System.Text.Encoding.UTF8);Status("已保存扫描报告，包含本机路径。");}
 void SelectDuplicates(){
 if(disk==null||!disk.DedupDone||category!="完全重复")throw new Exception("需先完成内容查重并打开完全重复列表");
 foreach(var z in table.Items.OfType<FileRow>()){
 if(!z.Allowed||z.File.Group==0||Files.Personal(z.File)||Files.Protect(z.File,opt)!=""||z.File.Guide?.Preserve==true)continue;var group=disk.Dup[z.File.Group];var keep=group.FirstOrDefault(f=>Files.Protect(f,opt)!="")??group.OrderByDescending(f=>f.Stamp).First();
 if(z.File!=keep&&!selected.ContainsKey(keep))z.Chosen=true;
 }CountSelected();Status("个人资料、项目和重要程序文件不批量勾选。每组优先保留受保护或较新的文件。");}
 void Index(){
 var paths=scope.Split(new[]{';','|'},StringSplitOptions.RemoveEmptyEntries);
 Run(w=>{var data=new Files(opt);data.Scan(paths,w);return InitTab(data,ReviewBook.Build(data,opt,w));},s=>{normalTab=s;similar=null;skipRemember=true;Go(2);
 Status($"已按应用汇总   ·   {s.Book.Root.Ready.Count:N0} 项符合建议，潜在空间 {C.Fmt(s.Book.SuggestedBytes)}   ·   {disk.Issues.Count} 条覆盖提示",s.Book.SuggestedBytes>=opt.Threshold*1048576L);},true);}
 public void DiskPage(){
 StopFilter();bulkMatches=null;bulkQuery=filter.Text.Trim();
 if(disk==null){SetColumns(true);Display(new List<Row>(),0);return;}string q=bulkQuery;if(ReviewTable(q))return;
 var search=new SearchQuery(q,category=="大文件",current.Book);
 if(category=="项目占用"||category=="测试与迭代"||category=="测试环境"){
 var map=category=="测试环境"?current.Agent.Environments:category=="项目占用"?current.Agent.Areas:current.Agent.Iterations;
 string project=category=="测试与迭代"?current.Project:"";
 int version=queryVersion;
 Func<bool> cancelled=()=>System.Threading.Volatile.Read(ref queryVersion)!=version;
 var groups=map.Values.Where(x=>project==""||project==x.Kind)
 .Select(x=>search.Area(x,cancelled)).Where(x=>x!=null);
 var ordered=category!="测试与迭代"?groups.OrderByDescending(x=>x.Size):groups.OrderBy(x=>x.Kind).ThenByDescending(x=>x.Stale).ThenBy(x=>x.Name);
 BuildMatches(SortedRows(ordered).Cast<AI.Area>(),ShowAreas);return;}
 if(category=="目录占用"||category=="已勾选"&&current.Marked.Count>0){
  var tab=current;
  var dirs=category=="目录占用"?disk.Folders:tab.Marked;
  var folders=dirs.Select(x=>(Row)FolderCheck(tab,x.Key,x.Value)).Where(search.RowMatch);
  var matches=category=="目录占用"
   ?SortedRows(folders.OrderByDescending(x=>x.Size)).Cast<object>()
   :folders.Cast<object>().Concat(tab.Pick.Keys.Where(search.File).Cast<object>());
  BuildMatches(matches,ShowMixedPage);return;}
 if(category=="扫描报告"){
 var a=new List<Row>{new Row(disk.Dirs==0?"所选范围均不可用":disk.Issues.Count>0?"含未覆盖项目":"枚举完成","目录遍历",C.Fmt(disk.Bytes),disk.Dirs.ToString("N0")+" 个目录",disk.Scope,"逻辑大小含可见的硬链接路径，未计入云占位与链接。拒绝访问目录的内部文件数未知。"),
 new Row("隐藏文件","含系统属性",disk.Hidden.ToString("N0"),"计入文件清单"),
 new Row("查重核验","哈希读取",C.Fmt(disk.ReadBytes),disk.Compared+" 个文件","",disk.DedupDone?"只比较相同大小的非空候选，重复项再逐字节核验。":"尚未完成。请选择内容查重。"),
 new Row("硬链接路径","共享实体",disk.Hardlinks.ToString("N0"),"不会作为可删除的副本"),
 new Row("占位或链接","仅元数据",disk.Placeholders.ToString("N0"),"请在云盘中核对"),
 new Row("零字节文件","单独列出",disk.Zero.ToString("N0"),"不通过空文件推断冗余"),
 new Row("理论重复空间","保留一份",C.Fmt(disk.Reclaim),"实际释放取决于勾选和存储方式")};
 if(AiPage){
 var agent=current.Agent;
 var manual=disk.Items.Where(x=>x.Policy==2).ToList();
 var protectedFiles=disk.Items.Where(x=>x.Policy==3&&x.Tool==null).ToList();
 var duplicate=agent.Book.Root.Ready.Where(x=>x.KeepPath!=null).ToList();
 a=new List<Row>{a[0],
 new Row("建议清理","已核对",C.Fmt(agent.Book.SuggestedBytes),agent.Book.Root.Ready.Count.ToString("N0")+" 项 · 按文件大小合计","", "不含被占用、受保护和未核实的项目。执行前再次核对路径、身份、大小与时间。"),
 new Row("其中交付副本","逐字节核对",C.Fmt(duplicate.Sum(x=>x.S)),duplicate.Count.ToString("N0")+" 项 · 包含在建议中","", "工作目录中的这部分文件与同项目 outputs 中的交付文件内容相同。"),
 new Row("运行中暂缓","客户端缓存",C.Fmt(agent.PendingBytes),agent.Pending.ToString("N0")+" 项 · 退出工具后可重扫"),
 new Row("手动复核","未预选",C.Fmt(manual.Sum(x=>x.S)),manual.Count.ToString("N0")+" 项 · 需要自行判断"),
 new Row("受保护与保留","不清理",C.Fmt(protectedFiles.Where(x=>!x.Cloud).Sum(x=>x.S)),protectedFiles.Count.ToString("N0")+" 项 · 不计算占位文件大小"),
 new Row("跳过与异常","见下方清单",disk.Issues.Count.ToString("N0"),"未覆盖目录的内部文件量未知"),a[1],a[4]};
 }
 ShowPage(a.Concat(disk.Issues).Where(search.RowMatch));return;}
 IEnumerable<Item> files=disk.Items;
 if(disk.Items.Count>20000&&(category!="全部文件"||q!=""||current.OrderBy!=""))files=SearchInput(disk.Items,queryVersion);
 switch(category){
 case "工作区文件":case "应用归类":files=current.Focus.Data;break;
 case "推荐项":files=current.Book.Root.Ready;break;
 case "清理建议":files=files.Where(x=>x.Cat>=1&&x.Cat<=7||x.Group>0||x.Cat==16||x.Cat==17);break;
 case "完全重复":files=disk.Dup.OrderBy(x=>x.Key).SelectMany(x=>x.Value);break;
 case "大文件":long limit=Math.Max(1L,opt.MB)*1048576L;files=files.Where(x=>x.S>=limit);break;
 case "长期未改":long t=DateTime.UtcNow.AddDays(-opt.Days).ToFileTimeUtc();files=files.Where(x=>x.Stamp<t);break;
 case "空文件":files=files.Where(x=>x.S==0);break;case "隐藏文件":files=files.Where(x=>(x.Attr&2)!=0);break;
 case "相似图片":files=similar==null?Enumerable.Empty<Item>():similar.OrderBy(x=>x.Value).Select(x=>x.Key);break;
 case "已勾选":files=selected.Keys.ToArray();break;
 case "视频":case "音频":case "文档":
 var types=new HashSet<string>((category=="视频"?".mp4|.mkv|.avi|.webm|.mov|.flv|.wmv|.m4v":category=="音频"?".mp3|.flac|.ogg|.wav|.wma|.m4a|.aac":".doc|.docx|.txt|.pdf|.xls|.xlsx|.ppt|.pptx|.wps|.md").Split('|'),StringComparer.OrdinalIgnoreCase);
 files=files.Where(x=>{int i=x.P.LastIndexOf('.');return i>=0&&types.Contains(x.P.Substring(i));});break;
 case "全部文件":break;default:var selectedType=category;files=files.Where(x=>Files.Types[x.Cat]==selectedType);break;}
 if(q!="")files=files.Where(search.File);
 if(current.OrderBy!="")files=SortedItems(files);
 BuildMatches(files,ShowFilePage);}
 void DoFiles(string mode,List<FileRow> specific=null){
 if(current.Marked.Count>0)throw new Exception("整目录勾选请使用“删除勾选”。文件专用操作前请取消目录选择。");
 var rows=specific??selected.Values.ToList();if(rows.Count==0)throw new Exception("请先勾选可操作文件。灰色方框表示已保护。");
 string dest=mode=="迁移"?Folder("选择接收文件的本地目录，重名时跳过"):"";if(mode=="迁移"&&dest=="")return;
 string note=mode=="恢复区"?"副本写入当前用户的恢复区，经校验后移除原件。清空前仍占用空间。":mode=="迁移"?"校验副本后移除原件，应用可能失去原路径。目标 "+dest:mode=="回收站"?"由 Windows 处理。超出回收站容量时，请取消系统的永久删除请求。":"无法通过清晏撤销，个人资料可能永久丢失！";
 var list=string.Join("\n",rows.Select(z=>z.Kind+"    "+z.Path).Take(100));
 if(rows.Count>100)list="共 "+rows.Count.ToString("N0")+" 项，下面预览前 100 项。点取消后可在“已勾选”查看全部。\n\n"+
 string.Join("\n",rows.GroupBy(x=>x.Kind).Select(g=>g.Key+"   "+g.Count().ToString("N0")+" 项   "+C.Fmt(g.Sum(x=>x.Size))))+"\n\n"+list;
 if(AiPage){
 var chosen=new HashSet<Item>(rows.Select(x=>x.File));
 var environments=current.Agent.Environments.Values.Where(g=>g.FilesGroup.Data.Any(chosen.Contains)).ToList();
 if(environments.Count>0){
 note+="\n\n仅删除清单中的测试环境文件。不会删除项目根目录。\n"+string.Join("\n\n",environments.Select(g=>g.Name+"    "+C.Fmt(g.FilesGroup.Data.Where(chosen.Contains).Sum(x=>x.S))+"\n"+g.Path+"\n"+g.Detail+(g.FilesGroup.Data.All(chosen.Contains)?"":"\n只选了部分文件，环境可能无法启动。")));
 }
 var versions=current.Agent.Iterations.Values.Where(g=>g.FilesGroup.Data.Any(chosen.Contains)).ToList();
 if(versions.Count>0)note+="\n仅处理列出的文件，未列出的内容及目录会保留。\n\n"+string.Join("\n",versions.Select(g=>g.Kind+"  /  "+g.Name+"    "+C.Fmt(g.FilesGroup.Data.Where(chosen.Contains).Sum(f=>f.S))));
 }
 if(!Dialog(mode+"  ·  "+rows.Count+" 项  /  "+C.Fmt(rows.Sum(x=>x.Size)),note+"\n\n"+list,mode=="永久删除"?"确认永久删除":"继续"))return;
 var done=new RemovedSet();
 Run(w=>{
  var env=rows.Where(r=>r.File.EnvironmentKey!=null).ToList();
  if(env.Count>0){
   if(AI.EmulatorOpen())throw new IOException("请先退出安卓模拟器，再处理测试环境。");
   var prefs=C.Opt;
   foreach(var z in env){
    w.Check();Files.Guard(z.Path);
    if(Files.Protect(z.File,prefs)!="")throw new IOException("环境保护范围已改变，请重新扫描。");
    using(Files.Open(z.File,out var id,true,true))if(z.File.EnvId!=id)throw new IOException("测试环境已变化，请重新扫描。");
   }
  }
  var result=Vault.Batch(rows,mode,dest,disk,w,null,p=>done.Exact.Add(p));
  if(mode=="永久删除"&&env.Count>0&&!w.Stop){
   try{AI.PruneEmptyDeviceFolders(env.Where(r=>done.Exact.Contains(r.Path)),w);}
   catch(Exception e){result+=" · 部分空目录已保留，"+C.Human(e);}
  }
  return result;
 },result=>Reconcile(done,result),true);}
 void Pictures(){
 if(disk==null)throw new Exception("请先开始扫描");
 Run(w=>{var buckets=new Dictionary<ulong,List<Item>>();int ix=0;foreach(var f in disk.Items){
 if(!"|.png|.jpg|.jpeg|.bmp|".Contains("|"+Files.Ext(f.P)+"|")||f.S>67108864||f.Cloud)continue;w.Check();w.Info="本地图片指纹  "+(++ix);
 try{using(var fs=Files.Open(f,out _))using(var im=System.Drawing.Image.FromStream(fs,false,false)){
 if((long)im.Width*im.Height>50000000)continue;
 using(var b=new Bitmap(im,9,8)){ulong hash=0;for(int y=0;y<8;y++)for(int x=0;x<8;x++)hash=(hash<<1)|(b.GetPixel(x,y).GetBrightness()>b.GetPixel(x+1,y).GetBrightness()?1u:0u);
 if(!buckets.ContainsKey(hash))buckets[hash]=new List<Item>();buckets[hash].Add(f);}}}catch(Exception e){disk.Issue(f.P,e.Message,"图片未读");}}
 var res=new Dictionary<Item,int>();int n=0;foreach(var kv in buckets.Values.Where(x=>x.Count>1)){n++;foreach(var f in kv)res[f]=n;}return res;
 },result=>{similar=result;category="相似图片";Go(2);Status("按明暗差异指纹分组，可能误匹配。仅检查不超过 64 MB、5000 万像素的 JPEG、PNG 和 BMP。");},true);}
}
