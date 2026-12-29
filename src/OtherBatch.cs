using System;
using System.Collections.Generic;
using System.Linq;

public partial class Shell{
 void CopyPaths(){
  var paths=ChosenRows().Select(x=>x.Path).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  if(paths.Length==0)throw new Exception("所选项目没有路径");
  System.Windows.Clipboard.SetText(string.Join(Environment.NewLine,paths));Status("已复制 "+paths.Length+" 条路径");
 }
 void VerifySignatures(){
  var targets=page==3?bootRows.Where(z=>z.Chosen&&z.Allowed).Cast<Row>().ToArray():Array.Empty<Row>();
  var paths=(targets.Length>0?targets:ChosenRows()).Select(x=>x.Path).Where(C.Local).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  if(paths.Length==0)throw new Exception("请选择包含本机文件的记录");
  Run(w=>{
   var lines=new List<string>();foreach(var p in paths){
    w.Check();w.Info="签名核验    "+(lines.Count+1)+" / "+paths.Length;
    try{lines.Add(p+"\n"+Startup.Signature(p));}catch(Exception ex){lines.Add(p+"\n"+C.Human(ex));}
   }
   return string.Join("\n\n",lines);
  },msg=>Message("本地签名验证",msg),true);
 }
 void ApplyVault(bool purge){
  var rows=ChosenRows();
  ExecutePlan(job=>{
   var plan=new Plan{Title=purge?"永久清除文件备份":"恢复文件",Confirm=purge?"永久清除":"恢复",
    Explanation=purge?"将只删除选中的恢复区备份，此操作无法撤销。":"逐项恢复到原位置。若有同名文件则保留备份，不覆盖现有文件。"};
   foreach(var row in rows)plan.Add(row.Name,row.Path+"\n"+row.Value+"    "+row.When,w=>{Vault.Restore(row,purge,w);return row.Path;});
   return plan;
  },report=>{source=Vault.List();Query();Status(report.Summary);});
 }
 void WindowAction(string action){
  var rows=ChosenRows().Cast<WinRow>().ToArray();
  bool close=action=="关闭";
  ExecutePlan(job=>{
   var plan=new Plan{Title=close?"关闭所选窗口":"添加"+action+"规则",Confirm=close?"发送请求":"保存",
    Explanation=close?"只发送关闭请求，请先保存工作。":action=="拦截"?"相同程序、窗口类和标题再次出现时会请求关闭。":"所列窗口标题将优先放行。"};
   foreach(var x in rows){
    if((action!="放行"&&WindowWatch.Protected(x))||(!close&&(string.IsNullOrWhiteSpace(x.Title)||x.Title=="*"||action=="拦截"&&x.Title.Length<2))){
     plan.Skip(x.Name,"窗口受保护或缺少可精确匹配的标题");continue;
    }
    plan.Add(x.Name,x.Value+"    "+x.Class+"\n"+x.Path,w=>{
     if(close){if(!WindowWatch.Close(x))throw new Exception("窗口已变化或无法关闭");return "已发送关闭请求";}
     var now=WindowWatch.Info(x.Handle);
     if(now==null||now.Pid!=x.Pid||now.Title!=x.Title||now.Class!=x.Class||!C.Eq(now.Path,x.Path))throw new Exception("窗口已变化");
     WindowWatch.Add(now,action);return x.Path;
    });
   }
   return plan;
  },report=>{if(close){source=WindowWatch.All().Cast<Row>().ToList();Query();}else if(report.Success>0){windowMode=1;Go(4);}Status(report.Summary);});
 }
 static IEnumerable<Row> RuleRows(List<Rule> rules)=>rules.Select((r,i)=>new Row(r.Title,r.Action,r.Action=="放行"&&r.Title=="*"?"同类放行":"精确匹配",r.Display,r.File,r.Class){Key=i.ToString()});
 void RemoveRules(List<Rule> rules){
  var rows=ChosenRows();
  var ids=new HashSet<int>(rows.Select(r=>int.Parse(r.Key)));
  if(!Dialog("删除本地规则  ·  "+rows.Length+" 项",string.Join("\n\n",rows.Select(r=>r.Kind+"    "+r.Name+"\n"+r.Path+"\n"+r.More)),"删除"))return;
  if(C.Js(WindowWatch.ReadRules())!=C.Js(rules))throw new Exception("规则列表已变化，请重新打开后操作。");
  var keep=rules.Where((r,i)=>!ids.Contains(i)).ToList();
  C.Put("rules.json",keep);rules.Clear();rules.AddRange(keep);
  var report=new BatchReceipt{Title="删除本地规则"};
  foreach(var row in rows)report.Record("完成",row.Name,row.Path);
  source=RuleRows(rules).ToList();Query();ShowReceipt(report);
 }
 void IsolateComponents(){
  var rows=ChosenRows();ExecutePlan(job=>{
   var plan=new Plan{Title="移入文件恢复区",Explanation="仅移走已确认的独立推广程序。请先退出相关软件，移动后组件无法运行。可在文件恢复区撤销。",Confirm="移入恢复区"};
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var row in rows){
    job.Check();
    try{
     FileRow target=null;DesktopSession.Ordinary(()=>target=WindowWatch.Component(row));
     if(!seen.Add(target.Path)){plan.Skip(row.Name,"同一组件已列入");continue;}
     plan.Add(row.Name,row.Path,w=>{
      bool moved=false;string result="";
      DesktopSession.Ordinary(()=>{
       var current=WindowWatch.Component(row);if(current.Identity!=target.Identity)throw new Exception("组件已变化");
       result=Vault.Batch(new List<FileRow>{target},"恢复区","",null,w,removed:p=>moved=true);
      });
      if(!moved){w.Check();throw new Exception(result);}
      return target.Path;
     });
    }catch(Exception e){plan.Skip(row.Name,C.Human(e));}
   }
   return plan;
  },null);
 }
}
