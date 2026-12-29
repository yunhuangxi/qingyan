using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;
public partial class Files{
 public sealed class Removal {
  internal sealed class Node{
   public string Path,Id;public long Time,Size;public uint Attr;public bool Dir=>(Attr&16)!=0;
   public List<Node> Children;public bool Keep,Skip,Busy;
  }
  internal Node Root;
  internal bool Denied;
  public string Target=>Root.Path;
  public int FileCount,DirectoryCount,ReadOnlyCount; public long Bytes;
  public List<string> Preview=new List<string>(),Reasons=new List<string>();public string FirstBlockedFile;public int Skipped,RemovableDirectories,RemovedDirectories;public long RemovedBytes;public int RemovedFiles;
  public bool CanRemove=>FileCount+RemovableDirectories>0;
  public string Amount=>Bytes>0?C.Fmt(Bytes):FileCount>0?"仅空文件":RemovableDirectories>0?"仅空目录":"没有可删除的内容";
  public string Outcome{
   get{
    if(RemovedFiles+RemovedDirectories==0)return Skipped>0?"未删除，"+Skipped+" 项被占用或无法处理":"未删除任何内容";
    return "已删除 "+RemovedFiles.ToString("N0")+" 个文件、"+RemovedDirectories.ToString("N0")+" 个文件夹"+
     (RemovedBytes>0?" · 文件大小 "+C.Fmt(RemovedBytes):RemovedFiles>0?" · 仅空文件":" · 仅空目录")+(Skipped>0?" · 跳过 "+Skipped+" 项":"");
   }
  }
  public string Summary=>"只处理下方明确指定的文件夹及所有子项，不使用列表中的勾选。\n\n"+Target+
    "\n\n"+FileCount.ToString("N0")+" 个文件    "+DirectoryCount.ToString("N0")+" 个文件夹    "+Amount+"    只读 "+ReadOnlyCount+" 项"+
    "\n\n将直接永久删除，包括隐藏文件和只读项。不进回收站或恢复区。应用若尚未卸载，可能无法启动。"+
    "\n\n"+string.Join("\n",Preview)+(FileCount+DirectoryCount>Preview.Count+1?"\n… 仅预览前 "+Preview.Count+" 项":"");
 }
 [StructLayout(LayoutKind.Sequential)]struct BasicInfo{public long create,access,write,change;public uint attrs;}
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetFileInformationByHandle(SafeFileHandle h,int kind,ref BasicInfo info,int size);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetFileInformationByHandle(SafeFileHandle h,int kind,ref int info,int size);
 [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]static extern uint GetFinalPathNameByHandle(SafeFileHandle h,StringBuilder path,uint length,uint flags);
 static readonly string[] criticalRoots={@"\windows\",@"\windows.old\",@"\boot\",@"\$boot\",@"\$recycle.bin\",@"\system volume information\",@"\recovery\",@"\efi\",@"\windowsapps\",@"\msocache\",@"\programdata\microsoft\",@"\programdata\package cache\",@"\common files\",@"\windows kits\",@"\windows nt\",@"\windows defender", @"\microsoft defender", @"\windows security", @"\microsoft\windows\", @"\appdata\local\packages\",@"\microsoft\credentials\",@"\microsoft\protect\",@"\microsoft\crypto\",@"\microsoft\vault\",@"\.ssh\",@"\.gnupg\",@"\.aws\",@"\.kube\",@"\onedrive\",@"\onedrive - ",@"\dropbox\",@"\icloud", @"\synologydrive\",@"\百度网盘\",@"\huorong",@"\火绒",@"\360safe",@"\360security",@"\kaspersky",@"\bitdefender",@"\eset\",@"\malwarebytes",@"\mcafee",@"\avast",@"\crowdstrike",@"\sentinelone",@"\sophos",@"\symantec\"};
 static bool SameOrAbove(string target,string child)=>!string.IsNullOrWhiteSpace(child)&&C.Under(child,target);
 // Manual selection has a distinct policy. Never change ACLs or follow a junction.
 static readonly string systemPath=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
 static readonly string ownDirectory=Path.GetDirectoryName(C.Bin);
 static readonly string[] reserved={@"\boot\",@"\efi\",@"\system volume information\",@"\$recycle.bin\",@"\windows defender\",@"\microsoft defender\",@"\windows security\",@"\microsoft\credentials\",@"\microsoft\protect\",@"\microsoft\crypto\",@"\microsoft\vault\"};
 static readonly string[] systemRoots={"System32","SysWOW64","WinSxS","Installer","servicing","SystemApps","Boot","SystemResources","Fonts","assembly","Microsoft.NET","security","PolicyDefinitions","Registration","Resources","Provisioning","ServiceProfiles","System","SystemTemp"};
 static bool IsDiagnosticFile(string path){
  return Ends(path,"|.dmp|.mdmp|.etl|.tmp|.log|")&&Any(path.ToLowerInvariant(),@"\windows\temp\",@"\windows\livekernelreports\",@"\windows\minidump\",@"\windows\logs\",@"\windows\system32\logfiles\");
 }
 static string ManualBlock(string path,bool folder,uint attr){
  if(!C.Local(path)||path.Length<=3)return "请选择本机的具体文件或子目录";
  if((attr&0x4C5400)!=0)return "无法直接处理链接、加密或脱机项";
  if(C.Under(path,C.Root)||C.Under(path,ownDirectory))return "清晏自身或恢复区";
  var low=(path+@"\").ToLowerInvariant();
  if(Any(low,reserved))return "系统启动、凭据或安全组件";
  if(C.Under(path,systemPath)){
   string relative=path.Substring(systemPath.Length).TrimStart('\\');
   if(relative.Length==0)return "Windows 根目录";
   bool diagnostic=!folder&&IsDiagnosticFile(path)||folder&&relative.StartsWith(@"System32\LogFiles\",StringComparison.OrdinalIgnoreCase);
   if(!diagnostic&&systemRoots.Contains(relative.Split('\\')[0],StringComparer.OrdinalIgnoreCase)||
     folder&&!relative.Contains("\\")||!folder&&Ends(path,"|.exe|.dll|.ocx|.mui|.cat|.manifest|")&&!relative.StartsWith(@"Temp\",StringComparison.OrdinalIgnoreCase))return "Windows 运行组件";
  }
  if(!folder&&(Ends(path,"|.sys|.efi|.drv|.pfx|.kdbx|.key|.pem|.wallet|")||low.EndsWith(@"\recovery\customizations\usmt.ppkg\")))return "系统管理或敏感文件";
  if((attr&4)!=0&&(folder||!IsDiagnosticFile(path)))return "Windows 系统属性文件";
  return "";
 }
 public static string ManualReason(Item item,Options opt){
  if(Excluded(item.P,opt))return "你在偏好设置中保护了此位置";
  return ManualBlock(item.P,false,item.Attr);
 }
 public static string SelectionId(Item f)=>SelectionId(f,null);
 // One worker, one selection only. Never used by a write or removal path.
 internal static string SelectionId(Item f,HashSet<string> checkedParents){
  if(checkedParents==null)Guard(f.P);
  else{
   var parent=f.P.Substring(0,f.P.LastIndexOf('\\')+1);
   if(!checkedParents.Contains(parent)){
    Guard(f.P,false);
    if(checkedParents.Count>=4096)checkedParents.Clear();
    checkedParents.Add(parent);
   }
   // InspectNode checks the leaf, final path, attributes and hard-link count by handle.
   if(!C.Local(f.P)||f.P.IndexOfAny(invalidLeaf,parent.Length)>=0)throw new IOException("路径无效");
  }
  using(InspectNode(f.P,false,false,false,f.Attr,out var meta)){
   if((((long)meta.hi<<32)|meta.lo)!=f.S||(((long)meta.w2<<32)|meta.w1)!=f.Stamp)
    throw new IOException("文件已变化，请重新扫描");
   return meta.ID;
  }
 }
 static readonly char[] invalidLeaf={'*','?','/','"','\0'};
 static void FolderBoundary(string p,Options o,bool manual=false){
 if(p.Length<=3||!C.Local(p))throw new Exception("不允许选择磁盘根目录");
 var drive=new DriveInfo(p.Substring(0,3));if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)throw new Exception("请选择本地磁盘或移动盘的文件夹");
 var special=new[]{Environment.SpecialFolder.UserProfile,Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.MyPictures,Environment.SpecialFolder.MyVideos,Environment.SpecialFolder.MyMusic,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.CommonDocuments,Environment.SpecialFolder.Windows};
 var own=Path.GetDirectoryName(C.Bin);
 if(special.Any(x=>SameOrAbove(p,Environment.GetFolderPath(x)))||SameOrAbove(p,own)||C.Under(p,own)||SameOrAbove(p,C.Root)||C.Under(p,C.Root)||!manual&&C.Core(p))throw new Exception("不能整目录移除系统、个人资料的根目录或清晏自身");
 string[] seg=p.Substring(3).Split('\\');string first=seg[0].ToLowerInvariant();
 if((first=="users"&&(seg.Length<3||!manual&&!C.Under(p,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))))||
 (seg.Length==1&&new[]{"program files","program files (x86)","programdata","users","documents and settings"}.Contains(first)))throw new Exception("请选择本人账户的具体子目录，不可删除共享根目录");
 if(new[]{"desktop","documents","downloads","videos","music","pictures","appdata","public","temp","local","roaming","locallow","local settings","programs","packages"}.Contains(seg.Last().ToLowerInvariant())&&seg.Length<=4&&first=="users")throw new Exception("请进入此目录后指定具体子文件夹");
 if((o.Exclusions??"").Split('|','\n',';').Select(x=>x.Trim()).Any(x=>x!=""&&(C.Under(p,x)||C.Under(x,p))))throw new Exception("包含偏好设置中指定的保护目录");
 if(new[]{".codex",".claude",".gemini"}.Any(name=>C.Eq(p,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),name))))throw new Exception("请指定工具内的具体子目录，不能移除整个账户配置。");
 if(!manual&&Any((p+@"\").ToLowerInvariant(),criticalRoots))throw new Exception("此位置属于系统、凭据、安全软件、同步或受保护数据目录");
 }
 static SafeFileHandle InspectNode(string p,bool write,bool locked,bool directory,uint attr,out FileInfoN meta){
 uint mask=!directory&&IsDiagnosticFile(p)?0x4C5400u:0x4C5404u;
 if(p.Length>32000||p.EndsWith(" ")||p.EndsWith(".")||p.Substring(2).Contains(":")||(attr&mask)!=0)
 throw new IOException("目录包含系统属性、链接、加密、脱机或特殊项，未处理 · "+p);
 uint access=0x80u|(write?0x10000u:0u)|((attr&1)!=0&&write?256u:0u);
 var h=CreateFile(Long(p),access,locked?3u:7u,IntPtr.Zero,3,0x02200000u,IntPtr.Zero);
 if(h.IsInvalid){int err=Marshal.GetLastWin32Error();h.Dispose();throw Access.Failure(err,p);}
 try{
 if(!GetFileInformationByHandle(h,out meta)||directory!=((meta.a&16)!=0)||(meta.a&mask)!=0||!directory&&meta.nlink!=1)throw new IOException("文件属性、链接数或目录类型不符合要求 · "+p);
 var concrete=new StringBuilder(p.Length+24);uint size=GetFinalPathNameByHandle(h,concrete,(uint)concrete.Capacity,0);
 if(size==0||size>=concrete.Capacity||!C.Eq(concrete.ToString(),Long(p)))throw new IOException("路径别名或目标变化，请使用真实本地路径 · "+p);
 return h;
 }catch{h.Dispose();throw;}
 }
 static IEnumerable<Find> Children(string p){
 Find d;var h=FindFirstFileEx(Long(p+@"\*"),1,out d,0,IntPtr.Zero,2);
 if(h==new IntPtr(-1)){int err=Marshal.GetLastWin32Error();if(err==2)yield break;throw Access.Failure(err,p);}
 try{do{if(d.name!="."&&d.name!="..")yield return d;}while(FindNextFile(h,out d));int end=Marshal.GetLastWin32Error();if(end!=18)throw Access.Failure(end,p);}
 finally{FindClose(h);}}
 public static Removal PreviewRemoval(string raw,Options o,Work w,bool allowFile=false,bool partial=false,bool resolveBusy=false)=>ReadTree(raw,o,w,allowFile,partial,false,resolveBusy);
 static Removal ReadTree(string raw,Options o,Work w,bool allowFile,bool partial,bool inventory,bool resolveBusy=false){
 var p=Normalize(raw);FolderBoundary(p,o,!inventory);Guard(p);var plan=new Removal();
 var attr=GetFileAttributes(Long(p));if(attr==uint.MaxValue)throw Access.Failure(Marshal.GetLastWin32Error(),p);
 if(!allowFile&&(attr&16)==0)throw new IOException("请指定一个存在的文件夹");
 Removal.Node collect(string path,uint a,int depth){
 w.Check();if(depth>255)throw new IOException("嵌套层级过多，已停止");
 bool dir=(a&16)!=0;
 var blockedBy=ManualBlock(path,dir,a);if(blockedBy!="")throw new IOException(blockedBy+" · "+path);
 bool busyFile=false;
 SafeFileHandle inspect(out FileInfoN info){
  try{return InspectNode(path,!inventory,true,dir,a,out info);}
  catch(FileInUseException)when(!dir&&resolveBusy&&!inventory){
   busyFile=true;return InspectNode(path,false,false,false,a,out info);
  }
 }
 using(var h=inspect(out var meta)){
 var n=new Removal.Node{Busy=busyFile,Path=path,Id=meta.ID,Attr=meta.a,Time=((long)meta.w2<<32)|meta.w1,Size=dir?0:((long)meta.hi<<32)|meta.lo};
 if((meta.a&1)!=0)plan.ReadOnlyCount++;
 if(depth>0&&plan.Preview.Count<80)plan.Preview.Add((dir?"[目录]  ":C.Fmt(n.Size)+"    ")+path.Substring(p.Length+1));
 if(dir){plan.DirectoryCount++;n.Children=new List<Removal.Node>();foreach(var child in Children(path)){
 var cpath=path+@"\"+child.name;Removal.Node part;
 var before=plan.Bytes;int fc=plan.FileCount,dc=plan.DirectoryCount,rd=plan.RemovableDirectories;
 try{part=collect(cpath,child.attr,depth+1);}
 catch(OperationCanceledException){throw;}
 catch(Exception ex)when(partial&&(ex is IOException||ex is Win32Exception||ex is UnauthorizedAccessException)){
  plan.Denied|=Access.Denied(ex);
  plan.Bytes=before;plan.FileCount=fc;plan.DirectoryCount=dc;plan.RemovableDirectories=rd;
  part=new Removal.Node{Path=cpath,Attr=child.attr,Keep=true,Skip=true};plan.Skipped++;
  if(plan.FirstBlockedFile==null&&(child.attr&0x4C1410)==0)plan.FirstBlockedFile=cpath;
  if(plan.Reasons.Count<6){string reason=C.Human(ex);plan.Reasons.Add(reason.Contains(cpath)?reason:cpath+"   "+reason);}
 }
 if(part.Keep)n.Keep=true;n.Children.Add(part);
 }if(!n.Keep)plan.RemovableDirectories++;}
 else{plan.FileCount++;plan.Bytes+=n.Size;if((plan.FileCount&127)==0)w.Info="核对目标、占用和文件权限    "+plan.FileCount.ToString("N0")+" 个文件";}
 return n;}}
 plan.Root=collect(p,attr,0);return plan;
 }
 public static string DeleteReviewed(Removal plan,Options o,Work w,Action<string> done=null){
 if(plan==null||plan.Root==null)throw new Exception("缺少删除范围");int files=0,folders=0;
 void pass(Removal.Node n,bool commit){
 w.Check();if(n.Skip)return;using(var h=InspectNode(n.Path,true,true,n.Dir,n.Attr,out var meta)){
 if(meta.ID!=n.Id||meta.a!=n.Attr||(!n.Dir&&(((long)meta.hi<<32|meta.lo)!=n.Size||((long)meta.w2<<32|meta.w1)!=n.Time)))throw new IOException("预览后项目已变化，已停止 · "+n.Path);
 if(n.Dir){var current=new HashSet<string>(Children(n.Path).Select(f=>n.Path+@"\"+f.name),StringComparer.Ordinal);
 if(current.Count!=n.Children.Count||n.Children.Any(c=>!current.Contains(c.Path)))throw new IOException("目录内容已变化，请重新预览 · "+n.Path);
 foreach(var c in n.Children)pass(c,commit);}
 if(!commit||n.Keep)return;
 bool ro=(meta.a&1)!=0;
 void basic(uint flags){var b=new BasicInfo{attrs=flags==0?128u:flags};if(!SetFileInformationByHandle(h,0,ref b,Marshal.SizeOf(typeof(BasicInfo))))throw new Win32Exception(Marshal.GetLastWin32Error());}
 if(ro)basic(meta.a&~(1u|16u));int yes=1;
 if(!SetFileInformationByHandle(h,4,ref yes,4)){int err=Marshal.GetLastWin32Error();if(ro)basic(meta.a&~16u);throw Access.Failure(err,n.Path);}
 done?.Invoke(n.Path);if(n.Dir){folders++;plan.RemovedDirectories++;}else{files++;plan.RemovedFiles++;plan.RemovedBytes+=n.Size;}if((files&63)==0)w.Info="正在直接删除   "+files+" / "+plan.FileCount;
 }}
 FolderBoundary(plan.Target,o,true);Guard(plan.Target);if(!plan.CanRemove)return plan.Outcome;w.Info="删除前复核完整范围…";pass(plan.Root,false);
 try{pass(plan.Root,true);var message=plan.Outcome;C.Log("文件夹删除",message,plan.Target);if(plan.Skipped>0)C.Log("跳过原因",string.Join("  /  ",plan.Reasons),plan.Target);return message;}
 catch(Exception e){plan.Denied|=Access.Denied(e);var msg="已处理 "+files+" 个文件、"+folders+" 个文件夹，剩余项已停止。"+Access.Describe(e);C.Log("文件夹操作中断",msg,plan.Target);return msg;}
 }
}
public partial class Shell{
 void PickFolderForRemoval(){var p=Folder("请选择要直接删除的具体文件夹。会先检查内容并显示预览。");if(p!="")PlanFolder(p);}
 void PlanFolder(string p){DeleteTargets(new[]{p},true,resolveBusy:true);}
}
