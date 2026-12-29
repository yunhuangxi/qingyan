using System;
using System.IO;
using System.Linq;
using System.ComponentModel;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;

public partial class Shell{
 bool skipRemember;string fileSort="",procSort="Size",listSort="";bool fileDesc=false,procDesc=true,listDesc;
 ScanTab displayedScan;
 void RememberScan(){
  if(!skipRemember&&displayedScan==current&&table!=null&&filter!=null&&(page==2||page==11)){
   current.SavedPage=pageN;current.QueryText=filter.Text;current.Offset=FindBelow<ScrollViewer>(table)?.VerticalOffset??0;
  }
  skipRemember=false;displayedScan=null;
 }
 void RestorePosition(double? offset=null,int rowIndex=-1){
  if(disk==null)return;
  var target=table;double y=offset??current.Offset;
  void restore(){
   if(target!=table)return;
   if(rowIndex>0&&target.SelectedIndex<=0&&target.Items.Count>0)
    target.SelectedIndex=Math.Min(rowIndex,target.Items.Count-1);
   if(y<=0)return;
   var rows=target.ItemsSource;
   Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
    if(target==table&&target.ItemsSource==rows)FindBelow<ScrollViewer>(target)?.ScrollToVerticalOffset(y);
   }));
  }
  if(filtering)restoreAfterFilter=restore;else restore();
 }
 MarkedFolder FolderCheck(ScanTab tab,string path,long bytes){
  bool direct=tab.Index.Roots.Any(x=>C.Eq(x,path));
  var r=new MarkedFolder{Name=direct?"直属文件  ·  "+path:Path.GetFileName(path),Kind="空间占比",Size=bytes,Value=C.Fmt(bytes),Path=path,
   When=(100.0*bytes/Math.Max(1,tab.Index.Bytes)).ToString("0.0")+"%",Note=direct?"不包含下级目录":"包含所有层级",More=direct?"双击浏览扫描起点":"整目录操作包括隐藏文件。",Allowed=!direct&&!Files.Excluded(path,opt,true),Chosen=tab.Marked.ContainsKey(path)};
  r.PropertyChanged+=(s,e)=>{if(e.PropertyName!="Chosen"||tab.Loading)return;tab.Totals=null;if(r.Chosen)tab.Marked[path]=bytes;else tab.Marked.Remove(path);CountSelected();};
  return r;
 }
 IEnumerable<Item> SortedItems(IEnumerable<Item> input){
  var tab=current;var keyName=tab.OrderBy;switch(keyName){
   case "Size":return tab.Desc?input.OrderByDescending(x=>x.S):input.OrderBy(x=>x.S);
   case "Software":case "Purpose":case "Verdict":
    Func<Item,string> field=x=>keyName=="Software"?x.Guide?.Owner:keyName=="Purpose"?x.Guide?.Purpose:x.Guide?.Hint;
    return tab.Desc?input.OrderByDescending(field):input.OrderBy(field);
   case "When":return tab.Desc?input.OrderByDescending(x=>x.Stamp):input.OrderBy(x=>x.Stamp);
   default:Func<Item,string> key=x=>keyName=="Name"?x.Name:keyName=="Kind"?x.Category?.Name??x.Type:x.P;return tab.Desc?input.OrderByDescending(key):input.OrderBy(key);
  }
 }
 IEnumerable<ReviewGroup> SortedGroups(IEnumerable<ReviewGroup> gs){
  string by=current.OrderBy;Func<ReviewGroup,object> key=g=>{if(by=="Size")return g.Bytes;if(by=="Kind")return g.Data.Count;if(by=="When")return g.Ready.Sum(x=>x.S);if(by=="Note")return g.Why;return g.Name;};
  return current.Desc?gs.OrderByDescending(key):gs.OrderBy(key);
 }
 IEnumerable<Row> SortedRows(IEnumerable<Row> rows){
  string key=page==12?fileSort:page==6?procSort:RowSelectionPage?listSort:current.OrderBy;
  bool desc=page==12?fileDesc:page==6?procDesc:RowSelectionPage?listDesc:current.Desc;
  if(string.IsNullOrEmpty(key))return rows;
  bool process=page==6,numeric=FileModePage;
  object part(Row z){
   if(process){if(key=="Kind")return C.Safe(()=>int.Parse(z.Key));if(key=="Value")return z.Cpu;if(key=="When"||key=="Size")return z.Size;if(key=="Note")return z.Rate;}
   switch(key){case "Name":return z.Name;case "Size":return z.Size;case "Value":if(numeric)return z.Size;return z.Value;case "Extra":return z.Extra;case "Kind":return z.Kind;case "When":return z.When;case "Note":return z.Note;default:return z.Path;}
  }
  return desc?rows.OrderByDescending(part):rows.OrderBy(part);
 }
 void SortAll(object sender,DataGridSortingEventArgs e){
  if(page==3)return;
  string key=e.Column.SortMemberPath;e.Handled=true;if(key==""||key==null||key=="Chosen")return;
  if(key=="Value"&&FileModePage)key="Size";if(page==6&&key=="When")key="Size";
  var by=page==6?procSort:page==12?fileSort:RowSelectionPage?listSort:current.OrderBy;
  bool desc=by==key?!(page==6?procDesc:page==12?fileDesc:RowSelectionPage?listDesc:current.Desc):key=="Size"||key=="When"||key=="Value";
  if(page==6){procSort=key;procDesc=desc;}
  else if(page==12){fileSort=key;fileDesc=desc;}
  else if(RowSelectionPage){listSort=key;listDesc=desc;}
  else{current.OrderBy=key;current.Desc=desc;}
  pageN=0;Query();foreach(var c in table.Columns)c.SortDirection=null;
  e.Column.SortDirection=desc?ListSortDirection.Descending:ListSortDirection.Ascending;
 }
 static TEl ParentOf<TEl>(DependencyObject o) where TEl:DependencyObject{
  while(o!=null){if(o is TEl hit)return hit;o=o is System.Windows.Media.Visual?VisualTreeHelper.GetParent(o):LogicalTreeHelper.GetParent(o);}return null;
 }
 void Keys(object sender,KeyEventArgs e){
  if(busy||filtering||e.Handled)return;
  var key=e.Key==Key.System?e.SystemKey:e.Key;var mods=Keyboard.Modifiers;
  if(page==12&&key==Key.L&&mods==ModifierKeys.Control){address.Focus();address.SelectAll();e.Handled=true;return;}
  if(Keyboard.FocusedElement is TextBox||table==null)return;
  Action act=null;
  if(RowSelectionPage&&page!=12&&mods==ModifierKeys.Control&&key==Key.C)act=CopySelection;
  if(!FileModePage&&key==Key.Enter&&mods==ModifierKeys.None&&table.IsKeyboardFocusWithin&&pick!=null)act=Details;
  if(page==6){if(key==Key.Delete)act=()=>StopApp(true);else if(key==Key.Enter)act=Details;}
  if(FileModePage){
   if(mods==ModifierKeys.Control){
    if(key==Key.Delete&&page!=12&&(selected.Count>0||current.Marked.Count>0))act=DeleteChecked;
    if(key==Key.C)act=()=>CopyItems(false);if(key==Key.X)act=()=>CopyItems(true);
    if(key==Key.V&&page==12)act=PasteItems;
   }else if(page==12&&mods==ModifierKeys.Alt){
    if(key==Key.Left)act=()=>Travel(false);if(key==Key.Right)act=()=>Travel(true);if(key==Key.Up)act=UpDirectory;
   }else if(page==12&&key==Key.N&&mods==(ModifierKeys.Control|ModifierKeys.Shift))act=NewDirectory;
   else if(mods==ModifierKeys.None||mods==ModifierKeys.Shift&&key==Key.Delete){
    if(key==Key.Delete)act=DeleteHighlighted;
    if(key==Key.Space)act=PreviewSelected;
    if(key==Key.Enter)act=OpenSelected;
    if(key==Key.F2)act=RenameItem;
    if(key==Key.Back)act=page==12?(Action)(()=>Travel(false)):ParentGroup;
   }
  }
  if(act!=null){e.Handled=true;Safe(act);}
 }
 void HookTable(DataGrid dg){
  dg.Sorting+=SortAll;
  if(FileModePage||RowSelectionPage||page==3)dg.SelectionMode=DataGridSelectionMode.Extended;
  dg.MouseDoubleClick+=(s,e)=>{
   if(busy||filtering)return;
   if(ParentOf<DataGridRow>(e.OriginalSource as DependencyObject)==null||ParentOf<CheckBox>(e.OriginalSource as DependencyObject)!=null||pick==null)return;
   e.Handled=true;Safe(()=>{if(!FileModePage||pick is ReviewRow||pick is AI.Area||TargetsFor(pick).Length==0)Details();else OpenSelected();});
  };
  if(!FileModePage&&page!=6)return;
  dg.PreviewMouseRightButtonDown+=(s,e)=>{
   if(busy||filtering){e.Handled=true;return;}
   var hit=ParentOf<DataGridRow>(e.OriginalSource as DependencyObject);if(hit==null)return;
   if(!hit.IsSelected){dg.UnselectAll();hit.IsSelected=true;}
   pick=hit.Item as Row;
   var menu=new ContextMenu{PlacementTarget=dg,Placement=PlacementMode.MousePoint,Background=B("card"),BorderBrush=B("line"),Foreground=B("ink"),MinWidth=206};
   void action(string text,Action fn,string hot=""){
    var item=new MenuItem{Header=text,InputGestureText=hot,Padding=M(12,7,12,7),Background=B("card"),Foreground=B("ink")};item.Click+=(a,b)=>Safe(fn);menu.Items.Add(item);}
   if(page==6){processDialog=true;menu.Closed+=(a,b)=>processDialog=false;
    action("文件所在位置",()=>Visit(Selected().Path));action("正常关闭",()=>StopApp(false));action("强制结束",()=>StopApp(true),"Del");}
   else{
    action("打开",OpenSelected,"Enter");action("快速预览",PreviewSelected,"Space");
    if(IsFileRow(pick)){action("查看占用进程",FindOwners);action("浏览所在目录",()=>Visit(Selected().Path));}
    action("复制",()=>CopyItems(false),"Ctrl+C");action("剪切",()=>CopyItems(true),"Ctrl+X");
    if(page==12)action("粘贴",PasteItems,"Ctrl+V");
    if(IsFileRow(pick)||pick is BrowserRow)action("重命名",RenameItem,"F2");
    if(page==2&&IsFileRow(pick))action("删除所在的整个文件夹",ShowFolderAction);
    action("删除所选",DeleteHighlighted,"Del");
    if(!AiPage)action("强制删除…",ForceSelected);
    if(!C.Admin&&!AiPage)action("以管理员权限删除所选",()=>DeleteHighlightedCore(true));
   }
   if(C.Local(pick?.Path))action("复制路径",CopyPaths);action("属性与详情",Details);
   menu.IsOpen=true;e.Handled=true;
  };
 }
 Window Floating(string title,double width){
  var win=new Window{Title=title,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,Width=width,SizeToContent=SizeToContent.Height,FontFamily=FontFamily,Foreground=B("ink")};
  win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){win.Close();e.Handled=true;}};return win;
 }
}
