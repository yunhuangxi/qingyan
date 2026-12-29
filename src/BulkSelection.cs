using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;

public partial class Shell{
 // Current filtered matches, captured before pagination. Never expand to an unfiltered disk scan.
 IEnumerable<object> bulkMatches;
 string bulkQuery;
 StackPanel bulkBar;
 Button bulkPage,bulkClass,bulkClear;
 bool checking;
 UIElement[] scanControls;

 // Selection changes and destructive actions stay locked. Search, category
 // switches, scrolling and paging remain live against the original snapshot.
 void SetChecking(bool active){
  checking=active;
  foreach(var control in scanControls)control.IsEnabled=!active;
  bulkBar.IsEnabled=!active;
  rowActions.IsEnabled=!active&&!filtering;
 }

 void AddBulkBar(DockPanel header){
  filter.Width=156;
  bulkPage=Btn("全选本页",()=>BulkMark(false,true),3);
  bulkClass=Btn("全选本类",()=>BulkMark(true,true));
  bulkClear=Btn("取消  ▾",()=>Menu(bulkClear,new Dictionary<string,Action>{
    {"只选本页，替换旧勾选",()=>SelectRange(false,true,true)},{"只选本类筛选结果，替换旧勾选",()=>SelectRange(true,true,true)},
    {"取消本页勾选",()=>BulkMark(false,false)},{"取消本类勾选",()=>BulkMark(true,false)},{"清空全部勾选",ClearPicked}
  }),2);
  foreach(var b in new[]{bulkPage,bulkClass,bulkClear}){
   b.Height=31;b.Padding=M(9,0,9,0);b.Margin=M(5,0,0,0);
  }
  bulkBar=H(bulkPage,bulkClass,bulkClear);bulkBar.Margin=M(5,0,0,0);
  Place(header,bulkBar,Dock.Left);
 }
 void SyncBulkBar(int total){
  if(bulkBar==null)return;
  bulkBar.Visibility=disk==null||category=="扫描报告"?Visibility.Collapsed:Visibility.Visible;
  bool available=total>0&&bulkMatches!=null;
  bulkPage.IsEnabled=available&&table.Items.OfType<Row>().Any(r=>r.Allowed);
  bulkClass.IsEnabled=available&&(total>pageSize||bulkPage.IsEnabled);
  string grouping=table.Items.OfType<ReviewRow>().Any()?"遵循各行的选择范围，整夹包含子项，建议行仅选建议。":
   table.Items.OfType<AI.Area>().Any()?"每行会选择整组列出的文件。":category=="目录占用"?"选择整个文件夹，包括子项。":"跳过不可勾选的项目。";
  bulkPage.ToolTip="勾选当前页，共 "+table.Items.Count+" 行。"+grouping;
  bulkClass.ToolTip="跨页勾选当前分类与筛选结果，共 "+total.ToString("N0")+" 行。"+grouping;
 }
 bool SkipBranch(ReviewGroup g){
  return !AiPage&&(g.Targets.Any(p=>Files.Excluded(p,opt,true))||
    g.Targets.Count==0&&g.Data.Count>0&&!string.IsNullOrEmpty(opt.Exclusions)&&g.Data.All(f=>Files.Excluded(f.P,opt)));
 }
 sealed class BulkChange{
  public Dictionary<Item,FileRow> Picks;
  public Dictionary<string,long> Folders;
  public SelectionTotals Totals;
  public long Bytes;
  public int Changed,FolderCount,Skipped;
 }
 // Keep overlap accounting out of the UI loop across filter and page changes.
 internal sealed class SelectionTotals{
  public int Files,Folders;
  public long Bytes,FolderBytes;
  public SelectionTotals(Dictionary<Item,FileRow> picks,long bytes,Dictionary<string,long> marked,Work job=null){
   Files=picks.Count;Bytes=bytes;
   if(marked.Count==0)return;
   var covered=new RemovedSet();covered.Trees.UnionWith(marked.Keys);
   foreach(var pair in marked){
    job?.Check();
    if(covered.Contains(Path.GetDirectoryName(pair.Key)))continue;
    Folders++;FolderBytes+=pair.Value;
   }
   foreach(var file in picks.Keys){
    job?.Check();
    if(covered.Contains(file.P)){Files--;Bytes-=file.S;}
   }
  }
 }

 // The checked-only view is the one whose membership changes on a click.
 void RefreshChecks(){
  if(filtering&&category!="已勾选"){CountSelected();return;}
  if(category=="已勾选"){Query();return;}
  var tab=current;tab.Loading=true;
  try{
   foreach(var r in table.Items.OfType<Row>()){
    if(r is FileRow z){
     bool on=tab.Pick.TryGetValue(z.File,out var checkedRow);
     if(on&&!ReferenceEquals(z,checkedRow)){
      z.Identity=checkedRow.Identity;
      tab.Pick[z.File]=z;
     }
     z.Chosen=on;
    }else if(r is AI.Area area)SyncArea(area);
    else if(r is ReviewRow g)SyncGroup(g);
    else if(r is MarkedFolder)r.Chosen=tab.Marked.ContainsKey(r.Path);
   }
  }finally{tab.Loading=false;}
  CountSelected();
 }
 void BulkMark(bool categoryWide,bool on)=>SelectRange(categoryWide,on,false);
 void SelectRange(bool categoryWide,bool on,bool replace){
  if(busy||disk==null||category=="扫描报告")return;
  if(searchTimer?.IsEnabled==true||bulkQuery!=filter.Text.Trim())Query();
  if(filtering){afterFilter=()=>SelectRange(categoryWide,on,replace);return;}
  if(bulkMatches==null||table.Items.Count==0)return;
  var rows=categoryWide?bulkMatches:table.Items.OfType<Row>().ToArray();
  ChangeChecks(rows,categoryWide?"本类":"本页",on,replace);
 }

 void ChangeChecks(IEnumerable<object> rows,string scopeName,bool on,bool replace=false){
  var tab=current;var grid=table;
  Run(w=>{
   var change=new BulkChange{
    Picks=replace?new Dictionary<Item,FileRow>():new Dictionary<Item,FileRow>(tab.Pick),Bytes=replace?0:tab.PickBytes,
    Folders=replace?new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase):new Dictionary<string,long>(tab.Marked,StringComparer.OrdinalIgnoreCase)
   };
   var candidates=new List<Item>();
   void file(Item f){
    w.Check();
    if(on){if(replace||!tab.Pick.ContainsKey(f))candidates.Add(f);}
    else if(change.Picks.Remove(f)){change.Bytes-=f.S;change.Changed++;}
   }
   void folder(string path,long bytes){
    if(change.Folders.ContainsKey(path)==on)return;
    if(on)change.Folders.Add(path,bytes);else change.Folders.Remove(path);
    change.FolderCount++;change.Changed++;
   }
   foreach(var match in rows){
    w.Check();
    if(match is Row r&&!r.Allowed&&!(match is AI.Area)){change.Skipped++;continue;}
    if(match is Item item){file(item);continue;}
    if(match is FileRow row){file(row.File);continue;}
    if(match is MarkedFolder directory){folder(directory.Path,directory.Size);continue;}
    if(match is AI.Area area){foreach(var x in area.FilesGroup.Data)file(x);continue;}
    var g=match as ReviewGroup??(match as ReviewRow)?.Branch;
    if(g==null||SkipBranch(g)){change.Skipped++;continue;}
    if(g.Targets.Count>0){
     foreach(var p in g.Targets)folder(p,tab.Index.Folders.TryGetValue(p,out var v)?v:g.Bytes);
    }else foreach(var x in g.Ready.Count>0?g.Ready:g.Data)file(x);
   }
   if(candidates.Count>0){
    var result=new FileRow[candidates.Count];int done=0;
    var policy=new ParallelOptions{MaxDegreeOfParallelism=Math.Min(4,Math.Max(1,Environment.ProcessorCount/2))};
    // Preserve display order. Workers never touch the grid or active selection.
    w.Info="核对"+scopeName+"    0 / "+candidates.Count.ToString("N0");
    Parallel.For(0,candidates.Count,policy,()=>new HashSet<string>(StringComparer.Ordinal),(i,state,parents)=>{
     if(w.Stop){state.Stop();return parents;}
     if(w.Pause){while(w.Pause&&!w.Stop)Thread.Sleep(50);if(w.Stop){state.Stop();return parents;}}
     var f=candidates[i];
     var why=tab.Agent==null?Files.ManualReason(f,opt):Files.Protect(f,opt);
     if(why==""&&(tab.Agent==null||f.Policy==1||f.Policy==2)){
      try{
       var id=Files.SelectionId(f,parents);var expected=f.EnvId??f.Suggested;
       if(replace&&tab.Pick.TryGetValue(f,out var original))expected=original.Identity??expected;
       if(expected==null||id==expected){
        var entry=new FileRow(f,id);Attach(tab,f,entry);result[i]=entry;
       }
      }catch(Exception ex)when(ex is IOException||ex is UnauthorizedAccessException||
        ex is System.ComponentModel.Win32Exception||ex.GetType()==typeof(Exception)){
       // A changed or inaccessible item is counted as skipped below.
      }
     }
     int n=Interlocked.Increment(ref done);
     if((n&127)==0)w.Info="核对"+scopeName+"    "+n.ToString("N0")+" / "+candidates.Count.ToString("N0");
     return parents;
    },parents=>{});
    w.Check();
    foreach(var z in result){
     if(z==null){change.Skipped++;continue;}
     if(change.Picks.ContainsKey(z.File))continue;
     change.Picks.Add(z.File,z);change.Bytes+=z.File.S;change.Changed++;
    }
   }
   change.Totals=new SelectionTotals(change.Picks,change.Bytes,change.Folders,w);
   w.Check();return change;
  },change=>{
   if(job.Stop||tab!=current||grid!=table)return;
   if(replace&&change.Changed==0){Status("没有可勾选的匹配项，保留原有勾选。",true);return;}
   tab.Pick=change.Picks;tab.PickBytes=change.Bytes;tab.Marked=change.Folders;tab.Totals=change.Totals;
   RefreshChecks();
   Status(scopeName+(replace?"单独勾选 ":on?"新增勾选 ":"取消勾选 ")+change.Changed.ToString("N0")+" 项"+
    (change.FolderCount>0?"，其中整夹 "+change.FolderCount+" 个":"")+
    (change.Skipped==0?"":"    ·    跳过 "+change.Skipped.ToString("N0")+" 项，受限、被占用或已变化"),change.Skipped>0);
  },true,true);
 }
}
