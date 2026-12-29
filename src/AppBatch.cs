using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public partial class Shell{
 static string ProductWarning(Dictionary<string,FolderOwner> products){
  return "直接删除所选目录可能清除个人数据，留下卸载登记、服务或快捷方式。"+
   (products.Values.Any(z=>z.Measured?.Possible==true)?"所选包含同名候选，归属未经证实。":"")+"\n";
 }
 void DeleteProducts(Row[] rows,Row parent,Action<string> refresh){
  var products=new Dictionary<string,FolderOwner>(StringComparer.OrdinalIgnoreCase);
  var report=new BatchReceipt{Title="删除软件目录"};
  foreach(var row in rows){
   string path=row.Path;
   if(!C.Local(path)||path.Length<=3||!C.Eq(path,Files.Normalize(path))||
      (parent==null?!row.HasInstallFolder:!(row is AppFolder))){
    report.Record("跳过",row.Name,"没有可核实的独立目录");continue;
   }
   if(products.ContainsKey(path)){report.Record("跳过",row.Name,"重复的目录   "+path);continue;}
   products.Add(path,new FolderOwner{App=parent??row,Measured=row as AppFolder});
  }
  // Never silently collapse two independent software records to the parent.
  var scope=new RemovedSet();scope.Trees.UnionWith(products.Keys);
  foreach(var key in products.Keys.ToArray())if(scope.Contains(Path.GetDirectoryName(key))){
   string top=Path.GetDirectoryName(key);
   while(top!=null&&!scope.Trees.Contains(top))top=Path.GetDirectoryName(top);
   foreach(var conflict in new[]{key,top})if(conflict!=null&&products.Remove(conflict))
    report.Record("跳过",conflict,"与其他所选软件的目录重叠");
  }
  if(products.Count==0){ShowReceipt(report);return;}
  void finish(DeleteBatch batch,string result){
   report.Lines.Insert(0,result);
   var removed=new List<Row>();
   foreach(var pair in products){
    var path=pair.Key;var app=pair.Value.App;
    if(batch.Done.Trees.Contains(path)){
     report.Record("完成",app.Name,path);
     if(C.Eq(app.Path,path)&&app.HasInstallFolder)removed.Add(app);
    }else{
     var plan=batch.Plans.FirstOrDefault(p=>C.Eq(p.Target,path));
     string why=batch.Failed.FirstOrDefault(m=>m.StartsWith(path+"\n",StringComparison.OrdinalIgnoreCase))??
      plan?.Reasons.FirstOrDefault()??plan?.Outcome??"未完全删除，请重新核对";
     report.Record(plan!=null&&!plan.CanRemove?"跳过":"失败",app.Name,path+"\n"+why);
    }
   }
   try{
    Programs.RememberRemovedBatch(removed);
    if(removed.Count>0)C.Put("remnant.json",removed.Last());
   }catch(Exception ex){report.Lines.Add("保存复查记录失败 · "+C.Human(ex));}
   ShowReceipt(report);refresh(report.Summary);
  }
  DeleteTargets(products.Keys,true,products:products,completed:finish,skipped:"\n"+string.Join("\n",report.Lines));
 }
}
public static partial class Programs{
 internal static void RememberRemovedBatch(IEnumerable<Row> apps){
  var newIds=apps.Where(r=>r.HasInstallFolder&&!string.IsNullOrEmpty(r.AppIdentity)&&Probe(r.Path,true)==Proof.Missing)
   .Select(DeletedKey).Distinct().ToList();
  if(newIds.Count==0)return;
  var old=C.Get<List<string>>("removed-software.json");
  C.Put("removed-software.json",newIds.Concat(old).Distinct().Take(500).ToList());
 }
}
