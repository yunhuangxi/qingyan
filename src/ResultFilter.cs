using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Threading;

public partial class Shell{
 DispatcherTimer searchTimer;
 DockPanel rowActions;
 bool settingFilter,filtering;
 Action afterFilter,restoreAfterFilter;
 CancellationTokenSource resultSearch;
 int queryVersion;

 void StopFilter(){
  Interlocked.Increment(ref queryVersion);
  searchTimer?.Stop();
  resultSearch?.Cancel();resultSearch=null;afterFilter=restoreAfterFilter=null;
  if(filtering){
   filtering=false;
   if(table!=null)table.IsEnabled=true;
   if(rowActions!=null)rowActions.IsEnabled=!checking;
  }
 }
 void FilterPending(){
  filtering=true;table.IsEnabled=false;rowActions.IsEnabled=false;
  prev.IsEnabled=next.IsEnabled=false;number.Text="正在筛选…";
  if(RowSelectionPage)UpdateRowSelection();
  if(bulkBar!=null&&category!="扫描报告"){
   bulkPage.IsEnabled=bulkClass.IsEnabled=true;
   bulkBar.Visibility=System.Windows.Visibility.Visible;
  }
 }
 // Check before the predicates as well. A cancelled search that matches
 // nothing should not continue walking millions of paths.
 IEnumerable<Item> SearchInput(IList<Item> items,int version){
  for(int i=0;i<items.Count;i++){
   if((i&255)==0&&Volatile.Read(ref queryVersion)!=version)yield break;
   yield return items[i];
  }
 }
 // Only paginating the exact same result can reuse the previous snapshot.
 bool PageSnapshot(int delta){
  if(delta==0||filtering||bulkQuery!=filter?.Text.Trim())return false;
  int target=Math.Max(0,pageN+delta);
  if(bulkMatches is IList<Item> items){pageN=target;ShowFilePage(items);return true;}
  if(bulkMatches is IList<ReviewGroup> groups){pageN=target;ShowGroups(groups);return true;}
  if(bulkMatches is IList<AI.Area> areas){pageN=target;ShowAreas(areas);return true;}
  if(bulkMatches is IList<object> rows){pageN=target;ShowMixedPage(rows);return true;}
  return false;
 }
 void ShowAreas(IList<AI.Area> items){
  bulkMatches=items;
  if(category=="测试与迭代"&&current.Agent.Iterations.Count!=0){
   stats.Text=(current.Project==""?"全部项目":current.Project)+"    ·    "+items.Count+" 组    ·    "+C.Fmt(items.Sum(x=>x.Size))+"    ·    双击查看文件，按组勾选";
   stats.ToolTip=stats.Text;
  }
  pageN=Math.Min(pageN,Math.Max(0,(items.Count-1)/pageSize));
  Display(items.Skip(pageN*pageSize).Take(pageSize).Select(x=>(Row)AreaRow(x)).ToList(),items.Count);
 }
 void ShowMixedPage(IList<object> items){
  bulkMatches=items;
  pageN=Math.Min(pageN,Math.Max(0,(items.Count-1)/pageSize));
  var rows=new List<Row>(pageSize);
  for(int k=pageN*pageSize;k<Math.Min(items.Count,(pageN+1)*pageSize);k++){
   if(items[k] is Item file)rows.Add(Make(current,file));
   else{
    var dir=(MarkedFolder)items[k];
    rows.Add(FolderCheck(current,dir.Path,dir.Size));
   }
  }
  Display(rows,items.Count);
 }
 void ShowFilePage(IList<Item> items){
  bulkMatches=items;
  int n=items.Count;
  pageN=Math.Min(pageN,Math.Max(0,(n-1)/pageSize));
  int start=pageN*pageSize,stop=Math.Min(n,start+pageSize);
  var rows=new List<Row>(stop-start);
  for(int k=start;k<stop;k++){
   var f=items[k];var row=Make(current,f);
   if(category=="相似图片")row.Note="相近组 "+similar[f]+" · 人工核对";
   rows.Add(row);
  }
  Display(rows,n);
 }
 // Build large filtered/sorted lists away from the dispatcher. Replacing the
 // request invalidates both its result and any click queued for that filter.
 async void BuildMatches<T>(IEnumerable<T> source,Action<IList<T>> display) where T:class{
  if(source is IList<T> ready){display(ready);return;}
  if((RowSelectionPage?this.source.Count:disk.Items.Count)<=20000){display(source.ToList());return;}
  var owner=table;var tab=current;
  var request=resultSearch=new CancellationTokenSource();
  var token=request.Token;
  FilterPending();
  try{
   var matches=await Task.Run(()=>{
    var list=new List<T>();
    foreach(var item in source){
     if((list.Count&255)==0)token.ThrowIfCancellationRequested();
     list.Add(item);
    }
    return list;
   },token);
   if(request!=resultSearch)return;
   var nextAction=afterFilter;var restore=restoreAfterFilter;
   resultSearch=null;
   StopFilter();
   if(table==owner&&tab==current)Safe(()=>{display(matches);restore?.Invoke();nextAction?.Invoke();});
  }catch(OperationCanceledException)when(token.IsCancellationRequested){}
   catch(Exception ex){
    if(resultSearch==request){
     StopFilter();bulkMatches=null;
     Display(new List<Row>(),0);Status("筛选未完成，"+C.Human(ex),true);
    }
   }finally{request.Dispose();}
 }
}
