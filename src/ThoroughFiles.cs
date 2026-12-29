using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public partial class Files{
 internal static void CheckOwnedRoot(Removal plan,Options opt){
  FolderBoundary(plan.Target,opt);Guard(plan.Target);
  using(InspectNode(plan.Target,false,true,true,plan.Root.Attr,out var meta)){
   if(meta.ID!=plan.Root.Id)throw new IOException("确认后安装位置已更换");
  }
 }
 // The installer may remove part of a reviewed tree. Never expand the approved
 // set to include new files, a replaced folder, or a modified file.
 internal static Removal CaptureOwned(string path,Options opt,Work w,bool install){
  var plan=ReadTree(path,opt,w,false,false,true);
  bool preserve(Removal.Node n){
   var name=Path.GetFileName(n.Path).ToLowerInvariant();
   bool independent=n.Dir&&n.Children.Any(c=>{
    var leaf=Path.GetFileName(c.Path).ToLowerInvariant();
    return leaf==".git"||leaf==".svn"||leaf==".hg"||leaf.EndsWith(".sln")||leaf.EndsWith(".uproject")||
     (!install||n!=plan.Root)&&leaf.EndsWith(".exe")&&(leaf.StartsWith("unins")||leaf=="unwise.exe"||leaf=="remove.exe");
   });
   if(independent&&n==plan.Root)throw new IOException("目录内含项目或独立应用的标记");
   if(independent||n!=plan.Root&&(n.Dir?
     new[]{"documents","文档","我的文档","projects","项目","workspace","workspaces","saves","saved games","savegames","存档","profiles","user data","userdata","用户数据","backups","备份","downloads","downloads.old","下载","plugins","extensions",".git",".svn",".ssh",".aws",".gnupg","wallets","passwords"}.Contains(name)
     :Ends(name,"|.doc|.docx|.xls|.xlsx|.ppt|.pptx|.pst|.ost|.sav|.kdbx|.wallet|.p12|.pem|.key|.pfx|.vhdx|.vhd|.qcow2|.sln|.uproject|.blend|.psd|.aep|.prproj|")||
       new[]{"login data","cookies","bookmarks","history","auth.json",".env","id_rsa"}.Contains(name))){
    n.Skip=n.Keep=true;plan.Skipped++;return true;
   }
   if(n.Dir)foreach(var child in n.Children)if(preserve(child))n.Keep=true;
   return n.Keep;
  }
  preserve(plan.Root);
  return plan;
 }
 internal static string CleanOwned(Removal before,Options opt,Work w,bool install){
  var after=CaptureOwned(before.Target,opt,w,install);
  void subset(Removal.Node old,Removal.Node now){
   w.Check();
   if(old.Path!=now.Path||old.Id!=now.Id||old.Attr!=now.Attr||old.Skip!=now.Skip||
     !old.Dir&&(old.Size!=now.Size||old.Time!=now.Time))throw new IOException("预览后对象已更换或修改，保留目录 · "+now.Path);
   if(!old.Dir||old.Skip)return;
   var names=old.Children.ToDictionary(c=>c.Path,StringComparer.Ordinal);
   foreach(var child in now.Children){
    if(!names.TryGetValue(child.Path,out var seen))throw new IOException("预览后新增内容，保留目录 · "+child.Path);
    subset(seen,child);
   }
  }
  subset(before.Root,after.Root);
  return DeleteReviewed(after,opt,w);
 }
}
