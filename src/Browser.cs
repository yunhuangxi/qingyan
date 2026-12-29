using System;
using System.Linq;
using System.IO;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Windows.Media;
using Microsoft.Win32;
public class BrowserRow:Row{
 public bool Folder; public long Stamp; public uint Attr;
}
public partial class Files{
 public static List<BrowserRow> Browse(string path,Work w){
  var rows=new List<BrowserRow>();
  if(path==""){
   foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed||d.DriveType==DriveType.Removable)){
    if(!C.Safe(()=>drive.IsReady))continue;
    long free=C.Safe(()=>drive.AvailableFreeSpace),bytes=C.Safe(()=>drive.TotalSize);
    rows.Add(new BrowserRow{Path=drive.Name,Name=drive.Name+"   "+C.Safe(()=>drive.VolumeLabel,""),Kind=drive.DriveType==DriveType.Fixed?"本地磁盘":"可移动盘",Note=C.Fmt(free)+" 可用",Size=bytes,Value=C.Fmt(bytes),Folder=true,More="双击浏览磁盘，或点击“扫描此处”统计目录大小。"});}
   return rows;
  }
  path=Normalize(path);Guard(path);w.Check();
  foreach(var x in Children(path.TrimEnd('\\'))){
   if((rows.Count&255)==0){w.Check();w.Info="读取目录   "+rows.Count.ToString("N0")+" 项";}
   bool dir=(x.attr&16)!=0;
   string fn=x.name,p=path.TrimEnd('\\')+@"\"+fn;
   long stamp=((long)x.wh<<32)|x.wl;long bytes=dir?0:((long)x.hi<<32)|x.lo;
   string ext=Ext(fn).TrimStart('.').ToUpperInvariant();
   string attrs=((x.attr&2)>0?"隐藏  ":"")+((x.attr&1)>0?"只读  ":"")+((x.attr&4)>0?"系统  ":"")+((x.attr&0x4C1400)>0?"链接或脱机  ":"");
   rows.Add(new BrowserRow{Path=p,Name=fn,Folder=dir,Attr=x.attr,Kind=dir?"文件夹":ext==""?"文件":C.Limit(ext,15),Stamp=stamp,When=C.Safe(()=>DateTime.FromFileTime(stamp).ToString("yyyy-MM-dd HH:mm"),"未知"),Value=dir?"—":C.Fmt(bytes),Size=bytes,Note=attrs,More=dir?"双击浏览   ·   空格预览内容":"空格预览   ·   双击打开   ·   F2 重命名"});
  }
  return rows.OrderByDescending(z=>z.Folder).ThenBy(z=>z.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
 }
 public static string NewPath(string dir,string name){
  if(!C.Local(dir)||string.IsNullOrWhiteSpace(name)||name.Length>240||name.Trim()!=name||name.EndsWith(".")||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||System.Text.RegularExpressions.Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))throw new Exception("名称无效，请仅填写文件名");
  var p=Normalize(Path.Combine(dir,name));
  if(GetFileAttributes(Long(p))!=uint.MaxValue)throw new IOException("目标位置已有同名文件或目录，不会覆盖。");
  Guard(dir);FolderBoundary(p,C.Opt);return p;
 }
 public static void Transfer(string from,string dest,bool move,Work w){
  string source=Normalize(from);Guard(source);
  string target=NewPath(dest,Path.GetFileName(source));
  if(C.Under(target,source))throw new Exception("不能粘贴到自身或子目录。");
  bool directory=Directory.Exists(source);
  if(move){
   FolderBoundary(source,C.Opt);
   if(!C.Eq(Path.GetPathRoot(source),Path.GetPathRoot(target)))throw new Exception("跨盘剪切请先复制，核对后再移除原件。");
   if(directory)Directory.Move(source,target);else File.Move(source,target);return;
  }
  void copy(string a,string b,int depth){
   w.Check();Guard(a);if(depth>180)throw new IOException("目录嵌套过深");
   if(File.Exists(b)||Directory.Exists(b))throw new IOException("目标已存在，停止复制");
   if(!Directory.Exists(a)){w.Info="正在复制   "+Path.GetFileName(a);File.Copy(a,b,false);return;}
   Directory.CreateDirectory(b);Guard(b);
   foreach(var child in Children(a)){if((child.attr&0x4C1400)!=0)throw new IOException("含链接或脱机项，已停止。已复制的文件保留。");copy(Path.Combine(a,child.name),Path.Combine(b,child.name),depth+1);}
  }
  copy(source,target,0);
 }
}
public partial class Shell{
 public string browserDir="";
 string browserFocus="",browserFilter="";
 TextBox address;Stack<string> backDirs=new Stack<string>(),nextDirs=new Stack<string>();
 List<string> clip=new List<string>();bool cut;uint cutSequence;
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern uint GetClipboardSequenceNumber();
 bool FileModePage=>page==2||page==11||page==12;
 void BrowsePage(){
  Heading("文件管理","双击打开    ·    空格预览    ·    Ctrl / Shift 多选    ·    右键更多操作",Btn("新建文件夹",NewDirectory),Btn("扫描此处",ScanHere,1));
  var bar=new DockPanel{Margin=M(0,0,0,6)};
  void add(string label,string help,Action action){var btn=Btn(label,action);Label(btn,help);btn.ToolTip=help;btn.Padding=M(11,6,11,6);Place(bar,btn,Dock.Left);}
  add("←","后退   Alt + ←",()=>Travel(false));add("→","前进   Alt + →",()=>Travel(true));add("↑","上级   Alt + ↑",UpDirectory);
  Place(bar,Btn("转到",()=>ReadDirectory(address.Text)),Dock.Right);
  address=new TextBox{Text=browserDir==""?"此电脑":browserDir,Height=34,Padding=M(6,0,6,0),FontFamily=mono,VerticalContentAlignment=VerticalAlignment.Center,Margin=M(0,0,7,5)};
  Label(address,"当前目录");address.ToolTip="输入路径后按 Enter 转到，Ctrl+L 编辑路径";
  address.KeyDown+=(s,e)=>{if(e.Key==Key.Escape){address.Text=browserDir==""?"此电脑":browserDir;e.Handled=true;table.Focus();}if(e.Key==Key.Enter){e.Handled=true;Safe(()=>ReadDirectory(address.Text));}};
  bar.Children.Add(address);Top(bar);
  string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  Button jump(string name,string p){var b=Btn(name,()=>ReadDirectory(p),2);b.Tag=InkPath(folderStroke);b.ToolTip=p;b.Padding=M(6,3,6,3);return b;}
  directoryTrail=Wrap();directoryTrail.Margin=M(0,0,0,8);Top(directoryTrail);RebuildTrail();
  Tools(jump("桌面",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)),jump("下载",Path.Combine(home,"Downloads")),jump("文档",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),jump("图片",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),jump("应用数据",Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)),Btn("刷新",()=>ReadDirectory(browserDir,false,true),2));
  var more=Btn("更多  ▾",()=>{},2);more.Click+=(s,e)=>Menu(more,new Dictionary<string,Action>{{"剪切    Ctrl+X",()=>CopyItems(true)},{"复制路径",CopyPaths},{"在资源管理器中显示",()=>C.Reveal(Selected().Path)},{"详细属性",Details}});
  Results(new[]{"名称|Name|3.2","类型|Kind|1.1","大小|Value|1.2","修改时间|When|2.0","属性|Note|1.2"},false,
   Btn("打开",OpenSelected,1),Btn("预览",PreviewSelected),Btn("复制",()=>CopyItems(false)),Btn("粘贴",PasteItems),Btn("重命名",RenameItem),Btn("删除所选",DeleteHighlighted,4),Btn("强制删除",ForceSelected),more);
  ReadDirectory(browserDir,false,true);
 }
 void Visit(string path){
  if(!C.Local(path))throw new Exception("未登记可浏览的本地路径。");
  string dir=path,focus="";
  if(!Directory.Exists(path)){if(!File.Exists(path))throw new IOException("文件已不存在，列表未切换。");dir=Path.GetDirectoryName(path);focus=path;}
  if(!Directory.Exists(dir))throw new IOException("目录已不存在。");
  Files.Guard(dir);browserFocus=focus;browserFilter="";
  if(page!=12){if(!C.Eq(browserDir,dir))backDirs.Push(browserDir);browserDir=dir;nextDirs.Clear();Go(12);}
  else ReadDirectory(dir);
 }
 void ScanHere(){
  if(browserDir==""){if(!(Selected() is BrowserRow z))return;scope=z.Path;}else scope=browserDir;
  Go(2);Index();
 }
 void Travel(bool forward){
  var list=forward?nextDirs:backDirs;if(list.Count==0){if(!forward&&browserDir!="")UpDirectory();return;}
  string dir=list.Peek();
  ReadDirectory(dir,false,false,()=>{list.Pop();(forward?backDirs:nextDirs).Push(browserDir);});
 }
 void UpDirectory(){
  if(browserDir=="")return;
  browserFocus=browserDir;ReadDirectory(browserDir.Length<=3?"":Path.GetDirectoryName(browserDir)??"");
 }
 void ReadDirectory(string raw,bool remember=true,bool keep=false,Action visited=null){
  string dir=(raw??"").Trim().Trim('"');
  if(dir=="此电脑"||dir=="")dir="";else{
   if(dir.Length==2&&dir[1]==':')dir+=@"\";
   dir=Files.Normalize(Environment.ExpandEnvironmentVariables(dir));
   if(File.Exists(dir)){browserFocus=dir;dir=Path.GetDirectoryName(dir);}
  }
  var old=browserDir;string find=browserFocus;browserFocus="";
  string q=keep?(filter.Text==""?browserFilter:filter.Text):"";browserFilter="";
  double y=keep?FindBelow<ScrollViewer>(table)?.VerticalOffset??0:0;
  Run(w=>Files.Browse(dir,w),list=>{
   visited?.Invoke();if(remember&&!C.Eq(old,dir)){backDirs.Push(old);nextDirs.Clear();}
   browserDir=dir;address.Text=dir==""?"此电脑":dir;address.ToolTip=address.Text+"    Ctrl+L 编辑路径";address.CaretIndex=address.Text.Length;address.ScrollToEnd();RebuildTrail();
   if(!keep){fileSort="";pageN=0;foreach(var c in table.Columns)c.SortDirection=null;}source=list.Cast<Row>().ToList();filter.Text=q;
   if(find!=""&&string.IsNullOrWhiteSpace(q))pageN=Math.Max(0,SortedRows(source).ToList().FindIndex(z=>C.Eq(z.Path,find))/pageSize);
   Query();var hit=table.Items.OfType<Row>().FirstOrDefault(r=>C.Eq(r.Path,find));
   if(hit!=null){table.SelectedItem=hit;table.ScrollIntoView(hit);}else if(keep&&y>0)FindBelow<ScrollViewer>(table)?.ScrollToVerticalOffset(y);
   if(find!=""&&hit==null&&q==""){table.SelectedItem=null;Status("原目标已不在目录中，未选中其他文件。",true);return;}
   Status(dir==""?"选择磁盘开始浏览":"已显示隐藏项    ·    "+list.Count(z=>z.Folder).ToString("N0")+" 个文件夹    ·    "+list.Count(z=>!z.Folder).ToString("N0")+" 个文件    ·    "+C.Fmt(list.Sum(z=>z.Size)));
  },true);
 }
 string AskName(string title,string def){
  var win=Floating(title,465);var input=new TextBox{Text=def,MinHeight=36,Padding=M(6,0,6,0),Margin=M(0,16,0,16)};
  var yes=Btn("确定",()=>win.DialogResult=true,1);yes.IsDefault=true;
  var no=Btn("取消",()=>win.Close(),2);no.IsCancel=true;
  win.Content=Box(V(T(title,20,"ink",true),input,Wrap(yes,no)),24);
  win.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};return win.ShowDialog()==true?input.Text:"";
 }
 void NewDirectory(){
  if(browserDir=="")throw new Exception("请进入具体目录。");var name=AskName("新建文件夹","新建文件夹");if(name=="")return;
  DesktopSession.Ordinary(()=>{var p=Files.NewPath(browserDir,name);Directory.CreateDirectory(p);browserFocus=p;});ReadDirectory(browserDir,false);
 }
 void RenameItem(){
  var r=Selected();if(!C.Local(r.Path)||r.Path.Length<=3||!IsFileRow(r)&&!(r is BrowserRow))throw new Exception("请先选择一个具体文件或文件夹");
  var to=AskName("重命名",Path.GetFileName(r.Path));if(to==""||to==Path.GetFileName(r.Path))return;
  var dest=Path.GetDirectoryName(r.Path);string target="";
  DesktopSession.Ordinary(()=>{target=Files.NewPath(dest,to);Files.RenameLocal(r.Path,target);});
  var gone=new RemovedSet();gone.Trees.Add(r.Path);browserFocus=target;Reconcile(gone,"已重命名为 "+to+"。扫描结果已移除旧路径。");
 }
 void CopyItems(bool move){
  var paths=Highlighted().SelectMany(TargetsFor).Where(x=>C.Local(x)&&x.Length>3).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  if(paths.Count==0)throw new Exception("请选择具体文件或目录");
  var files=new StringCollection();files.AddRange(paths.ToArray());Clipboard.SetFileDropList(files);clip=paths;cut=move;cutSequence=GetClipboardSequenceNumber();Status((cut?"已剪切 ":"已复制 ")+paths.Count+" 项，进入目标目录后按 Ctrl + V。");
 }
 void PasteItems(){
  if(browserDir=="")throw new Exception("请先进入目标目录");
  if(!Clipboard.ContainsFileDropList())throw new Exception("剪贴板没有文件。");
  var paths=Clipboard.GetFileDropList().Cast<string>().ToArray();bool move=cut&&cutSequence!=0&&cutSequence==GetClipboardSequenceNumber()&&paths.SequenceEqual(clip,StringComparer.OrdinalIgnoreCase);
  var dest=browserDir;var done=new RemovedSet();var plan=new Plan{Title=move?"移动文件":"复制文件"};
  foreach(var path in paths)plan.Add(path,dest,w=>{
   Files.Transfer(path,dest,move,w);if(move)done.Trees.Add(path);return dest;
  });
  Run(w=>{
   BatchReceipt result=null;DesktopSession.Ordinary(()=>result=plan.Execute(w));return result;
  },report=>{
   if(move){cut=false;clip.Clear();Reconcile(done,report.Summary);}
   if(!move||report.Success==0)ReadDirectory(browserDir,false,true);
   ShowReceipt(report);
  },true);
 }
}
public partial class Files{
 public static void RenameLocal(string p,string target){
  Guard(p);FolderBoundary(p,C.Opt);if(Directory.Exists(p))Directory.Move(p,target);else File.Move(p,target);
 }
}
