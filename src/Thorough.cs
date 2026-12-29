using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;

public partial class Shell{
 static Plan PrepareThorough(ServiceRequest req,Work job){
  var plan=new Plan{
   Title="一键彻底卸载",Confirm="确认彻底卸载",
   Explanation="每款软件先调用登记的卸载器。确认卸载生效后，永久删除下列专属目录内已核实的剩余文件，再备份并移除失效登记。\n文件不进回收站，可能丢失设置。请先保存工作。共享、无法核实及新增内容会保留。清晏仅确认一次，厂商卸载器可能另行提示。"
  };
  job.Info="核对所选软件与其他程序的目录归属…";
  var inventory=Programs.Inventory(false);
  var byId=inventory.Installed.Concat(inventory.Unverified).GroupBy(x=>ServiceId(req.Kind,x)).ToDictionary(g=>g.Key,g=>g.First());
  var owners=new Programs.Ownership(job);
  var commands=new HashSet<string>(StringComparer.Ordinal);
  int i=0;
  foreach(string id in req.Ids){
   job.Check();i++;
   if(!byId.TryGetValue(id,out var app)){plan.Skip("所选第 "+i+" 项","登记已变化或无法核实，请刷新");continue;}
   job.Info="核对卸载范围   "+i+" / "+req.Ids.Length+"   "+app.Name;
   try{
    var task=new Programs.Thorough(app,owners,job);
    if(!commands.Add(task.CommandKey)){plan.Skip(app.Name,"相同卸载命令已列入本批");continue;}
    plan.Add(app.Name,task.Preview,task.Run);
   }catch(OperationCanceledException){throw;}catch(Exception ex){plan.Skip(app.Name,Access.Describe(ex));}
  }
  return plan;
 }
}

public static partial class Programs{
 internal sealed class Thorough{
  sealed class Folder{
   public Files.Removal Tree;
   public bool Install,Limited;
   public string Path=>Tree.Target;
   public string Label=>Install?"安装目录":"专属残留";
  }
  readonly Row app;
  readonly Uninstaller command;
  readonly AppEntry original;
  readonly bool machine;
  readonly List<Folder> folders=new List<Folder>();
  readonly List<string> kept=new List<string>();
  readonly List<AppEntry> records=new List<AppEntry>();
  static Options Settings(){
   var opt=C.Opt;
   if(C.SettingsWarning)throw new InvalidDataException("无法读取保护目录设置，已停止清理");
   return opt;
  }
  internal string CommandKey=>command.File.ToUpperInvariant()+"\0"+command.Arguments;
  internal string Preview=>command.Description+(original.Removable?"":"\n卸载登记由安装程序管理，清晏不直接修改")+
   "\n"+string.Join("\n",folders.Select(x=>x.Label+"   "+x.Path+"    当前占用 "+x.Tree.Amount+
      (x.Tree.Skipped>0?"    保留个人数据 "+x.Tree.Skipped+" 项":""))
    .Concat(records.Select(r=>"失效后备份并清理   "+r.RegistryPath)).Concat(kept));
  void CheckOwner(Ownership all){
   if(!command.Msi&&all.SharedCommand(command.File,app))throw new IOException("卸载程序被其他登记共用，已跳过");
   if(!command.Msi&&app.HasInstallFolder&&!C.Under(command.File,app.Path))throw new IOException("卸载器位于其他目录，无法核实独占归属");
   if(app.HasInstallFolder&&all.Shared(app.Path,app))throw new IOException("安装位置与其他软件重叠或属于共享容器，已跳过 · "+app.Path);
  }
  static void WithAccess(bool limited,Action action){
   if(limited&&C.Admin)DesktopSession.Ordinary(action);else action();
  }
  internal Thorough(Row row,Ownership owners,Work job){
   app=row;command=PrepareUninstall(app);
   var ids=app.AppIdentity.Split(new[]{'|'},3);
   machine=ids[0]==RegistryHive.LocalMachine.ToString();
   original=new AppEntry{Name=app.Name,Key=app.Key,Extra=app.Extra,Path=app.Path,
    Hive=machine?RegistryHive.LocalMachine:RegistryHive.CurrentUser,View=(RegistryView)Enum.Parse(typeof(RegistryView),ids[1])};
   CheckOwner(owners);
   using(var key=Registration(app,out _)){
    if(key==null||CommandId(key)!=app.RegisteredCommandId)throw new IOException("登记已变化");
    if(!command.Msi)original.Checksum=C.Safe(()=>AppRegistry.Fingerprint(key));
   }
   if(original.Removable)records.Add(original);
   string title=Product(app.Name);
   bool bound=app.HasInstallFolder&&C.Local(app.Path)&&
    (command.Msi?C.Local(app.DisplayExe)&&C.Under(app.DisplayExe,app.Path):
    C.Under(command.File,app.Path)&&(C.Eq(LeafOf(app.Path),title)||
     C.Local(app.DisplayExe)&&!C.Eq(app.DisplayExe,command.File)&&C.Under(app.DisplayExe,app.Path)&&File.Exists(app.DisplayExe)));
   if(!bound){
    kept.Add("缺少独立安装位置或主程序归属证据，不自动删除目录及产品设置");return;
   }
   var preferences=Settings();
   void capture(string path,bool install){
    if(folders.Any(x=>Overlaps(path,x.Path)))return;
    var state=Probe(path,true);
    if(state==Proof.Missing)return;
    if(state!=Proof.Exists||owners.Shared(path,app)){kept.Add("保留共享或未核实位置 · "+path);return;}
    try{
     bool limited=!machine||!install&&!C.Under(path,Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
     WithAccess(limited,()=>{
      var tree=Files.CaptureOwned(path,preferences,job,install);
      folders.Add(new Folder{Tree=tree,Install=install,Limited=limited});
     });
    }catch(OperationCanceledException){throw;}catch(Exception ex){kept.Add("保留 "+path+" · "+Access.Describe(ex));}
   }
   capture(app.Path,true);
   if(owners.Ambiguous(app)){kept.Add("存在其他同名软件，仅处理独立安装位置，保留外部数据和设置");return;}
   foreach(var rule in Rules(app)){
    // A name match alone is not evidence. Only exact publisher/product
    // pairs and the application's predefined product-specific paths qualify.
    if(rule.Value=="")continue;
    foreach(var root in DataRoots()){
     if(C.Eq(rule.Key,"Code")&&!C.Eq(LeafOf(root),"Roaming"))continue;
     string path=Absolute(Path.Combine(root,rule.Key));
     if(path==""||!C.Under(path,root)||Overlaps(path,app.Path))continue;
     capture(path,false);
    }
   }
   records.AddRange(AppRegistry.Related(app,original.Hive,original.View,title,new[]{app.Extra,Vendor(app.Extra)},kept));
  }
  bool OriginalPresent(){
   using(var key=Registration(app,out _)){
    if(key==null)return false;
    if(CommandId(key)!=app.RegisteredCommandId||original.Removable&&AppRegistry.Fingerprint(key)!=original.Checksum)
     throw new IOException("软件已重新登记或登记内容变化");
    return true;
   }
  }
  bool RemovedBinaries(){
   if(command.Msi||!app.HasInstallFolder||!C.Under(command.File,app.Path))return false;
   return TargetMissing(command.File,false)&&(!C.Local(app.RemoveExe)||TargetMissing(app.RemoveExe,false))&&
    (TargetMissing(app.Path,true)||C.Local(app.DisplayExe)&&!C.Eq(app.DisplayExe,command.File)&&
     C.Under(app.DisplayExe,app.Path)&&TargetMissing(app.DisplayExe,false));
  }
  internal string Run(Work w){
   void progress(string phase){w.Check();w.Info=app.Name+"    ·    "+phase;}
   progress("卸载前复核");
   CheckOwner(new Ownership(w));
   if(!OriginalPresent())throw new IOException("原卸载登记已消失");
   foreach(var f in folders.Where(x=>x.Install))
    WithAccess(f.Limited,()=>Files.CheckOwnedRoot(f.Tree,Settings()));
   progress("正在调用卸载器");
   var vendor=Uninstall(app,command,w,out var state);
   var result=new List<string>();
   bool pending=false;
   void keep(string message){pending=true;result.Add("保留 · "+message);}
   string summary()=>(pending?"待复查 · ":"")+string.Join("\n",result);
   try{
    progress("核实卸载状态");
    if(state==ExitState.Unconfirmed){keep(vendor+"，未继续清理");return summary();}
    bool present=OriginalPresent();
    // Some uninstallers hand over to another process before exiting. Wait for
    // observable completion, never use a timeout as permission to remove files.
    if(present&&state==ExitState.StillRegistered){
     for(int i=0;i<25&&present&&!RemovedBinaries();i++){
      progress("等待卸载登记更新");System.Threading.Thread.Sleep(200);
      present=OriginalPresent();
     }
    }
    if(present&&(state==ExitState.Removed||!original.Removable||!RemovedBinaries())){
     keep("卸载状态未确认，保留目录和登记");return summary();
    }
    result.Add(present?"卸载器与登记的程序文件已移除，继续核实失效登记":"卸载登记已由厂商移除");
    foreach(var note in kept){pending=true;result.Add(note);}
    var after=new Ownership(w);
    CheckOwner(after);
    void checkState(){
     bool now=OriginalPresent();
     if(now&&(!present||!RemovedBinaries()))throw new IOException("应用重新出现，停止清理");
     present=now;
    }
    foreach(var f in folders){
     progress("清理"+f.Label);
     checkState();
     try{
      if(after.Shared(f.Path,app)||!f.Install&&after.Ambiguous(app)){keep(f.Path+" · 现已共享");continue;}
      WithAccess(f.Limited,()=>{
       if(TargetMissing(f.Path,true)){result.Add("已由卸载器清理 · "+f.Path);return;}
       string outcome=Files.CleanOwned(f.Tree,Settings(),w,f.Install);
       if(TargetMissing(f.Path,true))result.Add(f.Label+" · "+f.Path+"\n"+outcome);
       else keep(f.Path+" · "+outcome);
      });
     }catch(OperationCanceledException){throw;}catch(Exception ex){keep(f.Path+" · "+Access.Describe(ex));}
    }
    progress("核实残留登记");
    if(records.Count>0){
     after=new Ownership(w);CheckOwner(after);
     foreach(var entry in records){
      w.Check();checkState();
      try{
       if(!AppRegistry.Present(entry))continue;
       if(entry!=original&&after.Ambiguous(app)){keep(entry.RegistryPath+" · 存在其他同名产品");continue;}
       AppRegistry.Change(entry,false);
       result.Add("已备份并清理 · "+entry.RegistryPath);
       if(entry==original)present=false;
      }catch(Exception e){keep(entry.RegistryPath+" · "+C.Human(e));}
     }
    }
    if(OriginalPresent())keep("卸载登记仍在，未能证明其已失效");
   }catch(OperationCanceledException){keep("已停止后续清理");}
    catch(Exception e){keep("后续清理停止 · "+Access.Describe(e));}
   return summary();
  }
 }
}
