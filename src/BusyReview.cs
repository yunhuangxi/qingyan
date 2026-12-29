using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

public partial class Files{
 internal static void VerifyOwnerTarget(Removal.Node n,Options o){
  FolderBoundary(n.Path,o,true);Guard(n.Path);
  using(InspectNode(n.Path,false,false,false,n.Attr,out var m)){
   if(n.Skip||n.Keep||m.ID!=n.Id||m.a!=n.Attr||(((long)m.hi<<32)|m.lo)!=n.Size||(((long)m.w2<<32)|m.w1)!=n.Time)
    throw new IOException("文件已变化，不再关闭占用程序 · "+n.Path);
  }
 }
}

// Created only by an interactive review. Process IDs never enter the elevated deletion protocol.
internal sealed class BusyReview{
 readonly List<Files.Removal.Node> files=new List<Files.Removal.Node>();
 internal readonly List<Row> Owners=new List<Row>();
 internal string Note=>files.Count==0?"":"\n\n部分文件可能仍在使用。无法核实身份的进程、系统服务及安全组件不会被关闭。仍有占用的目标可能无法删除。";
 static string Key(Row row)=>row.Key+"-"+row.Extra;
 static IEnumerable<Files.Removal.Node> Leaves(Files.Removal.Node node){
  if(node.Skip)yield break;
  if(!node.Dir){if(!node.Keep)yield return node;yield break;}
  foreach(var child in node.Children)foreach(var n in Leaves(child))yield return n;
 }
 HashSet<string> Current(Options prefs,Work w){
  var ids=new HashSet<string>();
  for(int i=0;i<files.Count;i+=128){
   w.Check();w.Info="正在复核占用程序    "+(i+1)+" / "+files.Count;
   var group=files.GetRange(i,Math.Min(128,files.Count-i));
   foreach(var n in group)Files.VerifyOwnerTarget(n,prefs);
   ids.UnionWith(FileOwners.Query(group.Select(n=>n.Path).ToArray(),true));
  }
  return ids;
 }
 internal static BusyReview Prepare(List<Files.Removal> plans,Options prefs,Work w){
  var result=new BusyReview();
  foreach(var plan in plans)foreach(var n in Leaves(plan.Root)){
   w.Check();
   if(n.Busy||n.Path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||
      n==plan.Root&&n.Path.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))result.files.Add(n);
  }
  if(result.files.Count==0)return result;
  var keys=result.Current(prefs,w);
  if(keys.Count>0)result.Owners.AddRange(Machine.Procs().Where(r=>keys.Contains(Key(r))&&AppProcess.CanClose(r)));
  return result;
 }
 internal string Close(bool force,Options prefs,Work w){
  int requested=0,failed=0;
  foreach(var row in Owners){
   w.Check();
   if(!Current(prefs,w).Contains(Key(row)))continue;
   w.Check();w.Info="正在核对并关闭    "+row.Name;
   try{AppProcess.Stop(row,force);requested++;}
   catch(Exception e){failed++;C.Log("解除占用","未能关闭 "+row.Name,C.Human(e));}
  }
  return "    ·    已请求关闭 "+requested+" 个进程"+(failed>0?"，关闭失败 "+failed+" 个，详见恢复与记录":"");
 }
 internal string Prompt(string preview){
  return "将尝试关闭以下程序，再复核并永久删除所选内容。强制结束可能丢失这些程序中所有未保存的工作。\n\n"+
   string.Join("\n",Owners.Select(r=>r.Name+"    PID "+r.Key+"\n"+r.Path))+
   "\n\n"+preview+Note;
 }
}
public partial class Shell{
 int AskCloseOwners(BusyReview review,string preview){
  int mode=0;
  var win=Floating("强制删除",608);
  var text=new TextBox{Text=review.Prompt(preview),TextWrapping=TextWrapping.Wrap,IsReadOnly=true,
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=70,MaxHeight=Math.Min(345,SystemParameters.WorkArea.Height*0.55),
   Margin=M(0,16,0,18),FontSize=13,BorderThickness=new Thickness(0)};
  Label(text,"占用进程与永久删除范围");
  var buttons=Wrap(Btn("取消",win.Close,2),Btn("正常关闭并删除",()=>{mode=1;win.Close();},1),
   Btn("强制结束并删除",()=>{mode=2;win.Close();},4));
  win.Content=Box(V(T("有 "+review.Owners.Count+" 个程序占用所选文件",19,"ink",true),text,buttons),22);
  win.ShowDialog();return mode;
 }
}
