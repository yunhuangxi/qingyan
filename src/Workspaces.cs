using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
public partial class Shell{
 // The address stays editable. The trail is a parallel set of direct jumps.
 WrapPanel directoryTrail;
 void RebuildTrail(){
  if(directoryTrail==null||page!=12)return;
  directoryTrail.Children.Clear();
  void part(string title,string target,bool last){
   var b=Btn(title,()=>ReadDirectory(target),last?3:2);b.Margin=M(0);b.Padding=M(8,3,8,3);b.MaxWidth=164;b.ToolTip=target==""?"此电脑":target;
   if(directoryTrail.Children.Count>0)directoryTrail.Children.Add(T(" › ",13,"muted"));
   directoryTrail.Children.Add(b);
  }
  part("此电脑","",browserDir=="");
  if(browserDir=="")return;
  var root=Path.GetPathRoot(browserDir);
  var names=browserDir.Substring(root.Length).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries);
  part(root,root,names.Length==0);
  string path=root;
  for(int i=0;i<names.Length;i++){
   path=Path.Combine(path,names[i]);
   if(i==names.Length-3&&i>0)part("…",path,false);
   else if(names.Length<=3||i>=names.Length-2)part(C.Limit(names[i],14),path,i==names.Length-1);
  }
 }
 void DiskStart(){
  var group=V();group.VerticalAlignment=VerticalAlignment.Top;
  var left=T("选择扫描范围",19,"ink",true);left.Margin=M(0,4,0,6);
  var intro=T("点击磁盘或常用目录填入上方路径，按 Enter 扫描。多个位置可用分号分隔。",12.5,"sub");
  intro.TextWrapping=TextWrapping.Wrap;intro.Margin=M(0,0,0,15);group.Children.Add(left);group.Children.Add(intro);
  var drives=new WrapPanel();group.Children.Add(drives);
  foreach(var d in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&C.Safe(()=>d.IsReady))){
   var total=C.Safe(()=>d.TotalSize);var free=C.Safe(()=>d.AvailableFreeSpace);if(total==0)continue;
   var label=C.Eq(d.Name,Path.GetPathRoot(Environment.SystemDirectory))?"系统盘":"本地磁盘";
   var fill=new Grid{Height=6,Margin=M(0,14,0,10)};
   fill.Children.Add(new Border{CornerRadius=new CornerRadius(3),Background=B("line")});
   var bar=new Border{CornerRadius=new CornerRadius(3),Background=B(free<total/10?"amber":"teal"),HorizontalAlignment=HorizontalAlignment.Left};
   fill.Children.Add(bar);fill.SizeChanged+=(s,e)=>bar.Width=Math.Max(0,fill.ActualWidth*(1-free/(double)total));
   var b=Btn("",()=>{location.Text=d.Name;location.Focus();location.CaretIndex=location.Text.Length;});
   b.Content=V(H(StrokeIcon("M2 14L5 5H19L22 14V19H2ZM2 14H22M17 16.5H18",22,"teal"),T("   "+label+"   "+d.Name,15)),fill,T(C.Fmt(free)+" 可用  /  "+C.Fmt(total),12,"sub",false,true));
   b.Width=262;b.Height=106;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=M(17,0,17,0);
   b.Margin=M(0,0,11,11);b.Background=B("card");b.ToolTip="选择 "+d.Name;Label(b,label+" "+d.Name);
   void update()=>b.BorderBrush=B(C.Eq(location.Text,d.Name)?"teal":"line");
   location.TextChanged+=(s,e)=>update();update();drives.Children.Add(b);
  }
  var quick=T("常用目录",16,"ink",true);quick.Margin=M(0,13,0,11);group.Children.Add(quick);
  var links=Wrap();group.Children.Add(links);
  void link(string caption,string dest){
   var b=Btn(caption,()=>{location.Text=dest;location.Focus();location.CaretIndex=dest.Length;});b.Tag=InkPath(folderStroke);b.ToolTip=dest;links.Children.Add(b);
  }
  link("下载",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"));link("桌面",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
  link("应用数据",Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));link("本地数据",Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
  var hint=T("扫描只读取文件。结果按应用归组，支持大文件用途分析、重复内容核对与逐项预览。",13,"sub");hint.TextWrapping=TextWrapping.Wrap;hint.Margin=M(0,20,0,0);group.Children.Add(hint);
  var wrap=Box(group,23);wrap.Margin=M(0,7,4,0);wrap.VerticalAlignment=VerticalAlignment.Top;body.Children.Add(Scroll(wrap));
 }
 void TuneAIPlan(StackPanel list,CheckBox enabled,CheckBox login,UIElement dates,TextBlock tip,TextBlock overview,TextBox folders,UIElement commands,TextBlock last){
  var title=T("定时清理",18,"ink",true);
  var plan=Box(V(title,Wrap(enabled,login),dates,tip),20);plan.Margin=M(0,0,5,12);list.Children.Add(plan);
  var extra=T("附加项目只参与手动扫描。每行填写一个目录。",12.5,"sub");extra.Margin=M(0,6,0,3);
  var scopes=Box(V(T("项目目录",18,"ink",true),extra,folders,commands),20);scopes.Margin=M(0,0,5,12);list.Children.Add(scopes);
  overview.Margin=M(2,0,10,0);last.Margin=M(2,8,10,4);list.Children.Add(overview);list.Children.Add(last);
  Label(folders,"AI 专清附加项目目录");
  void update(){tip.Foreground=B(enabled.IsChecked==true?"amber":"sub");}
  enabled.Checked+=(s,e)=>update();enabled.Unchecked+=(s,e)=>update();update();
 }
 void AIStart(){
  var panel=V();panel.VerticalAlignment=VerticalAlignment.Top;
  var intro=T("扫描范围",19,"ink",true);intro.Margin=M(0,0,0,8);panel.Children.Add(intro);
  var hint=T("默认查找 Codex 和 Antigravity 产生的文件。游戏工程在其他位置时，可用「添加项目」指定目录。",13,"sub");
  hint.TextWrapping=TextWrapping.Wrap;hint.Margin=M(0,0,0,12);panel.Children.Add(hint);
  void line(int icon,string title,string desc,string mode){
   var row=new DockPanel{MinHeight=65};
   var symbol=Box(NavMark(icon,true),9);symbol.Background=B("bar");symbol.BorderThickness=M();symbol.Margin=M(0,0,16,0);symbol.VerticalAlignment=VerticalAlignment.Center;
   Place(row,symbol,Dock.Left);Place(row,T(mode,12.5,"teal"),Dock.Right);
   var sub=T(desc,12,"sub");sub.TextWrapping=TextWrapping.Wrap;sub.Margin=M(0,4,14,0);row.Children.Add(V(T(title,14),sub));
   panel.Children.Add(new Border{BorderBrush=B("line"),BorderThickness=M(0,1),Child=row});
  }
  line(6,"测试环境","按项目汇总安卓模拟器与虚拟设备，删除后会丢失其中的数据。","手动核对");
  line(12,"旧版本与迭代","按项目对比构建产物、预览文件和历史交付包。","按组选择");
  line(2,"缓存与冗余副本","清理已核实的过期文件，保留会话、记忆和项目源码。",opt.AIEnabled?"已设计划":"按需清理");
  var bar=Wrap(Btn("目录范围",ShowAIPlaces),Btn("清理建议项",()=>AIIndex(true),3));bar.Margin=M(0,14,0,0);panel.Children.Add(bar);
  var frame=Box(panel,23);frame.Margin=M(0,1,5,0);frame.VerticalAlignment=VerticalAlignment.Top;body.Children.Add(Scroll(frame));
 }
 void ShowAIPlaces()=>Message("AI 扫描目录",string.Join("\n",AI.Places(opt).Select(z=>z.App+"    "+z.Root)));
}
