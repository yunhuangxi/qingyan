using System;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

// Only approved leaf types can be backed up or restored in the same hive and view.
// Parent paths are derived locally, never taken verbatim from a backup.
public static partial class AppRegistry{
 internal const string Uninstall=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\";
 const string Archive=@"SOFTWARE\Qingyan\UninstallBackups\v1";
 internal static readonly RegistryHive[] Hives={RegistryHive.LocalMachine,RegistryHive.CurrentUser};
 internal static readonly RegistryView[] Views=Environment.Is64BitOperatingSystem?new[]{RegistryView.Registry64,RegistryView.Registry32}:new[]{RegistryView.Registry32};
 public class Field{public string Name,Bytes;public int Kind;}
 public class Record{public string Leaf,When,Title,Publisher,Version,Role,Company,Target;public int View;public List<Field> Fields;}
 [DllImport("ktmw32.dll",SetLastError=true,CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern SafeFileHandle CreateTransaction(IntPtr attr,IntPtr unit,int options,int isolation,int flags,int timeout,string description);
 [DllImport("ktmw32.dll",SetLastError=true)]static extern bool CommitTransaction(SafeFileHandle transaction);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]static extern int RegOpenKeyTransactedW(IntPtr root,string path,int options,int access,out SafeRegistryHandle key,SafeFileHandle tx,IntPtr extra);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]static extern int RegCreateKeyTransactedW(IntPtr root,string path,int reserved,IntPtr cls,int options,int access,IntPtr auth,out SafeRegistryHandle key,out int action,SafeFileHandle tx,IntPtr extra);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]static extern int RegDeleteKeyTransactedW(IntPtr root,string path,int view,int spare,SafeFileHandle tx,IntPtr extra);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]static extern int RegQueryValueExW(SafeRegistryHandle key,string name,IntPtr reserved,out int type,[Out]byte[] data,ref int length);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]static extern int RegSetValueExW(SafeRegistryHandle key,string name,int reserved,int type,byte[] data,int length);
 static void Check(int err){if(err!=0)throw new Win32Exception(err);}
 static void Require(bool good,string text){if(!good)throw new InvalidOperationException(text);}
 static bool Leaf(string s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=255&&s!="."&&s!=".."&&s.IndexOfAny(new[]{'\\','/','\0'})<0&&!s.Any(char.IsControl);
 static bool Allowed(int kind)=>kind==0||kind==1||kind==2||kind==3||kind==4||kind==7||kind==11;
 static List<Field> Snapshot(RegistryKey k){
  Require(k.SubKeyCount==0&&k.ValueCount<=160,"含子项或结构复杂，已保留登记");
  var data=new List<Field>();int total=0;
  foreach(var n in k.GetValueNames().OrderBy(x=>x,StringComparer.Ordinal)){
   int bytes=0;Check(RegQueryValueExW(k.Handle,n,IntPtr.Zero,out int type,null,ref bytes));
   Require(Allowed(type)&&bytes>=0&&bytes<=262144&&n.Length<512,"存在不支持的值，已保留登记");
   total+=bytes;Require(total<=524288,"登记内容过大，已保留");
   var b=new byte[bytes];Check(RegQueryValueExW(k.Handle,n,IntPtr.Zero,out int actual,b,ref bytes));
   Require(type==actual&&bytes==b.Length,"登记读取期间发生变化");
   data.Add(new Field{Name=n,Kind=type,Bytes=Convert.ToBase64String(b)});
  }
  Require(k.SubKeyCount==0&&k.ValueCount==data.Count,"登记已变化，请刷新");
  return data;
 }
 internal static string Fingerprint(RegistryKey k)=>C.Hash(C.Js(Snapshot(k)));
 static RegistryKey Access(AppEntry row,SafeFileHandle tx,string path,bool create,bool fresh=false){
  var baseKey=new IntPtr((int)row.Hive);int rights=0x20019|(int)row.View;
  SafeRegistryHandle h;
  if(create){
   Check(RegCreateKeyTransactedW(baseKey,path,0,IntPtr.Zero,0,rights|2,IntPtr.Zero,out h,out int action,tx,IntPtr.Zero));
   if(fresh&&action!=1){h.Dispose();throw new InvalidOperationException("同名登记已存在，未覆盖。请刷新列表。");}
  }else Check(RegOpenKeyTransactedW(baseKey,path,0,rights,out h,tx,IntPtr.Zero));
  return RegistryKey.FromHandle(h,row.View);
 }
 static Record Decode(string id,string json,RegistryView view){
  Require(id!=null&&id.Length==64&&json!=null&&json.Length<1500000&&C.Hash(json)==id,"备份校验不通过，未写入");
  var r=C.Parse<Record>(json);Require(r!=null&&Leaf(r.Leaf)&&r.View==(int)view&&r.Fields!=null&&r.Fields.Count>0&&r.Fields.Count<=160&&!string.IsNullOrWhiteSpace(r.Title),"无效或不属于当前视图的备份");
  Require(r.Fields.All(x=>x.Name!=null&&x.Name.Length<512&&x.Name.IndexOf('\0')<0&&Allowed(x.Kind))&&r.Fields.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==r.Fields.Count,"备份字段无效");
  return r;
 }
 public static List<AppEntry> Backups(){
  var data=new List<AppEntry>();
  foreach(var hive in Hives)foreach(var view in Views)
   try{using(var parent=RegistryKey.OpenBaseKey(hive,view))using(var arc=parent.OpenSubKey(Archive)){
    if(arc==null)continue;
    foreach(var id in arc.GetValueNames())try{
     var r=Decode(id,arc.GetValue(id,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string,view);
     var item=new AppEntry{Name=r.Title,Kind=hive==RegistryHive.LocalMachine?"本机备份":"用户备份",When=r.When,Value=r.Version,Note=r.Publisher,Extra=r.Publisher,Key=r.Leaf,Path="",View=view,Hive=hive,BackupId=id};
     if(!string.IsNullOrEmpty(r.Role)){
      item.Role=r.Role;item.Company=r.Company;item.Path=r.Target;
      item.Kind=r.Role=="exe"?"应用路径备份":"产品设置备份";
     }
     item.More="仅恢复此项注册表记录，不会恢复程序文件，也不会覆盖同名记录。\n"+item.RegistryPath;data.Add(item);
    }catch{}
   }}catch{}
  return data.OrderByDescending(z=>z.When).ToList();
 }
 public static void Change(AppEntry row,bool restore){
  Require(row!=null&&Hives.Contains(row.Hive)&&Views.Contains(row.View)&&Leaf(row.Key)&&(restore?row.Backup:row.Removable),"请在相应列表选择一条可处理的记录");
  if(row.Machine&&!C.Admin)throw new InvalidOperationException("本机级记录需要管理员权限，请点击标题栏“申请管理员权限”后重试。");
  if(!row.Machine&&C.Admin){DesktopSession.Ordinary(()=>Change(row,restore));return;}
  string path=Relative(row);
  using(var tx=CreateTransaction(IntPtr.Zero,IntPtr.Zero,0,0,0,15000,"Qingyan application registration")){
   if(tx==null||tx.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
   if(!restore){
    using(var k=Access(row,tx,path,false)){
     VerifyMissing(row,k);
     var fields=Snapshot(k);Require(C.Hash(C.Js(fields))==row.Checksum,"卸载登记已变化，请刷新后重新核对");
     string n=row.Role==null?C.Text(k.GetValue("DisplayName")):row.Name;Require(n==row.Name,"应用名称已变化");
     var rec=new Record{Leaf=row.Key,View=(int)row.View,When=C.Now,Fields=fields,Title=n,Publisher=row.Role==null?C.Text(k.GetValue("Publisher")):row.Extra,Version=C.Text(k.GetValue("DisplayVersion")),
      Role=row.Role,Company=row.Company,Target=row.Role==null?null:row.Path};
     string payload=C.Js(rec),id=C.Hash(payload);
     using(var arc=Access(row,tx,Archive,true)){
      arc.SetValue(id,payload,RegistryValueKind.String);
      var copy=Decode(id,arc.GetValue(id) as string,row.View);
      Require(C.Hash(C.Js(copy.Fields))==row.Checksum,"备份未通过复核，原登记保留");
     }
     VerifyMissing(row,k);Require(Fingerprint(k)==row.Checksum,"信息已变化，原登记保留");
    }
    Check(RegDeleteKeyTransactedW(new IntPtr((int)row.Hive),path,(int)row.View,0,tx,IntPtr.Zero));
   }else{
    using(var arc=Access(row,tx,Archive,true)){
     var r=Decode(row.BackupId,arc.GetValue(row.BackupId,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string,row.View);
     Require(r.Leaf==row.Key&&r.Title==row.Name&&r.Role==row.Role&&r.Company==row.Company&&(r.Role==null||r.Target==row.Path),"备份与选择不符，未写入");
     using(var key=Access(row,tx,path,true,true)){
      foreach(var f in r.Fields){var raw=Convert.FromBase64String(f.Bytes);Check(RegSetValueExW(key.Handle,f.Name,0,f.Kind,raw,raw.Length));}
      Require(Fingerprint(key)==C.Hash(C.Js(r.Fields))&&(row.Role==null?C.Text(key.GetValue("DisplayName"))==row.Name:Matches(row,key)),"写入后核验失败，已取消恢复");
     }
     arc.DeleteValue(row.BackupId,true);
    }
   }
   if(!CommitTransaction(tx))throw new Win32Exception(Marshal.GetLastWin32Error());
  }
  C.Log("软件管理",restore?"恢复卸载记录":"已备份并移除失效登记",row.Name+"  "+row.RegistryPath);
 }
}
