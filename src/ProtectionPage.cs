using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Controls;

public partial class Shell {
 int virusView;bool openPlan;
 void Antivirus(int n,string target=""){
  if(n==0){
   Run(w=>LocalScan.Update(opt,w,true),s=>{Go(1);Message("病毒库更新结果",s);},true);
   return;
  }
  if(n==2&&!Dialog("全盘病毒扫描","本地引擎将检查所有固定盘，单文件上限 256 MiB。可通过「扫描文件」单独检查更大的文件。全盘检查可能持续数小时。"+(opt.JointDefender?"\n随后调用 Defender，系统扫描可在安全中心停止。":""),"开始扫描"))return;
  Run(w=>LocalScan.Scan(n,target,opt,w),r=>{
   virusView=0;Go(1);Status(r.Summary,r.Errors>0||r.Hits>0);
  },true);
 }
 void SetupClam(){
  string archive=null;
  if(!ClamEngine.Installed){
   var win=Floating("添加 ClamAV",564);bool ready=false;
   win.Content=Box(V(T("添加 ClamAV 1.5.5",19,"ink",true),T("支持 Windows x64 官方 ZIP，下载后自动校验 SHA-256。",13,"sub"),
    Wrap(Btn("在线下载",()=>{ready=true;win.Close();},1),Btn("导入官方 ZIP",()=>{
     var d=new Microsoft.Win32.OpenFileDialog{Filter="ClamAV 1.5.5 x64|*.zip"};
     if(d.ShowDialog(win)==true){archive=d.FileName;ready=true;win.Close();}
    }),Btn("取消",win.Close,2))),22);
   win.ShowDialog();if(!ready)return;
  }
  if(ClamEngine.Installed){
   if(!Dialog("启用 ClamAV","将核验已下载的组件，检查官方本地库更新，并在后续扫描中启用 ClamAV。","更新并启用"))return;
  }else if(archive!=null){
   if(!Dialog("导入 ClamAV","验证官方包后提取运行组件，并联网更新官方病毒库。\n"+archive,"导入并启用"))return;
  }else if(!Dialog("按需下载 ClamAV 1.5.5",
   "从 ClamAV 官网或 Cisco Talos 的 GitHub 下载 x64 引擎（约 215 MiB），核对 SHA-256 后提取运行组件。FreshClam 会下载约 108 MiB 官方病毒库。\n\n本机实测扫描进程峰值约 974 MiB，具体随库和文件变化。无需安装服务，完成后退出引擎。下载内容保存在清晏本地数据目录。\n\n可在偏好设置中停用。","下载并启用"))return;
  Run(w=>{
   ClamEngine.Install(w,archive);
   var msg=ClamEngine.Update(w);var o=C.Opt;
   if(C.SettingsWarning)throw new IOException("请先修复清晏设置");
   o.UseClam=true;C.Save(o);return msg;
  },s=>{opt=C.Opt;Go(1);Status(s+"  ·  已启用");},true);
 }
 void LocalDetails(){
  Run(w=>{
   var db=RuleBook.Current();
   string engines="本地引擎  ·  "+db.Label+"\nYARA-X 1.25.0    ReversingLabs 和 Bart 的规则\nSHA-256    ESET 已公布的恶意样本指纹\n最近检查    "+LocalScan.LastUpdate+
    "\n\n快速检查启动目录、桌面、下载和临时目录。快扫和全盘跳过大于 256 MiB 的文件。指定文件或目录不设这项上限。实际覆盖见扫描报告。"+
    "\n\nClamAV 1.5.5    "+(!ClamEngine.Installed?"未下载":!ClamEngine.Ready?"待更新病毒库":opt.UseClam?"已启用":"已停用")+
    "\n联合 Defender    "+(opt.JointDefender?"开启":"关闭")+
    "\n\n离线库和可选引擎用于按需检查，实时保护状态以 Windows 安全中心为准。";
   return engines+(opt.JointDefender?"\n\n"+Shield.Details(Shield.Read()):"");
  },s=>Message("病毒库与引擎",s));
 }
 void Virus(){
  Heading("病毒查杀",opt.JointDefender?"先用本地引擎检查，再请求 Defender 扫描。两者的结果分开显示。":"独立扫描已启用，本地规则与指纹库可离线使用。",Btn("引擎与计划",()=>{openPlan=true;Go(10);},3));
  var state=Readouts("本地引擎","本地库更新","联合 Defender","空闲快扫");
  Fact(state[0],opt.UseClam?(ClamEngine.Ready?"三引擎":"ClamAV 待更新"):"双引擎",opt.UseClam&&!ClamEngine.Ready,true);
  Fact(state[1],LocalScan.LastUpdate);Fact(state[2],opt.JointDefender?"开启":"关闭");Fact(state[3],opt.Daily?"开启":"关闭");
  Tools(Btn("快速扫描",()=>Antivirus(1),1),Btn("全盘扫描",()=>Antivirus(2)),
   Btn("扫描目录",()=>{var p=Folder();if(p!="")Antivirus(3,p);}),
   Btn("扫描文件",()=>{var d=new Microsoft.Win32.OpenFileDialog();if(d.ShowDialog()==true)Antivirus(3,d.FileName);}),
   Btn("更新病毒库",()=>Antivirus(0)),Btn("病毒库详情",LocalDetails,2),
   Btn(!ClamEngine.Installed?"添加 ClamAV":!opt.UseClam?"启用 ClamAV":"更新 ClamAV",SetupClam,2));
  Button tab(int i,string title)=>Btn(title,()=>{virusView=i;Go(1);},virusView==i?3:0);
  TabStrip(4,virusView,tab(0,"手动扫描"),tab(1,"后台扫描"),tab(2,"本地隔离"),tab(3,"Defender 记录"),Btn("刷新",()=>Go(1),2));
  if(virusView==3){
   Results(new[]{"事件|Name|1.5","类别|Kind|1.1","时间|When|2","编号|Note|1.2"},false,
    Btn("处理活动威胁",ReviewThreats),Btn("保护历史",()=>C.Launch("windowsdefender://history")),Btn("引擎详情",ShowIntelligence),Security());
   var view=table;
   async void events(){
    try{var rows=await Task.Run(()=>Shield.Events());if(table==view)LoadRows(rows);}
    catch(Exception ex){if(table==view)Status(C.Human(ex),true);}
   }
   events();return;
  }
  if(virusView==2){
   Results(new[]{"文件|Name|1.3","来源|Kind|1","隔离时间|When|1.3","原位置|Path|2"},false,
    Btn("恢复所选",()=>ReleaseThreats(false)),Btn("永久清除",()=>ReleaseThreats(true),4));
   var view=table;
   async void read(){
    try{var rows=await Task.Run(()=>Vault.Isolated());if(table==view){LoadRows(rows);Status("本机账户加密隔离  ·  "+rows.Count+" 项。恢复会重新放回原位置。");}}
    catch(Exception ex){if(table==view)Status(C.Human(ex),true);}
   }
   read();return;
  }
  var report=C.Get<ScanReport>(virusView==0?LocalScan.Manual:LocalScan.Scheduled);
  Results(new[]{"命中文件|Name|1.4","检测引擎|Kind|1.4","大小|Value|0.8","规则与依据|Note|1.7","路径|Path|2.0"},false,
   Btn("扫描报告",()=>Message("扫描报告",report.Summary==""?"还没有这类扫描记录。":report.Details()),3),
   Btn("隔离所选",()=>TreatThreats(report,false),1),Btn("永久删除",()=>TreatThreats(report,true),4),
   Btn("打开隔离区",()=>{virusView=2;Go(1);},2));
  LoadRows(report.Items.Select(x=>x.Row()));
  Status(report.Summary==""?(virusView==0?"选择文件、目录或快速扫描开始检查。命中项目会显示在这里。":"空闲快扫和可移动盘扫描完成后，可在这里查看最近一次报告。"):
    report.Started+"    "+report.Summary,report.Errors>0||report.Items.Count>0);
 }
 void TreatThreats(ScanReport report,bool remove){
  var rows=ChosenRows();var hits=rows.Select(x=>report.Items.Single(p=>C.Eq(x.Path,p.Path)&&p.Hash==x.Key)).ToArray();
  string action=remove?"永久删除":"加密隔离";
  if(!Dialog(action+"  ·  "+hits.Length+" 项",
   (remove?"删除后无法从清晏恢复。":"仅当前 Windows 账户能恢复隔离副本。")+
   "\n请先核实来源，规则命中可能误报。清晏会逐项复核文件身份与内容，跳过变化或受保护的文件。\n\n"+
   string.Join("\n",hits.Select(x=>x.Path+"  ·  "+x.Engine)),action))return;
  var name=virusView==0?LocalScan.Manual:LocalScan.Scheduled;
  Run(w=>{
   var error=new List<string>();int done=0;
   foreach(var hit in hits){
    if(w.Stop)break;
    try{Vault.HandleThreat(hit,remove,w);report.Items.Remove(hit);done++;}
    catch(OperationCanceledException){break;}
    catch(Exception ex){error.Add(hit.Path+"    "+C.Human(ex));}
   }
   string result=action+" "+done+" 项，未完成 "+(hits.Length-done)+" 项";
   report.Notes.Add(result);if(C.Get<ScanReport>(name).Started==report.Started)C.Put(name,report);
   return result+(error.Count>0?"\n"+string.Join("\n",error.Take(15)):"");
  },s=>{Go(1);if(s.Contains("\n"))Message("处理结果",s);else Status(s);},true);
 }
 void ReleaseThreats(bool remove){
  var rows=ChosenRows();string act=remove?"永久清除":"恢复原件";
  if(!Dialog(act+"  ·  "+rows.Length+" 项",(remove?"将彻底清除选中的隔离副本。":"恢复可能把危险文件放回原处。请只恢复确认安全的文件。")+"\n\n"+
   string.Join("\n",rows.Select(x=>x.Path)),act))return;
  Run(w=>{
   var errors=new List<string>();int n=0;
   foreach(var row in rows){
    if(w.Stop)break;
    try{Vault.FromIsolation(row,remove,w);n++;}catch(OperationCanceledException){break;}catch(Exception ex){errors.Add(C.Human(ex));}
   }
   return act+" "+n+" 项"+(errors.Count>0?"\n"+string.Join("\n",errors.Take(10)):"");
  },s=>{Go(1);if(s.Contains("\n"))Message("处理结果",s);else Status(s);},true);
 }
}
