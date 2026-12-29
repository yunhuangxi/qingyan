using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
public static partial class Programs{
 public static List<Row> List(bool detail=true)=>Inventory(false).Installed;
 public static List<Row> Remnants(Row app)=>InspectApp(app,new Work()).Confirmed.Cast<Row>().ToList();
 public static string Updates(){
 string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\winget.exe");
 if(C.Admin)throw new Exception("请用普通权限查询可用更新");
 if(!File.Exists(path))throw new Exception("未找到系统应用安装程序 WinGet");
 return C.Proc(path,"upgrade --disable-interactivity",100000,true);}
}
public class StartupRow:Row{
 public string Location,ValueName,Command,Method,Approval,Sub,Original,Account;
 public bool IsOn;
 public string Token=>C.Hash(Kind+"|"+Location+"|"+Name+"|"+Command);
}
public static class Startup{
 const string ms=@"SOFTWARE\Microsoft\Windows\CurrentVersion\";
 const string approve=ms+@"Explorer\StartupApproved\";
 static string[] hints(string p,string text,string category){
 string s=(p+" "+text).ToLowerInvariant();
 if(new[]{"securityhealth","windows defender","msmpeng","kaspersky","huorong","火绒","antivirus","security center","安全中心","安全服务"}.Any(s.Contains))return new[]{"建议保留","安全防护或状态通知","防护或安全提醒可能缺失"};
 if(new[]{"onedrive","dropbox","baidunetdisk","坚果云","云盘","icloud","syncthing"}.Any(s.Contains))return new[]{"按需开启","自动同步文件和本地更改","需手动开启，文件可能延迟同步"};
 if(new[]{"wechat","weixin","微信","qq.exe","teams","dingtalk","feishu","飞书","钉钉","telegram","discord","slack"}.Any(s.Contains))return new[]{"按需开启","登录后接收消息和通话","打开客户端前可能收不到消息或来电"};
 if(new[]{"nvidia","realtek","intel","amd ","touchpad","synaptics","bluetooth","hotkey","audio","打印","声卡"}.Any(s.Contains))return new[]{"建议保留","提供硬件配套功能或控制面板","可能影响热键、声音、显示或设备管理"};
 if(new[]{"msedge","chrome","browser","浏览器"}.Any(s.Contains))return new[]{"可按需关闭","预热浏览器并允许扩展后台工作","网页通知和扩展后台任务可能推迟，首次打开可能稍慢"};
 if(new[]{"onenote","wpscloud","wpscenter","officehub"}.Any(s.Contains))return new[]{"按需开启","预载办公工具、便签或云协作组件","手动启动后再同步，快速记录入口可能不可用"};
 if(new[]{"steam","epicgames","battle.net","spotify","music","游戏中心","launcher"}.Any(s.Contains))return new[]{"可按需关闭","预载客户端并检查内容更新","改为手动打开，首次启动可能稍慢"};
 if(new[]{"update","updater","upgrade","更新","升级"}.Any(s.Contains))return new[]{"核实后决定","检查或安装软件补丁","可能错过安全修复，需定期手动更新"};
 if(new[]{"vpn","proxy","clash","wireguard","tailscale"}.Any(s.Contains))return new[]{"按需开启","建立网络隧道或代理连接","依赖此网络的连接可能失效"};
 if(C.Core(p)||category=="驱动"||category=="系统服务")return new[]{"建议保留","系统、设备或服务功能随触发条件运行","可能导致依赖服务、设备或登录功能异常"};
 if(category=="外壳扩展")return new[]{"按需核实","资源管理器按需加载扩展","右键菜单或文件预览功能可能缺失"};
 if(category=="计划任务")return new[]{"核对触发器","按任务的触发条件执行","对应定时维护或应用后台任务将停止"};
 return new[]{"待核实","由该入口调用程序","不再由此入口启动，其他依赖与用途尚未核实"};}
 static string Link(string x){if(!x.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))return x;return C.Safe(()=>{dynamic sh=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));dynamic ln=sh.CreateShortcut(x);return (string)ln.TargetPath;},x);}
 public static List<StartupRow> Scan(Work work,bool deep=true){
 var list=new List<StartupRow>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 void gap(string where,Exception e){list.Add(new StartupRow{Name=where,Kind="范围提示",Note=C.Human(e),Value="未读取",More="该来源未得到完整结果。可在管理员窗口重试。",Path=""});}
 void add(string n,string k,string cmd,string loc,bool enabled=true,string action="",string sub="",string key="",string ap="",string desc=""){
 if(!seen.Add(k+"|"+loc+"|"+n+"|"+cmd))return;
 string p=Link(C.Exe(cmd));if(!C.Local(p))p="";
 if(action=="run")try{using(var h=(sub=="机器"?Registry.LocalMachine:Registry.CurrentUser).OpenSubKey(ap)){
 var b=h?.GetValue(key) as byte[];if(b!=null&&b.Length>0)enabled=(b[0]&1)==0;}}catch{action="";}
 var advice=hints(p,n,k);if(p!=""&&C.Core(p)||advice[0]=="建议保留"||advice[1].StartsWith("系统")||n=="Qingyan")action="";
 if(n=="Qingyan")advice=new[]{"按需开启","监视新增启动项与广告窗口","清晏托盘将不再自动启动，可在设置中恢复"};
 var info="来源  "+loc+"\n"+desc+"\n开启  "+advice[1]+"。\n关闭  "+advice[2]+"。\n"+(cmd==""?"":"目标  "+cmd);
 list.Add(new StartupRow{Name=n,Kind=k,Value=enabled?"已启用":"已禁用",Note=advice[0],Path=p,Location=loc,ValueName=key,Command=cmd,IsOn=enabled,Method=action,Approval=ap,Sub=sub,More=info});}
 work.Info="检查登录项、启动目录与已加载的用户配置";
 var user=System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
 var users=Registry.Users.GetSubKeyNames().Where(x=>x.StartsWith("S-1-5-21-")&&!x.EndsWith("_Classes")&&x!=user).ToList();
 foreach(var acct in new[]{"当前用户","机器"}.Concat(users)){
 var machine=acct=="机器";bool other=!machine&&acct!="当前用户";
 using(var hive=RegistryKey.OpenBaseKey(machine?RegistryHive.LocalMachine:other?RegistryHive.Users:RegistryHive.CurrentUser,RegistryView.Default)){
 string pre=other?acct+@"\":"";
 foreach(string path in new[]{ms+"Run",ms+"RunOnce",ms+@"Policies\Explorer\Run",ms+"RunOnceEx",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce",@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Windows",ms+@"Explorer\StartupApproved\StartupTasks"}){
 try{using(var reg=hive.OpenSubKey(pre+path)){if(reg==null)continue;foreach(string name in reg.GetValueNames()){
 if(path.EndsWith(@"\Windows")&&!C.Eq(name,"load")&&!C.Eq(name,"run")&&!C.Eq(name,"AppInit_DLLs"))continue;
 object val=reg.GetValue(name);if(path.EndsWith("StartupTasks")){var a=val as byte[];add(name,"应用启动任务","",acct+@"\"+path,a==null||a.Length<1||(a[0]&1)==0);continue;}
 if(C.Text(val)=="")continue;
 bool logon=path.EndsWith(@"\Run")&&!path.Contains("Policies");
 add(name,logon?"登录项":path.EndsWith("RunOnce")?"单次登录":"登录配置",C.Text(val),acct+@"\"+path,true,logon&&!other?"run":"",acct,name,approve+(path.Contains("WOW6432")?"Run32":"Run"));}}}catch(Exception e){gap(path,e);}
 }
 string dir=other?C.Safe(()=>C.Text(hive.OpenSubKey(pre+ms+@"Explorer\Shell Folders")?.GetValue("Startup")),""):Environment.GetFolderPath(machine?Environment.SpecialFolder.CommonStartup:Environment.SpecialFolder.Startup);
 if(dir!=""&&C.Local(dir))try{foreach(string f in Directory.GetFiles(dir))if(!C.Eq(Path.GetFileName(f),"desktop.ini"))add(Path.GetFileName(f),"启动目录",f,dir,true,other?"":"run",acct,Path.GetFileName(f),approve+"StartupFolder");}catch(Exception e){gap(dir,e);}
 if(!machine&&deep)try{using(var pk=hive.OpenSubKey(pre+@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData")){
 if(pk!=null)foreach(string package in pk.GetSubKeyNames())using(var a=pk.OpenSubKey(package)){foreach(string id in a.GetSubKeyNames())using(var s=a.OpenSubKey(id)){
 object st=s?.GetValue("State");if(st!=null)add(id,"应用启动任务","",acct+@"\"+package,C.Text(st)=="2"||C.Text(st)=="6",desc:"系统状态 "+st);}}}}catch(Exception ex){gap("应用启动任务",ex);}
 }}
 if(!deep)return list;
 work.Check();work.Info="检查服务、驱动和系统登录配置";
 foreach(string kind in new[]{"Win32_Service","Win32_SystemDriver"})try{
 foreach(var s in C.Wmi("SELECT Name,DisplayName,StartMode,PathName,Description,State FROM "+kind)){
 string mode=C.Read(s,"StartMode");if(mode=="Manual")continue;add(C.Read(s,"DisplayName")+"  ("+C.Read(s,"Name")+")",kind=="Win32_Service"?"系统服务":"驱动",C.Read(s,"PathName"),@"HKLM\SYSTEM\CurrentControlSet\Services\"+C.Read(s,"Name"),mode!="Disabled",desc:mode+" · "+C.Read(s,"State")+"  "+C.Read(s,"Description"));}}catch(Exception e){gap(kind,e);}
 foreach(var sub in new[]{@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon",@"SYSTEM\CurrentControlSet\Control\Session Manager",@"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved"}){
 try{using(var key=Registry.LocalMachine.OpenSubKey(sub)){if(key==null)continue;
 foreach(string n in key.GetValueNames()){
 var val=key.GetValue(n);if(sub.EndsWith("Approved")){
 using(var c=Registry.ClassesRoot.OpenSubKey(@"CLSID\"+n+@"\InprocServer32"))if(c!=null)add(C.Text(val),"外壳扩展",C.Text(c.GetValue(null)),sub+@"\"+n,desc:"已注册扩展，可能按需加载");}
 else if(new[]{"Shell","Userinit","Taskman","AppSetup","BootExecute","SetupExecute","Execute"}.Contains(n))add(n,"系统登录",val is string[]?string.Join(" ",(string[])val):C.Text(val),sub);
 }}}catch(Exception e){gap(sub,e);}}
 work.Check();work.Info="枚举计划任务，包含隐藏任务";
 try{
 dynamic svc=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));svc.Connect();
 void tasks(dynamic folder){work.Check();
 try{foreach(dynamic t in folder.GetTasks(1))try{
 string path=t.Path;string desc=C.Limit(C.Text(t.Definition.RegistrationInfo.Description),240);var cmds=new List<string>();var triggers=new List<string>();
 foreach(dynamic a in t.Definition.Actions)cmds.Add(a.Type==0?(string)a.Path:"COM 或其他动作");
 foreach(dynamic a in t.Definition.Triggers)triggers.Add(new Dictionary<int,string>{{0,"事件"},{1,"定时"},{2,"每日"},{3,"每周"},{6,"空闲"},{8,"开机"},{9,"登录"},{11,"注册"},{12,"会话变化"}}.TryGetValue((int)a.Type,out string name)?name:"其他");
 string file=cmds.FirstOrDefault()??"";
 add((string)t.Name,"计划任务",file,path,(bool)t.Enabled,(!path.StartsWith(@"\Microsoft\",StringComparison.OrdinalIgnoreCase)&&C.Local(C.Exe(file))&&!C.Core(C.Exe(file)))?"task":"",desc:"触发  "+string.Join(" / ",triggers)+"    "+desc+"\n"+string.Join("   ",cmds));
 }catch(Exception ex){gap("单项任务",ex);}
 foreach(dynamic child in folder.GetFolders(0))tasks(child);
 }catch(OperationCanceledException){throw;}catch(Exception e){gap("任务文件夹",e);}}
 tasks(svc.GetFolder(@"\"));
 }catch(OperationCanceledException){throw;}catch(Exception e){gap("计划任务",e);}
 work.Info="检查永久事件订阅与其他账户覆盖";
 try{foreach(var ob in C.Wmi("SELECT * FROM __FilterToConsumerBinding",@"root\subscription"))add(C.Read(ob,"Consumer"),"WMI 订阅","",C.Read(ob,"Filter"));}catch(Exception e){gap("WMI 事件",e);}
 try{using(var pl=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList"))foreach(string sid in pl.GetSubKeyNames().Where(x=>x.StartsWith("S-1-5-21-")&&x!=user&&!users.Contains(x)))gap(sid,new Exception("用户配置尚未加载，未读取该账户私有启动项"));}catch{}
 return list;}
 public static void Toggle(StartupRow row){
 if(row.Method!="run"&&row.Method!="task")throw new Exception("该项仅供核对，请在对应的系统管理页调整");
 if(row.Method=="task"){
 if(row.Location.StartsWith(@"\Microsoft\",StringComparison.OrdinalIgnoreCase)||C.Core(row.Path))throw new Exception("系统任务受保护");
 dynamic a=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));a.Connect();dynamic t=a.GetFolder(@"\").GetTask(row.Location);
 if((bool)t.Enabled!=row.IsOn||(string)t.Definition.Actions[1].Path!=row.Command)throw new Exception("任务已改变，请刷新");
 t.Enabled=!row.IsOn;if((bool)t.Enabled==row.IsOn)throw new Exception("系统没有接受更改");}
 else{
 if((row.Sub!="机器"&&row.Sub!="当前用户")||!new[]{approve+"Run",approve+"Run32",approve+"StartupFolder"}.Contains(row.Approval)||row.ValueName=="Qingyan")throw new Exception("只读");
 if(row.Sub=="机器"&&!C.Admin)throw new Exception("本机范围需管理员权限");
 using(var hive=row.Sub=="机器"?RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Default):RegistryKey.OpenBaseKey(RegistryHive.CurrentUser,RegistryView.Default))
 {
 if(row.Approval==approve+"StartupFolder"){
 var dir=Environment.GetFolderPath(row.Sub=="机器"?Environment.SpecialFolder.CommonStartup:Environment.SpecialFolder.Startup);
 if(!C.Eq(row.Location,dir)||!C.Eq(row.Command,Path.Combine(dir,row.ValueName))||!File.Exists(row.Command)||!C.Eq(Link(row.Command),row.Path))throw new Exception("启动文件已变化，请刷新");
 }else{
 var source=row.Approval==approve+"Run"?ms+"Run":@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
 using(var reg=hive.OpenSubKey(source)){
 var current=reg?.GetValue(row.ValueName) as string;
 if(string.IsNullOrWhiteSpace(current)||C.Text(current)!=row.Command||!C.Eq(row.Location,row.Sub+@"\"+source))throw new Exception("启动项已变化，请刷新后再操作");}}
 using(var k=hive.CreateSubKey(row.Approval)){
 var state=k.GetValue(row.ValueName);if(state!=null&&!(state is byte[]))throw new Exception("启动状态格式不受支持");
 var b=state as byte[];if(b!=null&&b.Length!=12)throw new Exception("此 Windows 版本的状态格式不受支持");
 if((b==null||b[0]%2==0)!=row.IsOn)throw new Exception("此项已变化，请先刷新");
 if(b!=null&&b[0]!=2&&b[0]!=3&&b[0]!=6&&b[0]!=7)throw new Exception("此项由系统管理");
 var next=new byte[12];next[0]=(byte)((b!=null&&b[0]>=6?6:2)+(row.IsOn?1:0));if(row.IsOn)BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(next,4);
 k.SetValue(row.ValueName,next,RegistryValueKind.Binary);if(!next.SequenceEqual((byte[])k.GetValue(row.ValueName)))throw new Exception("更改未能写入");
 }}}
 var backup=C.Get<Dictionary<string,bool>>("switches.json");if(!backup.ContainsKey(row.Token))backup[row.Token]=row.IsOn;else if(backup[row.Token]==!row.IsOn)backup.Remove(row.Token);C.Put("switches.json",backup);
 C.Log("启动管理",(row.IsOn?"已禁用 · ":"已启用 · ")+row.Name,row.Location);}
 public static string Signature(string path){
 if(!C.Local(path)||!File.Exists(path))return "未能读取文件";
 try{var certificate=new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
 string author=certificate.GetNameInfo(X509NameType.SimpleName,false);
 return author+" · "+(Trust.Verify(path)?"嵌入签名验证通过":"签名未通过本机离线验证");
 }catch{return "未找到可读的嵌入签名，可能使用目录签名";}}
}
static class Trust{
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct FI{public uint cb;public string file;public IntPtr h,subject;}
 [StructLayout(LayoutKind.Sequential)]struct DT{public uint cb;public IntPtr policy,sip;public uint ui,rev,choice;public IntPtr data;public uint action;public IntPtr state,url;public uint flags,context;public IntPtr settings;}
 [DllImport("wintrust.dll",ExactSpelling=true)] static extern int WinVerifyTrust(IntPtr hwnd,ref Guid id,ref DT data);
 public static bool Verify(string p){var f=new FI{cb=(uint)Marshal.SizeOf(typeof(FI)),file=p};var ptr=Marshal.AllocHGlobal((int)f.cb);Marshal.StructureToPtr(f,ptr,false);
 try{Guid g=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");var t=new DT{cb=(uint)Marshal.SizeOf(typeof(DT)),ui=2,choice=1,data=ptr,flags=0x1000};return WinVerifyTrust(new IntPtr(-1),ref g,ref t)==0;}finally{Marshal.DestroyStructure(ptr,typeof(FI));Marshal.FreeHGlobal(ptr);}}
}
