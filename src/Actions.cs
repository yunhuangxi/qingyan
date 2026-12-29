using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Threading;

public partial class Shell{
 public class MarkedFolder:Row {}
 public class RemovedSet{
  public readonly HashSet<string> Exact=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  public readonly HashSet<string> Trees=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  public bool Contains(string path){
   if(string.IsNullOrEmpty(path))return false;
   if(Exact.Contains(path)||Trees.Contains(path))return true;
   if(Trees.Count==0)return false;
   for(int d=path.LastIndexOf('\\');d>2;d=path.LastIndexOf('\\',d-1))if(Trees.Contains(path.Substring(0,d)))return true;
   return false;
  }
 }
 public static void RemoveFromTab(ScanTab t,RemovedSet gone){
  t.Totals=null;
  var d=t.Index;if(d==null)return;
  var lost=new HashSet<Item>(d.Items.Where(x=>gone.Contains(x.P)));
  foreach(var p in t.Marked.Keys.Where(gone.Contains).ToList())t.Marked.Remove(p);
  if(lost.Count==0)return;
  foreach(var x in lost){
   t.Pick.Remove(x);
   if(x.Cloud)d.Placeholders--;else d.Bytes-=x.S;
   if((x.Attr&2)!=0)d.Hidden--;if(x.S==0)d.Zero--;
   if(!x.Cloud&&d.Folders.Count>0)foreach(var r in d.Roots)if(C.Under(x.P,r)){
    int j=x.P.IndexOf('\\',r.TrimEnd('\\').Length+1);string sub=j<0?r:x.P.Substring(0,j);
    if(d.Folders.ContainsKey(sub))d.Folders[sub]=Math.Max(0,d.Folders[sub]-x.S);break;}
  }
  foreach(var k in d.Folders.Keys.Where(gone.Contains).ToList())d.Folders.Remove(k);
  d.Items.RemoveAll(x=>lost.Contains(x));
  foreach(var p in t.Marked.Keys.ToArray()){
   if(d.Folders.TryGetValue(p,out var bytes))t.Marked[p]=bytes;
   else t.Marked[p]=d.Items.Where(x=>!x.Cloud&&C.Under(x.P,p)).Sum(x=>x.S);
  }
  foreach(var id in d.Dup.Keys.ToArray()){
   var set=d.Dup[id];set.RemoveAll(x=>lost.Contains(x));
   if(set.Count<2){foreach(var x in set)x.Group=0;d.Hashes.Remove(id);d.Dup.Remove(id);}
  }
  d.Reclaim=d.Dup.Values.Sum(g=>(g.Count-1)*g[0].S);
  void prune(ReviewGroup g){
   g.Data.RemoveAll(x=>lost.Contains(x));g.Ready.RemoveAll(x=>lost.Contains(x));
   g.Targets.RemoveWhere(p=>gone.Contains(p));g.Bytes=g.Data.Where(f=>!f.Cloud).Sum(f=>f.S);
   foreach(var key in g.Children.Keys.ToList()){var c=g.Children[key];prune(c);if(c.Data.Count==0)g.Children.Remove(key);}
  }
  if(t.Book!=null){
   prune(t.Book.Root);t.Book.SuggestedBytes=t.Book.Root.Ready.Sum(x=>x.S);
   while(t.Focus!=null&&t.Focus!=t.Book.Root&&t.Focus.Data.Count==0){
    if(t.View=="工作区文件")t.View=t.AreaView;
    t.Focus=t.Focus.Parent??t.Book.Root;
   }
  }
  if(t.Agent!=null){
   foreach(var collection in new[]{t.Agent.Areas,t.Agent.Iterations,t.Agent.Environments})foreach(var k in collection.Keys.ToList()){var area=collection[k];prune(area.FilesGroup);if(area.FilesGroup.Data.Count==0)collection.Remove(k);
    else area.Stamp=area.FilesGroup.Data.Max(x=>x.Stamp);}
   t.Agent.FinalizeAreas();if(t.View=="工作区文件"&&t.Focus?.Data.Count==0){t.Focus=t.Book.Root;t.View=t.AreaView;}
   foreach(var f in lost)if(f.Tool!=null&&f.Policy==3){t.Agent.Pending=Math.Max(t.Agent.Pending-1,0);t.Agent.PendingBytes=Math.Max(0,t.Agent.PendingBytes-f.S);}
  }
  t.PickBytes=t.Pick.Keys.Sum(x=>x.S);
 }
 void Reconcile(RemovedSet gone,string msg){
  if(gone.Exact.Count+gone.Trees.Count>0){
   RemoveFromTab(normalTab,gone);RemoveFromTab(aiTab,gone);
   if(similar!=null)foreach(var x in similar.Keys.Where(x=>gone.Contains(x.P)).ToList())similar.Remove(x);
   if(page==2||page==11){var old=FindBelow<ScrollViewer>(table)?.VerticalOffset??0;int index=table.SelectedIndex;
    Query();CountSelected();RestorePosition(old,index);}
   else if(page==12)ReadDirectory(browserDir,false,true);
   else if(page==5&&source!=null){source.RemoveAll(x=>gone.Contains(x.Path));Query();}
  }
  Status(msg);
 }
 static TView FindBelow<TView>(DependencyObject root) where TView:DependencyObject{
  if(root==null)return null;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);if(child is TView match)return match;
   var found=FindBelow<TView>(child);if(found!=null)return found;}return null;}
 static bool IsFileRow(Row r)=>r is FileRow||r is BrowserRow br&&!br.Folder;
 static string[] TargetsFor(Row r){
  if(r==null)return new string[0];
  if(r is ReviewRow group){
   if(group.Branch.Targets.Count!=0)return group.Branch.Targets.ToArray();
   return group.Branch.Data.Select(x=>x.P).ToArray();
  }
  if(r is AI.Area ar&&ar.TopFiles)return ar.FilesGroup.Data.Select(x=>x.P).ToArray();
  if(r is AI.Area||r is MarkedFolder||r is FileRow||r is BrowserRow||r.Kind=="空间占比")return new[]{r.Path};
  return new string[0];
 }
 IEnumerable<Row> Highlighted(){
  var rows=table?.SelectedItems.OfType<Row>().ToList();if(rows!=null&&rows.Count>0)return rows;
  return new[]{Selected()};
 }
 void DeleteHighlighted()=>DeleteHighlightedCore(false);
 void ForceSelected()=>DeleteHighlightedCore(false,true);
 void DeleteHighlightedCore(bool elevated,bool resolveBusy=false){
  var rows=Highlighted().ToList();
  if(AiPage){
   var files=new HashSet<Item>();
   foreach(var r in rows){
    if(r is AI.Area area)files.UnionWith(area.FilesGroup.Data);
    else if(r is ReviewRow group)files.UnionWith(group.Branch.Data);
    else if(r is FileRow single)files.Add(single.File);
    else throw new Exception("请先选择可处理的文件或版本。");
   }
   var selectedFiles=files.Where(x=>x.Policy==1||x.Policy==2).Select(x=>Make(current,x)).Where(x=>x.Allowed).ToList();
   DoFiles("永久删除",selectedFiles);return;
  }
  if(rows.Any(z=>z.Kind=="空间占比"&&disk.Roots.Any(p=>C.Eq(p,z.Path))))throw new Exception("直属文件统计不代表整个根目录，请用文件管理选择。");
  var paths=rows.SelectMany(TargetsFor).ToList();if(paths.Count==0)throw new Exception("请先选中要删除的文件或目录。");
  var originals=rows.OfType<FileRow>().ToList();
  foreach(var group in rows.OfType<ReviewRow>().Where(r=>r.Branch.Targets.Count==0))
   foreach(var f in group.Branch.Data)
    originals.Add(current.Pick.TryGetValue(f,out var saved)?saved:new FileRow(f,f.EnvId??f.Suggested));
  foreach(var f in rows.OfType<BrowserRow>().Where(x=>!x.Folder))
   originals.Add(new FileRow(new Item{P=f.Path,S=f.Size,Stamp=f.Stamp,Attr=f.Attr},(string)null));
  DeleteTargets(paths,false,originals,asAdmin:elevated,resolveBusy:resolveBusy);
 }
 void DeleteChecked()=>DeleteCheckedCore(false);
 void DeleteCheckedCore(bool elevated,bool resolveBusy=false){
  var list=selected.Values.ToList();var marked=current.Marked.Keys.ToList();
  if(list.Count+marked.Count==0){DeleteHighlightedCore(elevated,resolveBusy);return;}
  if(AiPage&&marked.Count==0){DoFiles("永久删除");return;}
  DeleteTargets(marked.Concat(list.Select(x=>x.Path)),false,list,asAdmin:elevated,resolveBusy:resolveBusy);
 }
 class DeleteBatch{
  public List<Files.Removal> Plans=new List<Files.Removal>();
  public List<string> Failed=new List<string>();public RemovedSet Done=new RemovedSet();public long Bytes;
  public bool Denied;
  public string RemotePath,RemoteBlocked;
  public BusyReview Locks;
  public string Impacts="";
  public int LastCopies;
  public string Caption=>Plans.Count==1?Plans[0].Amount:Plans.Sum(x=>x.Bytes)>0?C.Fmt(Plans.Sum(x=>x.Bytes)):"仅空文件或空目录";
  public string Result(bool stopped){
   long files=Plans.Sum(x=>(long)x.RemovedFiles),dirs=Plans.Sum(x=>(long)x.RemovedDirectories),skips=Plans.Sum(x=>(long)x.Skipped);
   string status=stopped?"已停止":files+dirs==0?"未删除任何内容":skips+Failed.Count>0?"部分删除":"删除完成";
   if(files>0)status+="    ·    "+files.ToString("N0")+" 个文件";
   if(dirs>0)status+="    ·    "+dirs.ToString("N0")+" 个文件夹";
   if(Bytes>0)status+="    ·    已删文件 "+C.Fmt(Bytes);
   else if(files+dirs>0)status+=files==0?"    ·    仅空目录":"    ·    仅空文件";
   if(skips>0)status+="    ·    跳过 "+skips+" 项";
   if(Failed.Count>0)status+="    ·    未完成 "+Failed.Count+" 项";
   return status;
  }
  public const int ReviewSize=90;
  public string Details(int start)=>string.Join("\n",Plans.GetRange(start,Math.Min(ReviewSize,Plans.Count-start)).Select(z=>
    (!z.CanRemove?"[保留]  ":z.Root.Dir?(z.Skipped>0?"[部分内容]  ":"[整个文件夹]  "):"[文件]  ")+z.Target+"    "+z.Amount));
  public string Summary(){
   int count=Plans.Count(z=>z.Root.Dir&&z.CanRemove),files=Plans.Count(z=>!z.Root.Dir&&z.CanRemove);
   int skip=Plans.Sum(z=>z.Skipped);string warning=skip==0?"":"\n将保留 "+skip+" 个无法处理的子项及其上级目录。只删除其余可用内容。\n"+string.Join("\n",Plans.SelectMany(z=>z.Reasons).Take(3))+"\n";
   return (count==0?"将永久删除所选文件。":"将永久删除 "+count+" 个文件夹内的可删除内容"+(files==0?"":"和 "+files+" 个单独文件")+"。")+"\n共 "+Plans.Sum(z=>(long)z.FileCount).ToString("N0")+" 个文件，"+Caption+"。\n"+
    (count>0?"包括目录内未显示、隐藏和只读的内容。可能清除个人资料或使应用无法启动。\n":"")+
    (LastCopies>0?"注意，选择范围覆盖了 "+LastCopies+" 组重复文件的全部已知副本。\n":"")+warning+"不会进入回收站或恢复区。"+Impacts+(Failed.Count>0?"另有 "+Failed.Count+" 项无法处理，将跳过。":"");
  }
  public string Prompt()=>Summary()+"\n\n"+Details(0)+(Plans.Count>ReviewSize?"\n… 共 "+Plans.Count.ToString("N0")+" 个目标":"");
 }
 static IEnumerable<string> CollapsePaths(IEnumerable<string> paths){
  var set=new HashSet<string>(paths.Select(Files.Normalize),StringComparer.OrdinalIgnoreCase);
  foreach(string p in set){
   bool nested=false;for(int i=p.LastIndexOf('\\');i>2;i=p.LastIndexOf('\\',i-1))if(set.Contains(p.Substring(0,i))){nested=true;break;}
   if(!nested)yield return p;
  }
 }
 sealed class FolderOwner{
  public Row App;public AppFolder Measured;
 }
 sealed class DeleteRequest{
  public Dictionary<string,FolderOwner> Products;
  public ServiceRequest Service;
  public string[] Paths;
  public bool Folders,ResolveBusy;
  public Row Software;
  public AppFolder Measured;
  public int LastCopies;
  public string ExtraExclusions;
  public Dictionary<string,FileRow> Snapshots=new Dictionary<string,FileRow>(StringComparer.OrdinalIgnoreCase);
  public Dictionary<string,string> RootIds=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  public Options Preferences(){
   var o=C.Opt;
   if(C.SettingsWarning)throw new InvalidOperationException("清晏配置无法读取，请在偏好设置中核对保护目录后保存。");
   if(!string.IsNullOrEmpty(ExtraExclusions))o.Exclusions=(o.Exclusions??"")+"|"+ExtraExclusions;
   return o;
  }
 }
 static DeleteBatch PrepareDelete(DeleteRequest request,Work w,Files index=null){
   var paths=request.Paths;var snapshots=request.Snapshots;var onlyFolders=request.Folders;
   var inventory=request.Products!=null?Programs.Inventory(false):null;
   var batch=new DeleteBatch();var prefs=request.Preferences();int i=0;
   foreach(string p in request.Products==null?CollapsePaths(paths):paths){
    w.Check();w.Info="核对删除范围    "+(++i)+" / "+paths.Length;
    try{
     var link=request.Products?[p];var software=link?.App??request.Software;var measured=link?.Measured??request.Measured;
     if(software!=null)Programs.VerifyAppPath(software,p,measured,inventory);
     var plan=Files.PreviewRemoval(p,prefs,w,!onlyFolders,true,request.ResolveBusy);
     if(measured!=null&&measured.DirectoryId!=plan.Root.Id)throw new IOException("目录在扫描后已替换，请刷新关联目录。");
     if(snapshots.TryGetValue(p,out var row)&&(plan.Root.Dir||row.File.Stamp!=plan.Root.Time||row.Size!=plan.Bytes||row.Identity!=null&&row.Identity!=plan.Root.Id))throw new Exception("扫描后文件已更改");
     if(request.RootIds.TryGetValue(p,out var previous)&&plan.Root.Id!=previous)throw new IOException("授权前后目标发生变化，请重新选择。");
     batch.Denied|=plan.Denied;batch.Plans.Add(plan);
    }catch(OperationCanceledException){throw;}catch(Exception e){batch.Denied|=Access.Denied(e);batch.Failed.Add(p+"\n"+Access.Describe(e));}
   }
   var impacts=batch.Plans.Where(z=>!z.Root.Dir).Select(z=>{
    if(snapshots.TryGetValue(z.Target,out var file)&&file.File.Guide!=null)return file.File.Guide.Summary;
    return FileGuide.Describe(new Item{P=z.Target,S=z.Bytes,Attr=z.Root.Attr}).Summary;
   }).Distinct().Take(6).ToArray();
   if(impacts.Length>0)batch.Impacts="\n\n"+string.Join("\n",impacts)+"\n";
   batch.LastCopies=request.LastCopies;
   if(index!=null&&index.DedupDone&&index.Dup.Count>0){
    var scope=new RemovedSet();
    foreach(var plan in batch.Plans.Where(x=>x.CanRemove))
     (plan.Root.Dir?scope.Trees:scope.Exact).Add(plan.Target);
    batch.LastCopies=index.Dup.Values.Count(group=>group.Count>1&&group.All(x=>scope.Contains(x.P)));
   }
   if(request.ResolveBusy)batch.Locks=BusyReview.Prepare(batch.Plans,prefs,w);
   return batch;
 }
 static string CommitDelete(DeleteRequest request,DeleteBatch batch,Work w){
    var inventory=request.Products!=null?Programs.Inventory(false):null;
    var prefs=request.Preferences();
    foreach(var z in batch.Plans){
     if(w.Stop)break;
     try{
      var link=request.Products?[z.Target];var software=link?.App??request.Software;var measured=link?.Measured??request.Measured;
      if(software!=null)Programs.VerifyAppPath(software,z.Target,measured,inventory);
      var state=Files.DeleteReviewed(z,prefs,w,p=>batch.Done.Exact.Add(p));
      batch.Denied|=z.Denied;batch.Bytes+=z.RemovedBytes;
      if(batch.Done.Exact.Contains(z.Target)){if(z.Root.Dir)batch.Done.Trees.Add(z.Target);}
      else if(z.Skipped==0||state.Contains("停止"))batch.Failed.Add(z.Target+"\n"+state);
     }catch(OperationCanceledException){break;}catch(Exception e){batch.Denied|=Access.Denied(e);batch.Failed.Add(z.Target+"\n"+Access.Describe(e));}
    }
    return batch.Result(w.Stop);
 }
 void DeleteTargets(IEnumerable<string> targets,bool onlyFolders=false,List<FileRow> originals=null,Row software=null,AppFolder measured=null,bool asAdmin=false,
  Dictionary<string,FolderOwner> products=null,Action<DeleteBatch,string> completed=null,string skipped="",bool resolveBusy=false){
  var request=new DeleteRequest{ResolveBusy=resolveBusy&&!asAdmin&&products==null&&software==null,Paths=targets.ToArray(),Folders=onlyFolders,Software=software,Measured=measured,Products=products};
  if(request.Paths.Length==0)throw new Exception("没有选择删除对象");
  foreach(var original in originals??Enumerable.Empty<FileRow>())request.Snapshots[original.Path]=original;
  void finish(DeleteBatch batch,string msg){
    Reconcile(batch.Done,msg);
    if(completed!=null){completed(batch,msg);return;}
    if(software!=null){finishSoftwareDelete?.Invoke(software,batch,msg);return;}
    if(batch.Failed.Count>0||batch.Denied||!batch.Plans.Any(z=>z.CanRemove)&&batch.RemotePath==null)
     Message("未完成的项目",msg+"\n\n"+string.Join("\n\n",batch.Failed.Concat(batch.Plans.SelectMany(z=>z.Reasons)).Take(12)));
  }
  Run(w=>PrepareDelete(request,w,normalTab.Index),batch=>{
   if(!C.Admin&&!request.ResolveBusy&&(asAdmin||batch.Denied)){
    bool ready=batch.Plans.Any(z=>z.CanRemove);
    var decision=asAdmin||products!=null?1:RetryChoice(batch,ready);
    if(decision==1){
     request.LastCopies=batch.LastCopies;
     foreach(var plan in batch.Plans)request.RootIds[plan.Target]=plan.Root.Id;
     RequestAdminDelete(request,finish);
     return;
    }
    if(decision==0){Status("已取消，本次未删除，勾选保持不变。");return;}
   }
   if(!batch.Plans.Any(z=>z.CanRemove)){finish(batch,batch.Result(false));return;}
   string intro=software==null?"":software.Name+"    ·    "+(measured?.Note??"安装目录")+"\n"+(measured?.Possible==true?"仅名称相同，无法确认归属。确认后会删除所列目录。":measured!=null&&measured.Kind!="安装目录"?"目录可能包含账户设置和个人数据。":"直接移除目录可能留下卸载登记、服务和快捷方式。")+"\n";
   var preview=batch.Prompt();
   if(products!=null){
    preview=ProductWarning(products)+batch.Summary()+"\n\n"+string.Join("\n",batch.Plans.Select(x=>
      (x.CanRemove?x.Skipped>0?"[部分内容]":"[整个文件夹]":"[保留]")+" "+products[x.Target].App.Name+"    "+x.Target+"    "+x.Amount))+
      "\n\n"+string.Join("\n",batch.Failed)+skipped;
   }
   int decisionMode=0;
   if(batch.Locks!=null&&batch.Locks.Owners.Count>0){
    decisionMode=AskCloseOwners(batch.Locks,preview);
    if(decisionMode==0){Status("已取消，未结束进程或删除文件");return;}
   }else if(!Dialog("确认删除   ·   "+batch.Caption,intro+preview+(batch.Locks?.Note??""),"永久删除")){Status("已取消，扫描列表保持不变");return;}
   Run(w=>{
    string report=decisionMode==0?"":batch.Locks.Close(decisionMode==2,request.Preferences(),w);
    return CommitDelete(request,batch,w)+report;
   },msg=>finish(batch,msg),true);
  },true);
 }
}
