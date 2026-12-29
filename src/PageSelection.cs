using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
public partial class Shell{
 bool RowSelectionPage=>page!=2&&page!=11&&page!=3;
 Button matchRows,pageRows,clearRows,copyRows;
 bool explicitPageSelection;
 Action explicitChanged;
 System.Collections.Generic.IList<Row> matchedSelection;
 bool AcrossPages=>page==5&&matchedSelection!=null&&ReferenceEquals(matchedSelection,rowSnapshot);
 int SelectedCount=>AcrossPages?matchedSelection.Count:table.SelectedItems.Count;
 Row[] SelectedRows()=>AcrossPages?matchedSelection.ToArray():table.SelectedItems.OfType<Row>().ToArray();
 void SelectMatches(){
  if(page!=5||busy||filtering||rowSnapshot==null||table.Items.Count==0)return;
  if(rowSnapshot.Count>10000)throw new Exception("单批最多 10,000 项，请缩小筛选范围。");
  table.SelectAll();matchedSelection=rowSnapshot;explicitPageSelection=true;
  explicitChanged?.Invoke();UpdateRowSelection();
 }
 static string RowText(Row x)=>string.Join("\t",new[]{x.Name,x.Kind,x.Value,x.Note,x.Path,x.When}.Select(ExportCell));
 void CopySelection(){
  var rows=SelectedRows();
  if(rows.Length==0||filtering)return;
  Clipboard.SetText(string.Join(Environment.NewLine,rows.Select(RowText)));
  Status("已复制 "+rows.Length+" 条记录。");
 }
 void AddRowSelection(DockPanel header){
  filter.Width=164;
  pageRows=Btn("全选本页",SelectPage,3);
  matchRows=Btn("全选筛选结果",SelectMatches,3);
  matchRows.ToolTip="选择当前条件命中的全部页。更改条件、刷新或手动调整选择后退出跨页全选。";
  matchRows.Visibility=Visibility.Collapsed;
  clearRows=Btn("取消选择",()=>table.UnselectAll(),2);
  copyRows=Btn("复制所选",CopySelection,2);
  foreach(var button in new[]{pageRows,matchRows,clearRows,copyRows}){
   button.Height=31;button.Margin=M(4,0,0,0);button.Padding=page==5?M(5,0,5,0):M(9,0,9,0);
   Place(header,button,Dock.Left);
  }
  pageRows.ToolTip="只选择筛选后的当前页。列表中也可使用 Ctrl+A。";
 }
 void UpdateRowSelection(){
  if(!RowSelectionPage||pageRows==null||table==null)return;
  pageRows.IsEnabled=filtering||table.Items.Count>0;
  matchRows.Visibility=page==5&&rowSnapshot?.Count>pageSize?Visibility.Visible:Visibility.Collapsed;
  matchRows.IsEnabled=!filtering&&rowSnapshot!=null;
  int n=SelectedCount;
  clearRows.IsEnabled=copyRows.IsEnabled=!filtering&&n>0;
  copyRows.Visibility=n>1&&page!=12?Visibility.Visible:Visibility.Collapsed;
  if(n>1){
   var hint=page==5?"批量操作前统一确认，结果可逐项查看":
    page==6?"已暂停刷新，可批量关闭或结束进程":
    page==7?"已暂停刷新，同一程序的连接合并处理":
    page==4&&windowMode!=2?"按所选窗口或规则批量处理":
    page==9&&histMode==1?"可批量恢复原件或永久清除备份":
    page==12?"仅处理当前选中的文件和目录":"可复制所选记录";
   info.Text=(AcrossPages?"跨页已选 "+n+" 项":"本页已选 "+n+" / "+table.Items.Count+" 项")+"    ·    "+hint;
   info.ToolTip=info.Text;
  }else if(n==0){info.Text="未选择项目";info.ToolTip=null;}
 }
 void SelectPage(){
  if(busy||table==null)return;
  if(page==2||page==11){BulkMark(false,true);return;}
  if(page==3){MarkBoot(BootScope(false),true);return;}
  if(!RowSelectionPage)return;
  // A click may arrive while the directory search is still debouncing.
  if(searchTimer?.IsEnabled==true)Query();
  if(filtering){afterFilter=SelectPage;return;}
  if(table.Items.Count==0)return;
  matchedSelection=null;table.SelectAll();
  explicitPageSelection=true;explicitChanged?.Invoke();
  UpdateRowSelection();
 }
 void SelectKey(KeyEventArgs e){
  if(e.Key!=Key.A||Keyboard.Modifiers!=ModifierKeys.Control||Keyboard.FocusedElement is TextBox||table==null)return;
  if(!RowSelectionPage&&page!=2&&page!=11&&page!=3)return;
  e.Handled=true;
  if(!busy)Safe(SelectPage);
 }
}
