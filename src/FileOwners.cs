using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;

// Restart Manager is used only to identify resource owners, never to shut them down.
public static class FileOwners{
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Info {
  public uint pid,low,high;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string service;
  public uint type,status,session;public int restart;
 }
 [DllImport("rstrtmgr.dll",CharSet=CharSet.Unicode,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern int RmStartSession(out uint session,uint flags,StringBuilder key);
 [DllImport("rstrtmgr.dll",CharSet=CharSet.Unicode,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern int RmRegisterResources(uint session,uint count,[In,MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPWStr)]string[] files,uint applications,IntPtr procs,uint services,IntPtr names);
 [DllImport("rstrtmgr.dll",ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern int RmGetList(uint session,out uint needed,ref uint count,[Out]Info[] list,ref uint reasons);
 [DllImport("rstrtmgr.dll",ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern int RmEndSession(uint session);
 public static HashSet<string> Query(string file)=>Query(new[]{file},false);
 internal static HashSet<string> Query(string[] files,bool appsOnly){
  foreach(string file in files){Files.Guard(file);if(!File.Exists(file))throw new IOException("请选中一个具体的本地文件。");}
  void check(int rc){if(rc!=0)throw new Win32Exception(rc);}
  check(RmStartSession(out var session,0,new StringBuilder(33)));
  try{
   check(RmRegisterResources(session,(uint)files.Length,files,0,IntPtr.Zero,0,IntPtr.Zero));
   uint reason=0,n=0;Info[] items=null;
   for(int i=0;i<4;i++){
    int code=RmGetList(session,out uint need,ref n,items,ref reason);
    if(code==234&&need>0&&need<65536){n=need;items=new Info[n];continue;}
    check(code);var ids=new HashSet<string>();
    for(int j=0;j<n;j++){var x=items[j];if(appsOnly&&(x.type==3||x.type==4||x.type==1000||!string.IsNullOrEmpty(x.service)))continue;
     ids.Add(x.pid+"-"+(((long)x.high<<32)|x.low));}return ids;
   }
   throw new IOException("占用状态正在变化，请重试。");
  }finally{RmEndSession(session);}
 }
}
public partial class Shell{
 HashSet<string> owners;string ownedFile="";int fileReturn;
 void FindOwners(){
  var z=Selected();if(!IsFileRow(z))throw new Exception("请选择具体文件");
  string file=z.Path;int back=page;
  Run(w=>FileOwners.Query(file),list=>{
   if(list.Count==0){Status("Windows 暂未报告占用程序。权限、文件属性也可能阻止操作。");return;}
   owners=list;fileReturn=back;ownedFile=file;Go(6);
  });
 }
 List<Row> FilterOwners(List<Row> all)=>owners==null?all:all.Where(p=>owners.Contains(p.Key+"-"+p.Extra)).ToList();
 void OwnerBar(){
  if(owners==null)return;
  var dp=new DockPanel{Margin=M(0,0,0,9)};
  Place(dp,Btn("返回文件",()=>Go(fileReturn),3),Dock.Right);
  Place(dp,Btn("查看全部进程",()=>{owners=null;Go(6);},2),Dock.Right);
  var tag=T("占用查询    ·    "+Path.GetFileName(ownedFile),13,"teal");tag.ToolTip=ownedFile;tag.TextTrimming=TextTrimming.CharacterEllipsis;dp.Children.Add(tag);Top(dp);
  Status("已按查询时的进程身份筛选。占用可能变化，结束任务前请保存工作。");
 }
}
