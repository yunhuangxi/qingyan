using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;

public static partial class Programs{
 internal static bool TargetMissing(string path,bool dir)=>Probe(path,dir)==Proof.Missing;
 internal sealed class Ownership{
  readonly List<Row> products=new List<Row>();
  readonly Dictionary<string,HashSet<string>> claims=new Dictionary<string,HashSet<string>>(Ignore);
  readonly Dictionary<string,HashSet<string>> executables=new Dictionary<string,HashSet<string>>(Ignore);
  readonly Dictionary<string,HashSet<string>> titles=new Dictionary<string,HashSet<string>>(Ignore);
  static void add(Dictionary<string,HashSet<string>> index,string key,string identity){
   if(string.IsNullOrEmpty(key))return;
   if(!index.TryGetValue(key,out var set))index[key]=set=new HashSet<string>(Ignore);
   set.Add(identity);
  }
  static bool other(Dictionary<string,HashSet<string>> index,string key,Row app)=>
    !string.IsNullOrWhiteSpace(key)&&index.TryGetValue(key,out var set)&&set.Any(id=>!C.Eq(id,app.AppIdentity));
  internal bool Ambiguous(Row app)=>other(titles,Product(app.Name),app);
  internal bool SharedCommand(string path,Row app)=>other(executables,path,app)||
   products.Any(x=>!C.Eq(x.AppIdentity,app.AppIdentity)&&C.Local(x.Path)&&C.Under(path,x.Path));
  internal bool Shared(string path,Row app){
   if(!SafeAppPath(path,app,products))return true;
   foreach(var item in claims)if(Overlaps(path,item.Key)&&item.Value.Any(id=>!C.Eq(id,app.AppIdentity)))return true;
   return false;
  }
  // Do not rely on the user-facing list. It deduplicates display names and
  // intentionally hides components, incomplete records and other registry views.
  internal Ownership(Work w){
   var users=new HashSet<string>(Ignore);
   var places=DataRoots().ToArray();
   foreach(var hive in AppRegistry.Hives)foreach(var view in AppRegistry.Views){
    using(var h=RegistryKey.OpenBaseKey(hive,view))
    using(var root=h.OpenSubKey(AppRegistry.Uninstall.TrimEnd('\\'))){
     if(root==null)continue;
     foreach(var key in root.GetSubKeyNames()){
      w.Check();
      using(var k=root.OpenSubKey(key)){
       if(k==null)continue;
       string title=Read(k,"DisplayName"),publisher=Read(k,"Publisher"),dir=Absolute(Read(k,"InstallLocation"));
       string display=ImagePath(Read(k,"DisplayIcon"),true),remove=ImagePath(Read(k,"UninstallString"),false),quiet=ImagePath(Read(k,"QuietUninstallString"),false);
       string id=hive+"|"+view+"|"+key;
       // HKCU\Software is normally shared by both views.
       if(hive==RegistryHive.CurrentUser&&!users.Add(key+"\0"+CommandId(k)))continue;
       var row=new Row(title,"","","",dir){Key=key,Extra=publisher,InstallLocation=dir,DisplayExe=display,RemoveExe=remove,AppIdentity=id};
       products.Add(row);
       add(titles,Product(title),id);
       foreach(var file in new[]{display,remove,quiet}){
        add(executables,file,id);
        if(C.Local(file))add(claims,file,id);
       }
       foreach(var relative in Rules(row).Keys)foreach(var place in places){
        var full=Path.Combine(place,relative);
        if(C.Local(full)&&C.Under(full,place))add(claims,full,id);
       }
      }
     }
    }
   }
  }
 }
 static IEnumerable<string> DataRoots(){
  string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  if(C.Local(local)){
   yield return local;
   yield return Path.Combine(Path.GetDirectoryName(local),"LocalLow");
  }
  foreach(var dir in new[]{Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.CommonApplicationData}){
   string place=Environment.GetFolderPath(dir);if(C.Local(place))yield return place;
  }
 }
}
