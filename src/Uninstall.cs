using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Security.Principal;
using Microsoft.Win32;

public static partial class Programs{
 // Retain only a fingerprint on a grid row. Never treat text from a grid,
 // exported manifest, backup or IPC message as a command line.
 internal static string CommandId(RegistryKey k)=>C.Hash(C.Js(new[]{Read(k,"DisplayName"),Read(k,"DisplayVersion"),Read(k,"Publisher"),
  Read(k,"WindowsInstaller"),Read(k,"InstallLocation"),Read(k,"DisplayIcon"),Read(k,"UninstallString"),Read(k,"QuietUninstallString"),
  Read(k,"SystemComponent"),Read(k,"NoRemove"),Read(k,"ParentKeyName"),Read(k,"ReleaseType")}));
 internal sealed class Uninstaller{
  public string File,Arguments,Id,Mode;
  public bool Limited,Msi;
  public string Description=>Mode+"    ·    "+File+(Limited?"    ·    普通权限":"");
 }
 static RegistryKey Registration(Row app,out bool machine){
  var id=(app.AppIdentity??"").Split(new[]{'|'},3);
  machine=false;
  if(id.Length!=3||id[2]!=app.Key||string.IsNullOrWhiteSpace(app.Key)||app.Key.IndexOfAny(new[]{'\\','/','\0'})>=0)
   throw new InvalidOperationException("无效的安装登记");
  foreach(var hive in AppRegistry.Hives)foreach(var view in AppRegistry.Views){
   if(hive.ToString()!=id[0]||view.ToString()!=id[1])continue;
   machine=hive==RegistryHive.LocalMachine;
   using(var root=RegistryKey.OpenBaseKey(hive,view))return root.OpenSubKey(AppRegistry.Uninstall+app.Key);
  }
  throw new InvalidOperationException("无法核对安装来源");
 }
 static readonly Regex directExe=new Regex(@"^(?:""([^""]+\.exe)""|([^\s""]+\.exe))(?:\s+(.*))?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex remover=new Regex(@"^(?:[a-z0-9_. -]*unins(?:tall(?:er)?)?[a-z0-9_. -]*|unwise|uninst|remove|maintenancetool|uninstall[^\x00-\x1f]*)\.exe$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex maintenance=new Regex(@"(?:^|\s)[/-]{1,2}(?:uninstall|remove|uninst)(?:\s|$|=)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static bool InProgramFiles(string file)=>new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}
  .Select(x=>Environment.GetFolderPath(x)).Any(dir=>!string.IsNullOrEmpty(dir)&&C.Under(file,dir));
 static Uninstaller ExePlan(Row app,string value,bool quiet,bool machine){
  if(value==""||value.Any(c=>c=='\r'||c=='\n'||c=='\0'))return null;
  var m=directExe.Match(Environment.ExpandEnvironmentVariables(value.Trim()));if(!m.Success)return null;
  string p=Absolute(m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value),args=m.Groups[3].Value.Trim();
  if(!C.Local(p)||C.Core(p)||!File.Exists(p)||C.Under(p,C.Root)||C.Under(p,Path.GetDirectoryName(C.Bin)))return null;
  string name=Path.GetFileName(p);
  if(!remover.IsMatch(name)&&!(maintenance.IsMatch(args)&&Regex.IsMatch(name,@"^(?:setup|update|installer|maintenancetool|[a-z0-9_. -]+setup)\.exe$",RegexOptions.IgnoreCase)))return null;
  if(!string.IsNullOrEmpty(app.InstallLocation)&&!C.Under(p,app.InstallLocation)&&!C.Eq(app.RemoveExe,p))return null;
  // Skip ambiguous helpers instead of passing registry text to a shell.
  if(args.Length>4096||args.Any(char.IsControl)||args.Count(c=>c=='"')%2!=0)return null;
  Files.Guard(p);var stat=new FileInfo(p);
  var file=new Item{P=p,S=stat.Length,Attr=(uint)stat.Attributes,Stamp=stat.LastWriteTimeUtc.ToFileTimeUtc()};
  return new Uninstaller{File=p,Arguments=args,Id=Files.SelectionId(file)+"|"+file.S+"|"+file.Stamp,Mode=quiet?"厂商静默卸载":"厂商卸载器，可能需要交互",
   Limited=!machine||!InProgramFiles(p)};
 }
 internal static Uninstaller PrepareUninstall(Row app){
  using(var key=Registration(app,out bool machine)){
   if(key==null||CommandId(key)!=app.RegisteredCommandId||Read(key,"DisplayName").Trim()!=app.Name)
    throw new InvalidOperationException("安装登记已变化，请刷新");
   if(Read(key,"NoRemove")=="1"||Read(key,"SystemComponent")=="1"||Read(key,"ParentKeyName")!=""||Read(key,"ReleaseType")!="")
    throw new InvalidOperationException("系统组件、更新或禁止移除的登记");
   if(Read(key,"WindowsInstaller")=="1"&&Guid.TryParseExact(app.Key,"B",out var product)){
    return new Uninstaller{File=C.Sys("msiexec.exe"),Arguments="/x "+product.ToString("B")+" /qn /norestart",Id=app.RegisteredCommandId,
     Limited=!machine,Mode="Windows Installer 静默卸载，禁止自动重启",Msi=true};
   }
   var plan=ExePlan(app,Read(key,"QuietUninstallString"),true,machine)??ExePlan(app,Read(key,"UninstallString"),false,machine);
   if(plan==null)throw new InvalidOperationException("缺少可核实的直接卸载器。请从 Windows 已安装的应用处理。");
   return plan;
  }
 }
 internal enum ExitState{Unconfirmed,Removed,StillRegistered}
 internal static string Uninstall(Row app,Uninstaller old,Work w)=>Uninstall(app,old,w,out _);
 internal static string Uninstall(Row app,Uninstaller old,Work w,out ExitState state){
  state=ExitState.Unconfirmed;
  var plan=PrepareUninstall(app);
  if(plan.Id!=old.Id||plan.File!=old.File||plan.Arguments!=old.Arguments||plan.Limited!=old.Limited)throw new IOException("卸载器已变化");
  w.Check();
  int code;
  if(C.Admin&&plan.Limited)code=OrdinaryUninstall.Run(plan,w);
  else{
   var start=new ProcessStartInfo(plan.File,plan.Arguments){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(plan.File)};
   using(var p=Process.Start(start)){
    while(!p.WaitForExit(300))if(w.Stop)return "待复查 · 已停止后续任务，当前卸载器仍在运行";
    code=p.ExitCode;
   }
  }
  if(w.Stop&&code==int.MinValue)return "待复查 · 已停止后续任务，当前卸载器仍在运行";
  if(code==1602)throw new IOException("已取消卸载");
  if(code!=0&&code!=3010&&code!=1641)throw new IOException("卸载器返回 "+code);
  for(int i=0;i<5;i++){
   using(var key=Registration(app,out _)){
    if(key==null){
     if(code==0)state=ExitState.Removed;
     return code==0?"卸载登记已移除":"卸载登记已移除，请重启后复查";
    }
    if(CommandId(key)!=app.RegisteredCommandId)break;
   }
   if(w.Stop)break;
   System.Threading.Thread.Sleep(180);
  }
  if(code==0&&!w.Stop)state=ExitState.StillRegistered;
  return code==0?"待复查 · 卸载器已退出，登记仍存在或已更新":"待复查 · 需要重启";
 }
}

// An elevated process must never run a per-user registration with its own token.
// This path only launches the reviewed program with the SAME user's limited token.
internal static class OrdinaryUninstall{
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Startup{
  public int cb;public IntPtr reserved,desktop,title;public int x,y,cx,cy,charsX,charsY,fill,flags;public short show,bytes;public IntPtr pointer,input,output,error;
 }
 [StructLayout(LayoutKind.Sequential)]struct Child{public IntPtr process,thread;public int pid,tid;}
 [DllImport("advapi32.dll",SetLastError=true)]static extern bool GetTokenInformation(IntPtr token,int type,out IntPtr info,int n,out int needed);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
 static extern bool CreateProcessWithTokenW(IntPtr token,int logon,string path,StringBuilder command,int flags,IntPtr environment,string folder,ref Startup startup,out Child child);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 [DllImport("kernel32.dll",SetLastError=true)]static extern uint WaitForSingleObject(IntPtr handle,uint wait);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetExitCodeProcess(IntPtr handle,out int exit);
 internal static int Run(Programs.Uninstaller item,Work job){
  using(var user=WindowsIdentity.GetCurrent()){
   if(!item.Limited||!GetTokenInformation(user.Token,19,out var token,IntPtr.Size,out _)||token==IntPtr.Zero)
    throw new InvalidOperationException("没有普通权限令牌，请使用普通窗口卸载此项");
   try{
    using(var limited=new WindowsIdentity(token)){
     if(user.User!=limited.User||new WindowsPrincipal(limited).IsInRole(WindowsBuiltInRole.Administrator))throw new InvalidOperationException("普通身份核验失败");
     var startup=new Startup{cb=Marshal.SizeOf(typeof(Startup))};
     var line=new StringBuilder(C.Quote(item.File)+" "+item.Arguments);
     if(!CreateProcessWithTokenW(token,0,item.File,line,0,IntPtr.Zero,Path.GetDirectoryName(item.File),ref startup,out var child))throw new Win32Exception(Marshal.GetLastWin32Error());
     CloseHandle(child.thread);
     try{
      uint result;
      while((result=WaitForSingleObject(child.process,300))==258)if(job.Stop)return int.MinValue;
      if(result!=0||!GetExitCodeProcess(child.process,out int code))throw new Win32Exception(Marshal.GetLastWin32Error());
      return code;
     }finally{CloseHandle(child.process);}
    }
   }finally{CloseHandle(token);}
  }
 }
}
