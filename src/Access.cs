using System;
using System.IO;
using System.Windows.Controls;
using System.ComponentModel;
using System.Diagnostics;

internal sealed class FileInUseException:IOException{
 internal FileInUseException(string path):base("文件正在使用。可选择“强制删除”核对并关闭占用程序 · "+path){}
}
internal static class Access{
 internal static bool Denied(Exception ex){
  for(var e=ex;e!=null;e=e.InnerException){
   if(e is UnauthorizedAccessException)return true;
   int n=e is Win32Exception win?win.NativeErrorCode:
    ((uint)e.HResult>>16)==0x8007?(e.HResult&65535):0;
   if(n==5||n==740||n==1314)return true;
  }
  return false;
 }
 internal static string Explanation(bool admin)=>admin?
  "已是管理员，Windows 仍拒绝访问。可能受文件授权、系统保护或其他程序限制。":
  "Windows 拒绝当前账户访问。可在清晏中申请管理员权限。";
 internal static Exception Failure(int code,string path){
  if(code==5||code==740||code==1314)return new UnauthorizedAccessException(Explanation(C.Admin)+" · "+path);
  if(code==32||code==33)return new FileInUseException(path);
  string why=new Win32Exception(code).Message;
  return new IOException(why+" · "+path);
 }
 internal static string Describe(Exception ex){
  string msg=C.Human(ex);
  if(!Denied(ex)||msg.StartsWith("已是管理员")||msg.StartsWith("Windows 拒绝当前账户"))return msg;
  return Explanation(C.Admin)+" "+msg;
 }
 internal static ProcessStartInfo AdminStart(string args)=>new ProcessStartInfo{
  FileName=C.Bin,Arguments=args,WorkingDirectory=Path.GetDirectoryName(C.Bin),
  UseShellExecute=true,Verb="runas"
 };
}

public partial class Shell{
 Button AdminButton(){
  bool active=C.Admin;
  var b=Btn(active?"已获管理员权限":"申请管理员权限",OpenAdmin,active?2:3);
  b.Height=30;b.Padding=M(11,0,11,0);b.Margin=M(0);
  b.ToolTip=active?"此窗口已获授权。文件占用、访问控制和系统保护仍然生效。":
   "由 Windows 授权后打开管理员窗口。要处理现有勾选，可在删除时选择管理员重试。";
  b.Foreground=B(active?"gold":"teal");
  return b;
 }
 void OpenAdmin(){
  if(busy){Status("请先等待当前任务结束或取消任务。",true);return;}
  if(C.Admin){Status("此窗口已是管理员。请查看失败项的具体原因。");return;}
  try{
   using(var child=Process.Start(Access.AdminStart("--admin --page "+page))){
    if(child==null)throw new InvalidOperationException("Windows 没有打开管理员窗口。");
   }
   Status("已请求管理员窗口。当前窗口保留原有扫描和勾选。");
  }catch(Win32Exception e)when(e.NativeErrorCode==1223){
   Status("已取消 Windows 授权，当前窗口和勾选保持不变。");
  }
 }
}
