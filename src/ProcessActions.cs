using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;

public static class AppProcess{
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool IsProcessCritical(IntPtr handle,out bool value);
 [DllImport("advapi32.dll",SetLastError=true)]static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr result);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 static bool Own(Process app){
 if(!OpenProcessToken(app.Handle,8,out var token))return false;
 try{using(var id=new WindowsIdentity(token))using(var user=WindowsIdentity.GetCurrent())return id.User==user.User;}
 finally{CloseHandle(token);}}
 public static bool Reserved(string path){
 if(!C.Local(path)||C.Core(path)||C.Eq(path,Resident.TrayPath))return true;
 var name=Path.GetFileName(path).ToLowerInvariant();
 if(WindowWatch.Protected(new WinRow{Path=path,Note=name,Title=""}))return true;
 var s=path.ToLowerInvariant();
 return new[]{"windows defender","microsoft defender","microsoft security","windowsapps\\microsoft.windows.","huorong","火绒","360safe","360sd","360security","kingsoft antivirus","kaspersky","malwarebytes","eset security","bitdefender","mcafee","avast","sophos","crowdstrike","symantec","sentinelone"}.Any(s.Contains)
 ||new[]{"csrss.exe","services.exe","lsass.exe","wininit.exe","explorer.exe","smss.exe","svchost.exe","taskmgr.exe","dwm.exe","audiodg.exe","winlogon.exe","userinit.exe","清晏.exe","清晏守护.exe"}.Contains(name);
 }
 public static string Reason(Row r){
 if(r==null||!int.TryParse(r.Key,out var pid)||pid<=4||string.IsNullOrEmpty(r.Extra)||r.Extra=="0")return "无法核对进程身份";
 if(pid==Process.GetCurrentProcess().Id||Reserved(r.Path))return "系统、安全组件或清晏自身不提供结束操作";
 return "";}
 static Process Verified(Row row){
 string reason=Reason(row);if(reason!="")throw new Exception(reason);
 int pid=int.Parse(row.Key);
 var p=Process.GetProcessById(pid);
 try{
 IntPtr handle=p.Handle;
 using(var me=Process.GetCurrentProcess()){
 if(p.HasExited||me.SessionId!=p.SessionId||!Own(p))throw new Exception("只能结束当前登录用户本次会话的应用");
 if(p.StartTime.ToFileTimeUtc().ToString()!=row.Extra||!C.Eq(p.MainModule.FileName,row.Path))throw new Exception("进程已经重新启动，请刷新后重新选择");
 if(!IsProcessCritical(handle,out bool critical)||critical)throw new Exception("关键进程或系统未能确认状态，不可结束");}
 return p;
 }catch{p.Dispose();throw;}}
 internal static bool CanClose(Row row){
 try{using(var app=Verified(row))return !app.HasExited;}catch{return false;}}
 public static string Stop(Row snapshot,bool force){
 using(var app=Verified(snapshot)){
 if(!force){if(!app.CloseMainWindow())throw new Exception("没有可关闭的主窗口。确需停止后台任务时可选择“强制结束”。");
 if(!app.WaitForExit(1800)){C.Log("进程管理","已请求正常关闭",snapshot.Name+"   "+snapshot.Kind);return "已发送关闭请求，程序可能正在等待保存。";}}
 else{app.Kill();if(!app.WaitForExit(4000))throw new Exception("未确认进程已经退出，请刷新复核");}
 string msg=(force?"已强制结束  ":"已关闭  ")+snapshot.Name+"   "+snapshot.Kind;C.Log("进程管理",msg,snapshot.Path);return msg;}
 }
}
public partial class Shell{
 bool processDialog;
 void StopApp(bool force){
 var rows=ChosenRows();
 ExecutePlan(job=>{
  var plan=new Plan{Title=force?"强制结束进程":"正常关闭程序",Explanation=force?"未保存的工作会丢失。将逐一核对进程身份。":"应用可能等待你保存文件。",Confirm=force?"强制结束":"请求关闭"};
  foreach(var row in rows){
   var reason=AppProcess.Reason(row);
   if(reason!=""){plan.Skip(row.Name+"    "+row.Kind,reason);continue;}
   plan.Add(row.Name+"    "+row.Kind,row.Path,w=>AppProcess.Stop(row,force));
  }
  return plan;
 },report=>Run(w=>Machine.Procs(),all=>{cachedProcs=all;source=FilterOwners(all);Query();Status(report.Summary);}));
 }
}
