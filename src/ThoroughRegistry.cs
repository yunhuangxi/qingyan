using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;

public static partial class AppRegistry{
 const string ExeRoot=@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\";
 static bool Segment(string text)=>Leaf(text)&&text.Length>=2&&text==text.Trim()&&!text.EndsWith(".")&&
  text.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!text.Contains("%");
 static bool CompanyAllowed(string text)=>Segment(text)&&!new[]{"Microsoft","Windows","Classes","Policies","Clients","WOW6432Node",
  "RegisteredApplications","Qingyan","清晏","OpenWith","App Paths","Installer","Services","Run","System","Security","ControlSet001"}.Contains(text,StringComparer.OrdinalIgnoreCase);
 internal static string Relative(AppEntry row){
  Require(Leaf(row.Key),"无效的注册表记录");
  if(row.Role==null)return Uninstall+row.Key;
  Require(C.Local(row.Path)&&row.Path.Length>3&&C.Eq(Files.Normalize(row.Path),row.Path)&&!C.Core(row.Path)&&Segment(row.Key),"无效的应用路径");
  if(row.Role=="exe"&&row.Key.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&C.Eq(row.Key,Path.GetFileName(row.Path)))return ExeRoot+row.Key;
  if(row.Role=="product"&&CompanyAllowed(row.Company)&&!C.Eq(row.Key,row.Company))return @"SOFTWARE\"+row.Company+@"\"+row.Key;
  throw new InvalidDataException("不支持此类登记");
 }
 static bool Matches(AppEntry row,RegistryKey key){
  if(key.SubKeyCount!=0||key.ValueCount==0)return false;
  string raw(string field)=>C.Text(key.GetValue(field,null,RegistryValueOptions.DoNotExpandEnvironmentNames));
  if(row.Role=="exe"){
   if(!C.Eq(raw("").Trim('"'),row.Path))return false;
   return key.GetValueNames().All(n=>n==""||C.Eq(n,"Path")&&C.Eq(raw(n).TrimEnd('\\'),Path.GetDirectoryName(row.Path)));
  }
  if(row.Role!="product")return false;
  bool bound=false;
  foreach(var name in key.GetValueNames()){
   switch(name.ToLowerInvariant()){
    case "installlocation":case "installdir":case "installpath":
     if(!C.Eq(raw(name).Trim('"').TrimEnd('\\'),row.Path))return false;
     bound=true;break;
    case "publisher":if(!C.Eq(raw(name),row.Extra))return false;break;
    case "displayname":if(!C.Eq(raw(name),row.Name)&&!C.Eq(raw(name),row.Key))return false;break;
    case "displayversion":case "version":case "language":break;
    default:return false;
   }
  }
  return bound;
 }
 static void VerifyMissing(AppEntry row,RegistryKey k){
  bool missing=row.Role==null?Programs.Orphan(k,out var dir)&&C.Eq(dir,row.Path):
   Matches(row,k)&&Programs.TargetMissing(row.Path,row.Role!="exe");
  Require(missing,"目录或登记已变化，原记录保留");
 }
 internal static List<AppEntry> Related(Row app,RegistryHive hive,RegistryView view,string product,IEnumerable<string> vendors,List<string> kept){
  var result=new List<AppEntry>();
  foreach(var target in Hives.Where(x=>x==RegistryHive.CurrentUser||hive==RegistryHive.LocalMachine)){
   void consider(string role,string leaf,string company,string original){
    var item=new AppEntry{Role=role,Name=app.Name,Extra=app.Extra,Hive=target,View=view,Company=company,Path=original,Key=leaf};
    try{
     string sub=Relative(item);
     using(var h=RegistryKey.OpenBaseKey(target,view))using(var k=h.OpenSubKey(sub)){
      if(k==null)return;
      if(!Matches(item,k)){kept.Add("保留未能独占核实的登记 · "+sub);return;}
      item.Checksum=Fingerprint(k);result.Add(item);
     }
    }catch(Exception ex){kept.Add("未核实登记 · "+leaf+"  "+C.Human(ex));}
   }
   if(C.Local(app.DisplayExe)&&C.Under(app.DisplayExe,app.Path)&&!C.Eq(app.DisplayExe,app.RemoveExe)&&File.Exists(app.DisplayExe))
    consider("exe",Path.GetFileName(app.DisplayExe),null,app.DisplayExe);
   if(Segment(product))foreach(string vendor in vendors.Where(CompanyAllowed).Distinct(StringComparer.OrdinalIgnoreCase))
    if(!C.Eq(vendor,product))consider("product",product,vendor,app.Path);
  }
  return result;
 }
 internal static bool Present(AppEntry entry){
  using(var hive=RegistryKey.OpenBaseKey(entry.Hive,entry.View))using(var k=hive.OpenSubKey(Relative(entry))){
   if(k==null)return false;
   Require(entry.Checksum==Fingerprint(k),"登记内容已改变，已保留");
   return true;
  }
 }
}
