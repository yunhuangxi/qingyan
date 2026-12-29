using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.ComponentModel;
public partial class Shell{
 string bootView="全部来源",bootSort="";
 bool bootDescending;
 Button bootDisable,bootEnable,bootClear,bootPage,bootClass;
 bool bootMarking;
 readonly Dictionary<string,Button> bootTabs=new Dictionary<string,Button>();
 void Boot(){
  Heading("启动管理","勾选可调整的入口，或按住 Ctrl / Shift 多选。双击查看开关影响。",Btn("重新扫描",LoadBoot,1));
  bootTabs.Clear();
  foreach(string label in new[]{"全部来源","登录与开机","可调整项","范围提示","已更改"})
   bootTabs[label]=Btn(label,()=>{bootView=label;pageN=0;ShowBoot(false);});
  TabStrip(5,-1,bootTabs.Values.Concat(new[]{Btn("导出清单",Export,2)}).ToArray());
  bootEnable=Btn("启用所选",()=>SetBoot(true),3);bootDisable=Btn("禁用所选",()=>SetBoot(false),1);
  bootClear=Btn("清空勾选",()=>MarkBoot(bootRows,false),2);
  bootPage=Btn("全选本页",()=>MarkBoot(BootScope(false)));
  bootClass=Btn("全选本类",()=>MarkBoot(BootScope(true)));
  bootClass.ToolTip="跨页选择当前来源和搜索结果中的可调整项，再点一次取消。";
  var more=Btn("更多  ▾",()=>{},2);
  more.Click+=(s,e)=>Menu(more,new Dictionary<string,Action>{{"签名核验",VerifySignatures},{"系统启动设置",()=>C.Launch("ms-settings:startupapps")},{"服务",()=>Launch("mmc.exe",C.Quote(C.Sys("services.msc")))},{"任务计划",()=>Launch("mmc.exe",C.Quote(C.Sys("taskschd.msc")))}});
  Results(new[]{"名称|Name|2.2","来源|Kind|1.1","入口状态|Value|1.1","建议|Note|1.5","目标|Path|2.3"},true,bootDisable,bootEnable,Btn("开关影响",Details),Locate(),more);
  table.SelectionChanged+=(s,e)=>BootCount();
  requery=()=>{var list=FilterRows();if(bootSort!=""){
    Func<Row,string> key=r=>bootSort=="Name"?r.Name:bootSort=="Kind"?r.Kind:bootSort=="Value"?r.Value:bootSort=="Note"?r.Note:r.Path;
    list=bootDescending?list.OrderByDescending(key):list.OrderBy(key);}
   ShowPage(list);BootCount();};
  table.Sorting+=(s,e)=>{e.Handled=true;string key=e.Column.SortMemberPath;if(string.IsNullOrEmpty(key))return;
   bootDescending=key==bootSort&&!bootDescending;bootSort=key;pageN=0;ShowBoot(false);};
  if(bootRows==null)LoadBoot();else BindBoot(bootRows,false);
 }
 void BindBoot(List<StartupRow> rows,bool preserve){
  var old=bootRows;
  var marked=old==null?new HashSet<string>():new HashSet<string>(old.Where(x=>x.Chosen).Select(x=>x.Token));
  if(old!=null)foreach(var z in old)z.PropertyChanged-=BootChecked;
  bootRows=rows;
  foreach(var z in rows){
   z.Allowed=z.Method=="run"||z.Method=="task";z.Chosen=z.Allowed&&marked.Contains(z.Token);z.PropertyChanged+=BootChecked;}
  ShowBoot(preserve);
 }
 StartupRow[] BootScope(bool all){
  var rows=all?(rowSnapshot??Array.Empty<Row>()).OfType<StartupRow>():table.Items.OfType<StartupRow>();
  return rows.Where(r=>r.Allowed).ToArray();
 }
 void MarkBoot(IEnumerable<StartupRow> rows,bool? value=null){
  bool on=value??rows.Any(z=>!z.Chosen);bootMarking=true;
  try{foreach(var z in rows)z.Chosen=on;}finally{bootMarking=false;BootCount();}
 }
 void BootChecked(object sender,PropertyChangedEventArgs e){if(!bootMarking&&e.PropertyName=="Chosen")BootCount();}
 void BootCount(){
  if(page!=3||table==null||bootRows==null||bootPage==null)return;
  int n=bootRows.Count(x=>x.Chosen);
  int multi=table.SelectedItems.OfType<StartupRow>().Count(x=>x.Allowed);
  string suffix=n>0?"  "+n:multi>1?"  "+multi:"";
  bootClear.Visibility=n>0?Visibility.Visible:Visibility.Collapsed;bootDisable.Content="禁用所选"+suffix;bootEnable.Content="启用所选"+suffix;
  var shown=BootScope(false);var all=BootScope(true);
  bootPage.IsEnabled=shown.Any();bootPage.Content=shown.Any()&&shown.All(x=>x.Chosen)?"取消本页":"全选本页";
  bootClass.IsEnabled=all.Any();bootClass.Content=all.Any()&&all.All(x=>x.Chosen)?"取消本类":"全选本类";
 }
 void ShowBoot(bool keep){
  if(bootRows==null)return;
  var grid=table;var selected=(pick as StartupRow)?.Token;
  double scroll=keep?FindBelow<ScrollViewer>(grid)?.VerticalOffset??0:0;
  foreach(var kv in bootTabs){var b=kv.Value;bool active=kv.Key==bootView;MarkTab(b,active);}
  IEnumerable<StartupRow> rows=bootRows;
  switch(bootView){
   case "登录与开机":rows=rows.Where(z=>z.Kind=="登录项"||z.Kind=="启动目录"||z.Kind=="应用启动任务"||(z.More??"").Contains("触发  登录")||(z.More??"").Contains("触发  开机"));break;
   case "可调整项":rows=rows.Where(z=>z.Allowed);break;
   case "范围提示":rows=rows.Where(z=>z.Kind=="范围提示");break;
   case "已更改":var old=C.Get<Dictionary<string,bool>>("switches.json");rows=rows.Where(z=>old.ContainsKey(z.Token));break;
  }
  source=rows.Cast<Row>().ToList();Query();
  foreach(var c in grid.Columns)c.SortDirection=bootSort!=""&&c.SortMemberPath==bootSort?(ListSortDirection?)(bootDescending?ListSortDirection.Descending:ListSortDirection.Ascending):null;
  if(keep){
   grid.SelectedItem=grid.Items.OfType<StartupRow>().FirstOrDefault(x=>x.Token==selected);
   Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{if(table==grid)FindBelow<ScrollViewer>(grid)?.ScrollToVerticalOffset(scroll);}));}
  BootCount();
 }
 void LoadBoot(){Run(w=>Startup.Scan(w),r=>{BindBoot(r,bootRows!=null);int n=r.Count(x=>x.Kind=="范围提示");
  Status($"{bootView}   ·   共读取 {r.Count-n} 个入口，另有 {n} 条范围提示。",n>0);},true);}
 void SetBoot(bool enable){
  var targets=bootRows.Where(x=>x.Chosen&&x.Allowed).ToList();
  bool marked=targets.Count>0;
  if(!marked)targets=table.SelectedItems.OfType<StartupRow>().Where(x=>x.Allowed).ToList();
  if(targets.Count==0)throw new Exception("请先选中可调整的启动项。");
  var changes=targets.Where(x=>x.IsOn!=enable).ToList();
  if(changes.Count==0){Status("所选项目已经全部"+(enable?"启用":"禁用")+"。");return;}
  string action=enable?"启用":"禁用";
  var visible=new HashSet<StartupRow>(table.Items.OfType<StartupRow>());
  int outside=changes.Count(x=>!visible.Contains(x));
  string list=string.Join("\n\n",changes.Select(x=>x.Name+"  ·  "+x.Kind+"\n"+x.More));
  string note="仅修改以下 "+changes.Count+" 个入口，已是目标状态的 "+(targets.Count-changes.Count)+" 项不变。"+(outside>0?"其中 "+outside+" 个来自其他页或筛选范围。":"");
  if(!Dialog(action+"启动项  ·  "+changes.Count,note+"\n\n"+list,"确认"+action))return;
  Run(w=>{
   var failed=new Dictionary<StartupRow,string>();
   for(int i=0;i<changes.Count;i++){
    var z=changes[i];w.Info=action+"  "+(i+1)+" / "+changes.Count+"  "+z.Name;
    try{Startup.Toggle(z);}catch(Exception ex){failed[z]=C.Human(ex);}}
   return failed;
  },failed=>{
   foreach(var z in targets){
    if(failed.ContainsKey(z)){z.Chosen=true;continue;}
    z.IsOn=enable;z.Value=enable?"已启用":"已禁用";z.Notify("Value");z.Chosen=false;}
   ShowBoot(true);
   string summary="已"+action+" "+(changes.Count-failed.Count)+" 项    ·    保持原状态 "+(targets.Count-changes.Count)+" 项";
   if(failed.Count>0)summary+="    ·    未完成 "+failed.Count+" 项，已保留勾选";
   var report=new BatchReceipt{Title=action+"启动项"};
   var changed=new HashSet<StartupRow>(changes);
   foreach(var z in targets){
    if(failed.TryGetValue(z,out var error))report.Record("失败",z.Name,error);
    else if(!changed.Contains(z))report.Record("跳过",z.Name,"已是目标状态");
    else report.Record("完成",z.Name,z.Kind+"    "+z.Path);
   }
   ShowReceipt(report);
   Status(summary,failed.Count>0);
  });
 }
}
