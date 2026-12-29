using System;
using System.Runtime.InteropServices;
using System.IO;
using System.ComponentModel;
using System.Security.Principal;
using System.Diagnostics;
public static class DesktopSession{
 public static bool Requested(string[] args,bool admin,bool setting){
 return !admin&&setting&&args.Length==0;
 }
 public static bool Declined;
 public static bool Start(string[] args){
 if(args.Length>0||C.Admin)return false;
 var opt=C.Opt;
 if(opt.AIEnabled&&string.IsNullOrEmpty(opt.AIAnchor))AI.Schedule(opt,DateTime.Now,false);
 if(!Requested(args,false,opt.RequestAdmin))return false;
 try{C.Launch(C.Bin,"--admin",true);}
 catch(Win32Exception ex){Declined=true;C.Log("权限","以普通权限继续",ex.Message);return false;}
 if(opt.Tray)try{Resident.Start();}catch(Exception e){C.Log("守护",e.Message);}
 return true;
 }
 // File recovery and transfer should never write as an elevated identity.
 [DllImport("advapi32.dll",SetLastError=true)]static extern bool GetTokenInformation(IntPtr token,int type,out IntPtr info,int n,out int needed);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 public static void Ordinary(Action work){
 if(!C.Admin){work();return;}
 using(var elevated=WindowsIdentity.GetCurrent()){
 IntPtr limited;
 if(!GetTokenInformation(elevated.Token,19,out limited,IntPtr.Size,out _)||limited==IntPtr.Zero)
 throw new Exception("当前账户未提供普通权限令牌。请用普通模式进行文件恢复或迁移。");
 try{using(var id=new WindowsIdentity(limited)){
 if(id.User!=elevated.User||new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator))throw new Exception("无法确认普通用户身份。");
 using(var scope=id.Impersonate()){if(C.Admin)throw new Exception("无法降低文件恢复权限");work();}}}
 finally{CloseHandle(limited);}}
 }
}
