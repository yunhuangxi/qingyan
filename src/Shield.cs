using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.Text;
using System.Management;
using Microsoft.Win32;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
public class GuardState{
 public string Mode="待核实",Database="未读取",Last="未读取",Status="防护待确认",Reason="尚未获取系统防护状态";
 public string Updated="未记录",Engine="",Network="";
 public DateTime? SignatureTime;
 public readonly List<string> Threats=new List<string>();
 public bool Good,Alert,Known,ThreatsKnown; public int Age=-1;
}
public static partial class Shield{
 const string ns=@"root\Microsoft\Windows\Defender";
 static string Date(string s)=>C.Safe(()=>ManagementDateTimeConverter.ToDateTime(s).ToString("yyyy-MM-dd HH:mm"),"未记录");
 public static GuardState Read(){
 var x=new GuardState();
 try{foreach(var s in C.Wmi("SELECT * FROM MSFT_MpComputerStatus",ns)){
 x.Mode=C.Read(s,"AMRunningMode");if(x.Mode=="")x.Mode="Defender";x.Last=Date(C.Read(s,"QuickScanEndTime"));
 x.Database=C.Read(s,"AntivirusSignatureVersion");if(!int.TryParse(C.Read(s,"AntivirusSignatureAge"),out x.Age))x.Age=-1;
 x.Engine=C.Read(s,"AMEngineVersion");x.Network=C.Read(s,"NISSignatureVersion");
 string stamp=C.Read(s,"AntivirusSignatureLastUpdated");
 x.Updated=Date(stamp);x.SignatureTime=C.Safe<DateTime?>(()=>ManagementDateTimeConverter.ToDateTime(stamp),null);
 x.Good=C.Read(s,"RealTimeProtectionEnabled")=="True"&&C.Read(s,"AntivirusEnabled")=="True";x.Known=true;
 x.Status=x.Good?"实时防护已开启":"实时防护待确认";x.Reason=x.Good?"Microsoft Defender 正在提供实时防护":"请到 Windows 安全中心检查当前防护提供程序";
 if(x.Age>7){x.Status="病毒库待更新";x.Reason="病毒库已超过 7 天，请更新安全情报";x.Alert=true;}
 }
 foreach(var s in C.Wmi("SELECT * FROM MSFT_MpThreat",ns)){
 string active=C.Read(s,"IsActive");if(active=="False")continue;
 string id=C.Read(s,"ThreatID");if(active!="True"||string.IsNullOrEmpty(id))throw new InvalidDataException("威胁清单不完整");
 x.Threats.Add(id+"  ·  "+C.Read(s,"ThreatName"));x.Alert=true;x.Status="发现待处理威胁";x.Reason="请核对活动威胁及保护历史";}
 x.Threats.Sort(StringComparer.Ordinal);x.ThreatsKnown=true;
 }catch(Exception e){x.Reason="未能完整核对防护信息 · "+C.Human(e);if(x.Known)x.Status="状态需复核";x.Good=false;}
 return x;}
 public static List<Row> Events(int max=80){
 var list=new List<Row>();try{
 var q=new EventLogQuery(@"Microsoft-Windows-Windows Defender/Operational",PathType.LogName,"*[System[(EventID=1116 or EventID=1117 or EventID=1118 or EventID=1119 or EventID=1000 or EventID=1001 or EventID=1002 or EventID=1005 or EventID=5001)]]"){ReverseDirection=true};
 using(var r=new EventLogReader(q)){for(int n=0;n<max;n++){using(var e=r.ReadEvent()){if(e==null)break;
 string s=new Dictionary<int,string>{{1116,"发现威胁"},{1117,"已执行处置"},{1118,"处置失败"},{1119,"处置异常"},{1000,"扫描开始"},{1001,"扫描完成"},{1002,"扫描中止"},{1005,"扫描失败"},{5001,"实时防护关闭"}}[e.Id];
 string details=C.Safe(()=>e.FormatDescription(),"系统未提供详细信息");
 list.Add(new Row(s,e.Id>=1116&&e.Id<=1119?"威胁事件":"引擎事件",e.TimeCreated?.ToString("MM-dd HH:mm"),"事件 "+e.Id,"",details){When=e.TimeCreated?.ToString("yyyy-MM-dd HH:mm:ss"),Key=e.RecordId.ToString(),Warn=e.Id==1116||e.Id==1118||e.Id==1119||e.Id==5001});}}}
 }catch(Exception e){list.Add(new Row("系统日志不可用","权限提示","未读取",e.Message));}return list;}
 public static string Scan(int type,string path="",Work w=null){
 var s=Read();if(!s.Known)throw new Exception(s.Reason);
 if(type<0||type>3)throw new ArgumentOutOfRangeException(nameof(type));
 string tool=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Windows Defender\MpCmdRun.exe");
 if(!File.Exists(tool))throw new Exception("未找到 Defender 命令行工具，请打开 Windows 安全中心");
 string label=new[]{"更新安全情报","快速扫描","全盘扫描","指定扫描"}[type];string args=type==0?"-SignatureUpdate":"-Scan -ScanType "+type;
 if(type==3){var p=Files.Normalize(path);if(!File.Exists(p)&&!Directory.Exists(p))throw new Exception("扫描路径无效");args+=" -File "+C.Quote(p);}
 string note="";
 if(type!=0&&C.Opt.UpdateBeforeScan&&NeedsUpdate(s,DateTime.Now)){
 try{note=AutoUpdate(w)+"  ·  ";}
 catch(Exception e){note="更新失败，继续使用本机病毒库  ·  ";C.Log("病毒防护",note,C.Human(e),true);}}
 C.Log("病毒防护",label+" · 已请求",path);
 if(w!=null)w.Info="Defender 正在"+label+"，耗时取决于扫描范围";
 try{var msg=C.Proc(tool,args,type==0?900000:86400000,false);C.Log("病毒防护",label+" · 引擎已返回",C.Limit(msg,400));
 var now=Read();
 string result=type==0?UpdateResult(s,now):note+label+"已结束  ·  "+ThreatSummary(now);
 C.Log("病毒防护",result,"",now.Alert);return result;}
 catch(Exception e){C.Log("防护异常",label+"未正常结束",C.Human(e),true);throw;}}
}
public class WinRow:Row{public string Class,Title;public int Pid;public IntPtr Handle;}
public static class WindowWatch{
 public delegate bool EnumCallback(IntPtr h,IntPtr l);
 [DllImport("user32.dll")]static extern bool EnumWindows(EnumCallback cb,IntPtr l);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int p);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder a,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder a,int n);
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint f);
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int cmd,IntPtr a,IntPtr b);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out Rectangle r);
 [DllImport("user32.dll")]static extern int GetSystemMetrics(int n);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int ix);
 public static bool Full(){var h=GetForegroundWindow();if(h==IntPtr.Zero||!GetWindowRect(h,out var r))return false;
 return r.X<=0&&r.Y<=0&&r.Width>=GetSystemMetrics(0)&&r.Height>=GetSystemMetrics(1)&&(GetWindowLong(h,-16)&0x00C00000)==0;}
 public static WinRow Info(IntPtr h){
 if(h==IntPtr.Zero||!IsWindowVisible(h)||h!=GetAncestor(h,2))return null;
 GetWindowThreadProcessId(h,out int id);if(id<=4||id==self)return null;
 var cl=new StringBuilder(256);var t=new StringBuilder(500);GetClassName(h,cl,256);GetWindowText(h,t,500);
 var name=cl.ToString();var title=t.ToString().Trim();if(name==""||name=="Progman"||name=="WorkerW"||name.StartsWith("Shell_")||name=="IME"||name=="tooltips_class32")return null;
 string p=C.LocalExe(id);if(!C.Local(p)||C.Eq(p,C.Bin))return null;
 var z=new WinRow{Class=name,Title=title,Pid=id,Handle=h,Name=title!=""?title:"无标题窗口",Value="PID "+id,Path=p,Note=Path.GetFileName(p),More="窗口类  "+name+"\n限定此程序和窗口标题，不会终止整个进程。"};
 z.Kind=Protected(z)?"受保护":Ad(z)?"疑似推广":"应用窗口";return z;}
 static readonly int self=Process.GetCurrentProcess().Id;
 public static List<WinRow> All(){var l=new List<WinRow>();EnumWindows((h,x)=>{var z=C.Safe(()=>Info(h));if(z!=null)l.Add(z);return true;},IntPtr.Zero);return l;}
 public static WinRow Capture()=>Info(GetAncestor(WindowFromPoint(Cursor.Position),2));
 static bool Has(string text,params string[] terms)=>terms.Any(s=>text.IndexOf(s,StringComparison.OrdinalIgnoreCase)>=0);
 public static bool Protected(WinRow z)=>!C.Local(z.Path)||C.Core(z.Path)||z.Class=="#32770"||Has(z.Title,"保存","登录","登入","密码","验证","确认","文件","安全","更新系统","付款","身份","权限","授权","save","sign in","password","security","login","confirm","支付","卸载","安装程序")||Has(z.Note??Path.GetFileName(z.Path),"defend","security","huorong","hips","kaspersky","avp.exe","antivirus","msmpeng","360safe","360tray","360sd","smartscreen","credential","windowssecurity","msiexec","consent","systemsettings","winlogon");
 public static bool Ad(WinRow z)=>Has(z.Title,"热点资讯","今日热点","精选推荐","精彩推荐","每日推荐","推广广告","广告推广","今日推荐","限时特惠","热门资讯","每日资讯","热门推荐","产品推荐","广告弹窗","开屏广告","会员特惠");
 public static bool Dedicated(WinRow z)=>Has(Path.GetFileName(z.Path),"adpopup","notifylauncher","popnews","advertpopup","mininews","news_popup","popad","sogoumininews");
 static bool Match(Rule r,WinRow z)=>C.Eq(z.Path,r.File)&&r.Class==z.Class&&(r.Title==z.Title||r.Action=="放行"&&r.Title=="*");
 public static bool ShouldClose(WinRow z,List<Rule> rules){
 if(Protected(z)||rules.Any(r=>r.Action=="放行"&&Match(r,z)))return false;
 return rules.Any(r=>r.Action=="拦截"&&Match(r,z))||Dedicated(z)&&Ad(z);}
 public static bool Close(WinRow z){var n=Info(z.Handle);if(n==null||n.Pid!=z.Pid||n.Title!=z.Title||n.Class!=z.Class||!C.Eq(n.Path,z.Path)||Protected(n))return false;
 return PostMessage(z.Handle,0x10,IntPtr.Zero,IntPtr.Zero);}
 public static FileRow Component(Row row){
 string p=row.Path;var app=new WinRow{Path=p,Note=Path.GetFileName(p),Title=row.Name};
 if(C.Admin||!C.Local(p)||!C.Under(p,Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))||!p.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||Protected(app)||!Dedicated(app)||!Ad(app))throw new Exception("仅可移走当前用户本地目录中、与广告窗口匹配的独立推广程序。其他来源可用卸载或禁用启动项。");
 if(!ReadRules().Any(r=>r.Action=="拦截"&&C.Eq(r.File,p)&&r.Title==row.Name))throw new Exception("请先通过窗口捕获确认来源并添加拦截规则");
 Files.Guard(p);var fi=new FileInfo(p);if(!fi.Exists)throw new Exception("该文件已经不存在");
 var f=new Item{P=p,S=fi.Length,Stamp=fi.LastWriteTimeUtc.ToFileTimeUtc(),Attr=(uint)fi.Attributes,Cat=6};
 var z=new FileRow(f,C.Opt);if(!z.Allowed)throw new Exception(z.Note);using(Files.Open(f,out string id,false,true))z.Identity=id;z.Kind="独立推广组件";return z;}
 public static List<Rule> ReadRules(){
 try{
 var list=C.Parse<List<Rule>>(File.ReadAllText(C.Data("rules.json")));
 if(list==null||list.Any(r=>r==null||!C.Local(r.File)||string.IsNullOrEmpty(r.Class)||string.IsNullOrEmpty(r.Title)||(r.Action!="放行"&&r.Action!="拦截")))throw new InvalidDataException();
 return list;
 }catch(FileNotFoundException){return new List<Rule>();}
 catch{throw new IOException("窗口规则损坏或不可读取，已保留原文件并暂停拦截。");}}
 public static void Add(WinRow z,string action){
 if(action=="拦截"&&(Protected(z)||z.Title.Length<2))throw new Exception("受保护或无标题窗口不允许自动关闭");
 var rules=ReadRules();
 if(action=="拦截"&&rules.Any(r=>Match(r,z)&&r.Action=="放行"&&r.Title=="*"))throw new Exception("此窗口类已全部放行，请先移除放行规则。");
 rules.RemoveAll(r=>Match(r,z)&&r.Title==z.Title);rules.Add(new Rule{File=z.Path,Class=z.Class,Title=z.Title,Action=action});C.Put("rules.json",rules);}
 public delegate void EventHandler(IntPtr h,uint e,IntPtr w,int obj,int child,uint tid,uint time);
 [DllImport("user32.dll")]public static extern IntPtr SetWinEventHook(uint eMin,uint eMax,IntPtr mod,EventHandler f,uint pid,uint thread,uint flags);
 [DllImport("user32.dll")]public static extern bool UnhookWinEvent(IntPtr hook);
}
public static class Resident{
 static string Id=>@"Local\Qingyan.Tray."+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value+(C.Eq(Environment.GetEnvironmentVariable("LOCALAPPDATA"),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))?"":".Profile");
 public static bool Running{get{try{using(var m=Mutex.OpenExisting(Id))return true;}catch{return false;}}}
 public static bool OtherFolder(){
 if(!Running)return false;
 bool other=false,own=false;
 using(var here=Process.GetCurrentProcess()){
 foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(TrayPath)))using(p){
 if(C.Safe(()=>p.SessionId,-1)!=here.SessionId)continue;
 string path=C.Safe(()=>p.MainModule.FileName,"");
 if(C.Eq(path,TrayPath))own=true;else if(C.Local(path))other=true;}}
 return other&&!own;}
 public static void Exit(){try{using(var e=EventWaitHandle.OpenExisting(Id+".Stop"))e.Set();}catch{}}
 public static void Start(){Run();}
 public static bool Login{get{using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))return C.Eq(C.Text(k?.GetValue("Qingyan")),C.Quote(TrayPath));}
 set{using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){if(value)k.SetValue("Qingyan",C.Quote(TrayPath));else if(Login)k.DeleteValue("Qingyan",false);}}}
 static DateTime Stamp(string p)=>C.Safe(()=>File.GetLastWriteTime(C.Data(p)),DateTime.MinValue);
 public static string TrayPath=>Path.Combine(Path.GetDirectoryName(C.Bin),"清晏守护.exe");
 public static void Run(){if(!C.Admin&&!Running){if(!File.Exists(TrayPath))throw new Exception("缺少清晏守护.exe，请完整解压程序");C.Launch(TrayPath);}}
 public static void Maintain(string mode){
 if(C.Admin)return;
 if(mode=="ai"){AI.Due();return;}
 using(var m=new Mutex(true,Id+".Work",out bool ok)){if(!ok)return;
 var o=C.Opt;var w=new Work();
 if(mode=="definitions"){if(o.UpdateBeforeScan)LocalScan.Update(o,w,false);return;}
 if(o.Monitor&&(mode=="idle"||mode=="watch")){try{bool deep=(DateTime.Now-Stamp("extended")).TotalHours>=6;var snap=Startup.Scan(w,deep).Where(r=>r.Kind!="范围提示").ToList();
 bool basic(StartupRow x)=>x.Kind=="登录项"||x.Kind=="登录配置"||x.Kind=="单次登录"||x.Kind=="启动目录";
 Watch("logon",snap.Where(basic).GroupBy(x=>x.Token).ToDictionary(x=>x.Key,x=>x.First().Name+" · "+x.First().Kind));
 if(deep){Watch("extended",snap.Where(x=>!basic(x)).GroupBy(x=>x.Token).ToDictionary(x=>x.Key,x=>x.First().Name+" · "+x.First().Kind));C.Write(C.Data("extended"),C.Now);}
 var soft=Programs.List();Watch("apps",soft.GroupBy(x=>C.Hash(x.Name+x.Value+x.Note)).ToDictionary(x=>x.Key,x=>x.First().Name));
 var evs=Shield.Events(40);string since=C.Safe(()=>File.ReadAllText(C.Data("eventid")),"");
 foreach(var z in evs.TakeWhile(z=>z.Key!=since).Where(z=>z.Warn&&z.Key!=null&&z.When!=null).Take(since==""?1:10))if(since!=""||z.When.StartsWith(C.Day))C.Log("系统防护",z.Name,z.When,true);
 if(evs.Count!=0&&evs[0].Key!=null)C.Write(C.Data("eventid"),evs[0].Key);
 C.Write(C.Data("watch"),C.Now);}catch(Exception e){C.Log("变动监测",e.Message);}}
 if(mode=="idle"){
 C.Write(C.Data("attempt"),C.Now);
 if(o.Daily&&Stamp("quick.ok").Date<=DateTime.Today.AddDays(-Math.Max(1,o.Interval)))try{var scan=LocalScan.Scan(1,"",o,w,true);if(scan.Complete)C.Write(C.Data("quick.ok"),C.Now);}catch{}
 if(o.AutoClean&&Stamp("clean.ok").Date<DateTime.Today)try{
 var selected=Files.IdleCandidates(o,w);
 if(selected.Count>0)Vault.Batch(selected,"恢复区","",null,w,()=>C.Opt.AutoClean);C.Write(C.Data("clean.ok"),C.Now);}catch(Exception e){C.Log("自动整理",e.Message);}}
 else if(o.Usb&&mode.Length==3&&C.Local(mode)&&new DriveInfo(mode).DriveType==DriveType.Removable)LocalScan.Scan(3,mode,o,w,true);
 }}
 static void Watch(string name,Dictionary<string,string> now){
 string file="baseline-"+name+".json";var old=C.Get<Dictionary<string,string>>(file);
 if(old.Count>0){foreach(var v in now.Where(x=>!old.ContainsKey(x.Key)).Take(60))C.Log(name=="apps"?"安装变动":"启动变动","新增或变更 · "+v.Value,"与上次本地快照比较",true);
 foreach(var v in old.Where(x=>!now.ContainsKey(x.Key)).Take(60))C.Log(name=="apps"?"安装变动":"启动变动","已移除或替换 · "+v.Value);}
 C.Put(file,now);}
}
