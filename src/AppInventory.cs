using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

public sealed class AppEntry:Row{
 internal RegistryHive Hive;
 internal RegistryView View;
 internal string Checksum,BackupId,Role,Company;
 public bool Machine=>Hive==RegistryHive.LocalMachine;
 public bool Backup=>!string.IsNullOrEmpty(BackupId);
 public bool Removable=>!Backup&&!string.IsNullOrEmpty(Checksum);
 public string RegistryPath=>(Machine?"HKLM":"HKCU")+"    "+(View==RegistryView.Registry64?"64":"32")+" 位视图\n"+AppRegistry.Relative(this);
}
public sealed class AppInventory{
 public readonly List<Row> Installed=new List<Row>();
 public readonly List<Row> Unverified=new List<Row>();
 public readonly List<AppEntry> Stale=new List<AppEntry>();
 public int Errors;
}
public static partial class Programs{
 static string Read(RegistryKey k,string value)=>C.Text(k.GetValue(value,null,RegistryValueOptions.DoNotExpandEnvironmentNames));
 static string Absolute(string input){
  try{
   string p=Environment.ExpandEnvironmentVariables(input.Trim().Trim('"'));
   if(!C.Local(p)||p.Length>=248||p.Contains("/")||p.IndexOfAny(Path.GetInvalidPathChars())>=0||p.IndexOfAny(new[]{'*','?','%'})!=-1)return "";
   p=p.TrimEnd('\\');if(p.Length<=3||!C.Eq(Path.GetFullPath(p),p))return "";
   return p;
  }catch{return "";}
 }
 static string ImagePath(string val,bool icon){
  if(string.IsNullOrWhiteSpace(val))return "";
  var m=Regex.Match(val.Trim(),@"^(?:""([^""]+?\.exe)""|([^""]+?\.exe))"+(icon?@"(?:\s*,\s*-?\d+)?\s*$":@"(?:\s|$)"),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  return m.Success?Absolute(m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value):"";
 }
 enum Proof{Unknown,Missing,Exists}
 // A denied or disconnected location is never evidence of removal.
 static Proof Probe(string p,bool directory){
  if(string.IsNullOrEmpty(p))return Proof.Unknown;
  try{
   var drive=new DriveInfo(p.Substring(0,3));
   if(drive.DriveType!=DriveType.Fixed||!drive.IsReady)return Proof.Unknown;
   for(int start=3;start<p.Length;){
    int i=p.IndexOf('\\',start);bool last=i<0;if(last)i=p.Length;
    string part=p.Substring(0,i);if(part.EndsWith(".")||part.EndsWith(" "))return Proof.Unknown;
    uint attr=Files.GetFileAttributes(Files.Long(part));
    if(attr==uint.MaxValue){int err=Marshal.GetLastWin32Error();return err==2||err==3?Proof.Missing:Proof.Unknown;}
    if((attr&0x4C1400)!=0||((attr&16)!=0)!=(!last||directory))return Proof.Unknown;
    start=i+1;
   }return Proof.Exists;
  }catch{return Proof.Unknown;}
 }
 static bool CandidateDirectory(string path){
  return path!=null&&path.Length>3&&C.Local(path)&&!C.Core(path)&&!C.Eq(path,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))&&!C.Eq(path,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86))&&!C.Eq(path,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
 }
 public static bool IsMissingInstall(string rawLocation,string rawIcon,string rawRemove,string rawQuiet,bool installer,out string directory){
  string location=Absolute(rawLocation??""),icon=ImagePath(rawIcon,true),remove=ImagePath(rawRemove,false),quiet=ImagePath(rawQuiet,false);
  directory=location;
  if(location==""&&icon!=""&&CandidateDirectory(Path.GetDirectoryName(icon))&&Probe(icon,false)==Proof.Exists)directory=Path.GetDirectoryName(icon);
  if(installer||(!string.IsNullOrWhiteSpace(rawLocation)&&location=="")||(!string.IsNullOrWhiteSpace(rawIcon)&&icon=="")||(!string.IsNullOrWhiteSpace(rawRemove)&&remove=="")||(!string.IsNullOrWhiteSpace(rawQuiet)&&quiet==""))return false;
  if(remove=="")remove=quiet;if(remove==""||icon==""&&location=="")return false;
  string parent=Path.GetDirectoryName(remove);
  if(!CandidateDirectory(parent)||location!=""&&!C.Eq(location,parent))return false;
  if(icon!=""&&(C.Eq(icon,remove)||!C.Eq(Path.GetDirectoryName(icon),parent)))return false;
  if(quiet!=""&&!C.Eq(remove,quiet))return false;
  if(Probe(parent,true)!=Proof.Missing||Probe(remove,false)!=Proof.Missing||icon!=""&&Probe(icon,false)!=Proof.Missing)return false;
  directory=parent;return true;
 }
 internal static bool Orphan(RegistryKey k,out string path){
  return IsMissingInstall(Read(k,"InstallLocation"),Read(k,"DisplayIcon"),Read(k,"UninstallString"),Read(k,"QuietUninstallString"),
   Read(k,"WindowsInstaller")=="1"||Read(k,"SystemComponent")=="1"||Read(k,"ParentKeyName")!=""||Read(k,"ReleaseType")!=""||Read(k,"NoRemove")=="1",out path);
 }
 // Listing status is independent of the stricter registry removal proof in Orphan.
 static bool ClassifyRegistration(AppInventory inventory,Row row,bool removed,string ver,bool detail){
  var dir=row.InstallLocation;var icon=row.DisplayExe;var uninstall=row.RemoveExe;
  Proof folder=Probe(dir,true),binary=Probe(icon,false),removal=Probe(uninstall,false);
  bool appExe=C.Local(icon)&&!C.Core(icon)&&!C.Eq(icon,uninstall)&&
   !new[]{"msiexec.exe","rundll32.exe","cmd.exe","explorer.exe","setup.exe","update.exe","uninstall.exe"}.Contains(Path.GetFileName(icon),StringComparer.OrdinalIgnoreCase);
  if(appExe&&binary==Proof.Exists){
   if(folder!=Proof.Exists){
    row.HasInstallFolder=false;row.Path=CandidateDirectory(Path.GetDirectoryName(icon))?Path.GetDirectoryName(icon):"";
    row.More="已核对主程序，目录由图标路径推断。登记大小仅供参考。";}
   return true;
  }
  if(folder==Proof.Exists&&!(appExe&&binary==Proof.Missing&&removal==Proof.Missing))return true;
  if(folder==Proof.Missing||appExe&&binary==Proof.Missing&&folder!=Proof.Exists&&removal!=Proof.Exists||
     dir==""&&removal==Proof.Missing&&binary!=Proof.Exists&&!C.Core(uninstall)){
   if(detail){
    var where=dir!=""?dir:Path.GetDirectoryName(appExe?icon:uninstall);
    var lost=new AppEntry{Name=row.Name,Kind=removed?"目录已移除":"路径失效",Value=row.Kind,When=ver,
     Note=folder==Proof.Missing?"登记的安装目录已不存在":appExe?"登记的主程序已不存在":"登记的卸载程序已不存在",
     More="已从安装列表移出。当前证据不足以直接修改 Windows 卸载登记。",Path=where,Key=row.Key,
     Extra=row.Extra,AppIdentity=row.AppIdentity,InstallLocation=dir,DisplayExe=icon,RemoveExe=uninstall};
    inventory.Stale.Add(lost);}
   return false;
  }
  if(dir==""&&removal==Proof.Exists&&!C.Core(uninstall)&&CandidateDirectory(Path.GetDirectoryName(uninstall))){
   row.Path=Path.GetDirectoryName(uninstall);row.More="仅核实了卸载程序。该位置不作为整夹删除依据。";return true;}
  row.HasInstallFolder=false;row.Value="未核实";row.Size=0;
  row.More="缺少可核实的安装位置，或路径暂时无法读取。保留系统登记，未计入已安装。";
  inventory.Unverified.Add(row);return false;
 }
 public static AppInventory Inventory(bool detail=true){
  var data=new AppInventory();var removed=new HashSet<string>(C.Get<List<string>>("removed-software.json"));var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var hive in AppRegistry.Hives)foreach(var view in AppRegistry.Views){
   try{using(var h=RegistryKey.OpenBaseKey(hive,view))using(var root=h.OpenSubKey(AppRegistry.Uninstall.TrimEnd('\\'))){
    if(root==null)continue;
    foreach(var id in root.GetSubKeyNames())try{using(var k=root.OpenSubKey(id)){
     if(k==null)continue;string n=Read(k,"DisplayName").Split('\0')[0].Trim();if(n==""||Read(k,"SystemComponent")=="1")continue;
     string ver=Read(k,"DisplayVersion"),pub=Read(k,"Publisher"),date=Read(k,"InstallDate");
     string loc=Read(k,"InstallLocation").Trim('"');string path=Absolute(loc);
     string icon=ImagePath(Read(k,"DisplayIcon"),true),uninstaller=ImagePath(Read(k,"UninstallString"),false);
     if(uninstaller=="")uninstaller=ImagePath(Read(k,"QuietUninstallString"),false);
     string identity=hive+"|"+view+"|"+id;
     bool stale=false;
     try{stale=Orphan(k,out path);}catch{data.Errors++;}
     long size=0;long.TryParse(Read(k,"EstimatedSize"),out size);size=Math.Min(Math.Max(0,size),long.MaxValue/1024)*1024;
     string scope=hive==RegistryHive.CurrentUser?"当前用户":"本机软件";
     if(stale){
      if(!detail)continue;
      var row=new AppEntry{Name=n,Kind="目录已失效",Value=scope,When=ver,Note="卸载器和原目录已不存在",Path=path,Size=0,Key=id,Extra=pub,Hive=hive,View=view,AppIdentity=identity,DisplayExe=icon,RemoveExe=uninstaller,InstallLocation=Absolute(loc)};
      string reason;
      try{row.Checksum=AppRegistry.Fingerprint(k);reason="移除只清理卸载登记，不会删除文件。";}
      catch(Exception e){reason="仅供查看 · "+e.Message;row.Kind="只读记录";}
      if(!seen.Add("missing|"+hive+"|"+id+"|"+path+"|"+n+"|"+row.Checksum))continue;
      row.More=reason+"\n"+row.RegistryPath+"\n发行方  "+pub+"    原登记大小  "+(size==0?"未标明":C.Fmt(size))+"，未计入软件占用。";
      data.Stale.Add(row);continue;
     }
     if(!seen.Add("active|"+n+"|"+ver+"|"+path+"|"+icon+"|"+uninstaller))continue;
     string msg=path==""?"未登记可核实的目录。信息不足，暂保留此项。":loc==""?"通过应用图标路径定位目录。":"";
     var installed=new Row(n,scope,size>0?C.Fmt(size):"未标明",ver+"   "+pub,path,msg+"大小来自安装登记。可多选后批量卸载或删除安装目录。"){HasInstallFolder=path!=""&&C.Eq(path,Absolute(loc)),AppIdentity=identity,DisplayExe=icon,RemoveExe=uninstaller,InstallLocation=Absolute(loc),Size=size,When=date,Key=id,Extra=pub};
     installed.RegisteredCommandId=CommandId(k);
     int before=data.Stale.Count;
     if(ClassifyRegistration(data,installed,removed.Contains(DeletedKey(installed)),ver,detail))data.Installed.Add(installed);
     if(data.Stale.Count>before){var ghost=data.Stale[before];ghost.Hive=hive;ghost.View=view;}
    }}catch{data.Errors++;}
   }}catch{data.Errors++;}
  }
  data.Installed.Sort((a,b)=>string.Compare(a.Name,b.Name,StringComparison.CurrentCultureIgnoreCase));
  data.Stale.Sort((a,b)=>string.Compare(a.Name,b.Name,StringComparison.CurrentCultureIgnoreCase));
  return data;
 }
}
