using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Security.Principal;

public partial class Shell{
 sealed class Step{
  public string Name,Detail,Skip;
  public Func<Work,string> Apply;
 }
 sealed class Plan{
  public string Title,Explanation,Confirm;
  public List<Step> Steps=new List<Step>();
  public int Ready=>Steps.Count(z=>z.Apply!=null);
  public void Add(string name,string detail,Func<Work,string> apply){
   Steps.Add(new Step{Name=name,Detail=detail,Apply=apply});
  }
  public void Skip(string name,string reason){Steps.Add(new Step{Name=name,Skip=reason});}
  public string Preview(){
   return Explanation+"\n\n选中 "+Steps.Count+" 项，将处理 "+Ready+" 项，跳过 "+(Steps.Count-Ready)+" 项。"+
    "\n\n"+string.Join("\n\n",Steps.Select((x,i)=>(i+1)+".  "+x.Name+"\n"+(x.Apply==null?"跳过 · "+x.Skip:x.Detail)));
  }
  public BatchReceipt Execute(Work w){
   var report=new BatchReceipt{Title=Title};
   int index=0;
   foreach(var step in Steps){
    index++;
    if(step.Apply==null){report.Record("跳过",step.Name,step.Skip);continue;}
    if(w.Stop){report.Record("未执行",step.Name,"已停止队列");continue;}
    w.Info=Title+"   "+index+" / "+Steps.Count+"   "+step.Name;
    try{
     w.Check();
     string result=step.Apply(w);
     report.Record(result.StartsWith("待复查")?"待复查":"完成",step.Name,result);
    }catch(OperationCanceledException){w.Stop=true;report.Record("未执行",step.Name,"已停止队列");}
     catch(Exception ex){report.Record("失败",step.Name,Access.Describe(ex));}
   }
   return report;
  }
 }
 public sealed class BatchReceipt{
  public string Title;public int Success,Failed,Skipped,Pending;
  public List<string> Lines=new List<string>();
  public string Summary=>Title+"    ·    完成 "+Success+"    ·    待复查 "+Pending+"    ·    跳过或停止 "+Skipped+"    ·    失败 "+Failed;
  public void Record(string state,string name,string info){
   if(state=="完成")Success++;else if(state=="待复查")Pending++;else if(state=="失败")Failed++;else Skipped++;
   Lines.Add("["+state+"]  "+name+"\n"+info);
  }
 }
 BatchReceipt lastBatch;Button batchInfo;
 void ShowReceipt(BatchReceipt report){
  lastBatch=report;batchInfo.Visibility=Visibility.Visible;
  batchInfo.ToolTip=report.Summary;Status(report.Summary,report.Failed+report.Skipped+report.Pending!=0);
  C.Log("批量操作",report.Summary);
 }
 void BatchDetails(){
  if(lastBatch!=null)Message("批次结果",lastBatch.Summary+"\n\n"+string.Join("\n\n",lastBatch.Lines));
 }
 Row[] ChosenRows(){
  if(busy||filtering||table==null||table.Items.Count==0)throw new Exception("请等待列表更新后选择项目");
  var rows=SelectedRows();if(rows.Length==0)throw new Exception("请先选择项目。");
  return rows;
 }
 void ExecutePlan(Func<Work,Plan> prepare,Action<BatchReceipt> done){
  Run(prepare,plan=>{
   if(plan.Ready==0){ShowReceipt(plan.Execute(new Work()));return;}
   if(!Dialog(plan.Title+"  ·  "+plan.Ready+" 项",plan.Preview(),plan.Confirm)){
    Status("已取消，原选择保持不变。");return;
   }
   Run(w=>plan.Execute(w),report=>{ShowReceipt(report);done?.Invoke(report);},true);
  },true);
 }
 enum SystemTask:byte{Remove=1,Restore,Uninstall,Block,Unblock,Thorough}
 sealed class ServiceRequest{
  public SystemTask Kind;public string[] Ids;
  public string User;
 }
 static bool Networking(SystemTask kind)=>kind==SystemTask.Block||kind==SystemTask.Unblock;
 static string ServiceId(SystemTask kind,Row item){
  if(Networking(kind))return C.Hash((item.Path??"").ToUpperInvariant());
  if(item is AppEntry entry)return C.Hash(C.Js(new object[]{entry.Hive,entry.View,entry.Key,entry.Name,entry.Path,entry.Checksum,entry.BackupId}));
  return C.Hash(C.Js(new[]{item.AppIdentity,item.Name,item.Path,item.Key,item.Note,item.InstallLocation,item.DisplayExe,item.RemoveExe,item.RegisteredCommandId}));
 }
 static string Account(){using(var id=WindowsIdentity.GetCurrent())return id.User.Value;}
 static ServiceRequest RequestFor(SystemTask kind,Row[] rows){
  return new ServiceRequest{Kind=kind,User=Account(),Ids=rows.Select(x=>ServiceId(kind,x)).Distinct().ToArray()};
 }
 void SystemSelection(SystemTask kind,Action<BatchReceipt> done){
  var rows=ChosenRows();
  var request=RequestFor(kind,rows);
  bool elevate=!C.Admin&&(Networking(kind)||rows.Any(r=>r is AppEntry entry?entry.Machine&&(entry.Removable||entry.Backup):r.AppIdentity?.StartsWith("LocalMachine|",StringComparison.Ordinal)==true));
  if(!elevate){ExecutePlan(w=>PrepareSystem(request,w),done);return;}
  // The elevated peer only receives identifiers. It re-reads the local sources
  // and presents the actual resolution before asking for the one confirmation.
  Run(w=>AskWindows(new DeleteRequest{Service=request},w),result=>{
   if(result.Item1==null){Status(result.Item2,true);return;}
   var report=C.Parse<BatchReceipt>(result.Item2);ShowReceipt(report);done?.Invoke(report);
  });
 }
 static Plan PrepareSystem(ServiceRequest req,Work job){
  if(req.User!=Account())throw new InvalidOperationException("管理员账户与选择这些项目的账户不同，请使用同一账户。");
  var kind=req.Kind;var plan=new Plan();IEnumerable<Row> available;
  if(kind==SystemTask.Thorough)return PrepareThorough(req,job);
  if(Networking(kind)){
   bool add=kind==SystemTask.Block;
   plan.Title=add?"阻止出站":"撤销出站限制";plan.Confirm=add?"确认阻止":"确认撤销";
   plan.Explanation="按程序路径合并重复连接。"+(add?"为所列程序创建出站阻止规则，适用于所有网络配置。":"仅撤销清晏为所列程序创建的规则。");
   available=add?(IEnumerable<Row>)Machine.Connections():Machine.Rules(false).Select(p=>new Row(Path.GetFileName(p),"出站规则"){Path=p});
  }else if(kind==SystemTask.Uninstall){
   plan.Title="卸载与复查";plan.Confirm="确认卸载";
   plan.Explanation="按顺序调用各程序登记的卸载器。优先使用厂商提供的静默卸载，交互式卸载器可能另行提示。请先保存工作。停止队列不会强行终止正在运行的卸载器。";
   var inv=Programs.Inventory(false);available=inv.Installed.Concat(inv.Unverified);
  }else if(kind==SystemTask.Restore){
   plan.Title="恢复注册表记录";plan.Confirm="确认恢复";
   plan.Explanation="仅恢复所选注册表记录，不重装程序，不覆盖同名记录。";
   available=AppRegistry.Backups();
  }else if(kind==SystemTask.Remove){
   plan.Title="备份并移除失效记录";plan.Confirm="备份并移除";
   plan.Explanation="逐条核实路径、备份并移除失效的 Windows 卸载登记。不会删除文件。本机记录影响所有用户，可从「记录备份」恢复。";
   available=Programs.Inventory().Stale;
  }else throw new InvalidDataException("无效的操作");
  var byId=available.GroupBy(x=>ServiceId(kind,x)).ToDictionary(g=>g.Key,g=>g.First());
  var existingRules=Networking(kind)?Machine.Rules(false):null;
  var installers=new HashSet<string>(StringComparer.Ordinal);
  int index=0;
  foreach(var id in req.Ids){
   job.Check();index++;
   if(!byId.TryGetValue(id,out var row)){plan.Skip("所选第 "+index+" 项","原记录已变更、消失或无法重新核实");continue;}
   try{
    if(Networking(kind)){
     var p=row.Path;Machine.CheckFirewallTarget(p);bool add=kind==SystemTask.Block;
     if(existingRules.Contains(p)==add)throw new InvalidOperationException("已处于目标状态");
     plan.Add(row.Name,p,w=>{Machine.Firewall(p,add);return p;});
    }else if(kind==SystemTask.Uninstall){
     var command=Programs.PrepareUninstall(row);
     var commandKey=command.File.ToUpperInvariant()+"\0"+command.Arguments;
     if(!installers.Add(commandKey)){plan.Skip(row.Name,"相同卸载命令已列入队列，避免重复运行。");continue;}
     plan.Add(row.Name,command.Description,w=>Programs.Uninstall(row,command,w));
    }else{
     var entry=(AppEntry)row;bool restore=kind==SystemTask.Restore;
     if(!restore&&!entry.Removable)throw new InvalidOperationException("证据不足，只保留核对");
     plan.Add(row.Name,entry.RegistryPath+"\n"+entry.Path,w=>{AppRegistry.Change(entry,restore);return entry.RegistryPath;});
    }
   }catch(Exception ex){plan.Skip(row.Name,C.Human(ex));}
  }
  return plan;
 }
 static Tuple<DeleteBatch,string> ReviewService(ServiceRequest service){
  var work=new Work();var window=new Window{Title="清晏 · 管理员复核",Width=720,Height=530,MinWidth=470,MinHeight=310,
   WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=Hex("#0B1118"),Foreground=Hex("#E6ECEF"),FontFamily=new System.Windows.Media.FontFamily("Microsoft YaHei UI")};
  var dock=new DockPanel{Margin=M(22)};window.Content=dock;
  var title=new TextBlock{Text="正在核实所选项目…",FontSize=20,Margin=M(0,0,0,14)};
  var text=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Padding=M(14),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Hex("#121B26"),Foreground=Hex("#E6ECEF")};
  var cancel=new Button{Content="取消",Padding=M(14,6,14,6)};var ok=new Button{IsEnabled=false,Content="确认",Margin=M(10,0,0,0),Padding=M(14,6,14,6)};
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=M(0,14,0,0)};
  buttons.Children.Add(cancel);buttons.Children.Add(ok);
  Place(dock,title,Dock.Top);Place(dock,buttons,Dock.Bottom);dock.Children.Add(text);
  Plan plan=null;BatchReceipt receipt=null;bool running=false;
  string status="已取消，选择保持不变。";
  window.Closing+=(s,e)=>{if(running){work.Stop=true;cancel.IsEnabled=false;e.Cancel=true;}};
  cancel.Click+=(s,e)=>window.Close();
  window.Loaded+=async(s,e)=>{
   if(plan!=null||running)return;running=true;
   try{plan=await Task.Run(()=>PrepareSystem(service,work));title.Text=plan.Title;text.Text=plan.Preview();ok.Content=plan.Confirm;ok.IsEnabled=plan.Ready>0;
    if(!ok.IsEnabled){cancel.Content="关闭";receipt=plan.Execute(work);}}
   catch(Exception error){status=C.Human(error);work.Stop=true;}
   finally{running=false;if(work.Stop)window.Close();}
  };
  ok.Click+=async(s,e)=>{
   if(!ok.IsEnabled||running||plan==null)return;
   running=true;ok.IsEnabled=false;cancel.Content="停止队列";
   var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
   timer.Tick+=(a,b)=>title.Text=work.Info;timer.Start();
   try{receipt=await Task.Run(()=>plan.Execute(work));}
   catch(Exception error){status=C.Human(error);}
   finally{timer.Stop();running=false;window.Close();}
  };
  window.ShowDialog();
  return receipt==null?Tuple.Create((DeleteBatch)null,status):Tuple.Create(new DeleteBatch(),C.Js(receipt));
 }
}
