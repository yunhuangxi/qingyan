using System;
using System.Linq;
using System.Net;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Management;
using Microsoft.Win32.SafeHandles;
public static class Machine{
 [StructLayout(LayoutKind.Sequential)]struct IO{public ulong r,w,o,rb,wb,ob;}
 [DllImport("kernel32.dll")]static extern bool GetProcessIoCounters(SafeProcessHandle h,out IO io);
 [DllImport("kernel32.dll")]static extern SafeProcessHandle OpenProcess(uint access,bool inherit,int id);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(SafeProcessHandle h,uint flags,StringBuilder text,ref int length);
 [DllImport("kernel32.dll")]static extern bool GetProcessTimes(SafeProcessHandle h,out long start,out long exit,out long kernel,out long user);
 static string ImagePath(SafeProcessHandle h,StringBuilder text){
 if(h.IsInvalid)return "";
 text.Clear();int len=text.Capacity;
 if(QueryFullProcessImageName(h,0,text,ref len))return text.ToString();
 return "";}
 public static string ImagePath(int pid){
 if(pid<=4)return "";
 using(var h=OpenProcess(0x1000,false,pid))return ImagePath(h,new StringBuilder(4096));}
 static readonly object processLock=new object();

 static Dictionary<int,Tuple<long,long,long,long>> last=new Dictionary<int,Tuple<long,long,long,long>>();static DateTime stamp;
 public static List<Row> Procs(){lock(processLock)return Snapshot();}
 static List<Row> Snapshot(){
 var buffer=new StringBuilder(4096);
 var now=DateTime.UtcNow;double dt=(now-stamp).TotalSeconds;var rows=new List<Row>();var fresh=new Dictionary<int,Tuple<long,long,long,long>>();
 foreach(var p in Process.GetProcesses())using(p)try{
 long mem=p.WorkingSet64;int id=p.Id;string name=p.ProcessName;
 long cpu=0,born=0;IO io=default(IO);string path="";
 if(id>4)using(var handle=OpenProcess(0x1000,false,id)){
 if(!handle.IsInvalid){
 if(GetProcessTimes(handle,out born,out _,out var kernel,out var user))cpu=kernel+user;
 GetProcessIoCounters(handle,out io);path=ImagePath(handle,buffer);}}
 long rb=(long)io.rb,wb=(long)io.wb;fresh[id]=Tuple.Create(cpu,rb,wb,born);
 bool have=last.TryGetValue(id,out var prev)&&dt>0.01&&cpu>=prev.Item1&&born!=0&&prev.Item4==born&&rb>=prev.Item2&&wb>=prev.Item3;double use=have?Math.Min(100,100*(cpu-prev.Item1)/1e7/dt/Environment.ProcessorCount):0;
 string val=have?"CPU "+use.ToString("0.0")+"%":"采样中",note=have?"读 "+C.Fmt((long)((rb-prev.Item2)/dt))+"/s    写 "+C.Fmt((long)((wb-prev.Item3)/dt))+"/s":"等待第二次采样";
 rows.Add(new Row(name,"PID "+id,val,note,path,"工作集 "+C.Fmt(mem)+"   I/O 包含文件、网络和设备。"){Size=mem,Cpu=use,Rate=have?Math.Max(0,(long)((rb-prev.Item2+wb-prev.Item3)/dt)):0,Key=id.ToString(),Extra=born>0?born.ToString():"",When=C.Fmt(mem)});}catch{}
 last=fresh;stamp=now;return rows.OrderByDescending(z=>z.Size).ToList();}
 [DllImport("iphlpapi.dll")]static extern uint GetExtendedTcpTable(IntPtr buf,ref int size,bool order,int af,int cls,int res);
 [DllImport("iphlpapi.dll")]static extern uint GetExtendedUdpTable(IntPtr buf,ref int size,bool order,int af,int cls,int res);
 static HashSet<string> netRules;static DateTime lastRules;
 static int Port(IntPtr p,int n)=>Marshal.ReadByte(p,n)*256+Marshal.ReadByte(p,n+1);
 static string Ip(IntPtr p,int pos,bool v6){var b=new byte[v6?16:4];Marshal.Copy(IntPtr.Add(p,pos),b,0,b.Length);return v6?"["+new IPAddress(b,(uint)Marshal.ReadInt32(p,pos+16))+"]":new IPAddress(b).ToString();}
 public static List<Row> Connections(){
 var list=new List<Row>();var names=new Dictionary<int,string[]>();
 // Resolve names from one system snapshot. Per-PID ProcessName lookups can each enumerate the full process list.
 foreach(var proc in Process.GetProcesses())using(proc)try{names[proc.Id]=new[]{proc.ProcessName,(string)null};}catch{}
 if(netRules==null||(DateTime.UtcNow-lastRules).TotalSeconds>60){netRules=C.Safe(()=>Rules(),new HashSet<string>());lastRules=DateTime.UtcNow;}var blocked=netRules;
 foreach(bool tcp in new[]{true,false})foreach(int af in new[]{2,23}){
 bool v6=af==23;int n=0;uint call(IntPtr b)=>tcp?GetExtendedTcpTable(b,ref n,true,af,5,0):GetExtendedUdpTable(b,ref n,true,af,1,0);
 call(IntPtr.Zero);if(n<=0)continue;int len=n+4096;var data=Marshal.AllocHGlobal(len);
 try{n=len;if(call(data)!=0){list.Add(new Row("端点表变化，请刷新","读取提示"));continue;}
 int count=Marshal.ReadInt32(data),stride=tcp?(v6?56:24):(v6?28:12);
 for(int i=0;i<count&&4+(i+1)*stride<=len;i++){
 var p=IntPtr.Add(data,4+stride*i);int pid=Marshal.ReadInt32(p,stride-4);if(pid==0)continue;
 int st=tcp?Marshal.ReadInt32(p,v6?48:0):0;
 string local=Ip(p,tcp&&!v6?4:0,v6)+":"+Port(p,v6?20:tcp?8:4);
 string ip=tcp&&st!=2?Ip(p,v6?24:12,v6)+":"+Port(p,v6?44:16):"";
 if(!names.TryGetValue(pid,out var pair))names[pid]=pair=new[]{"已退出",""};
 if(pair[1]==null)pair[1]=ImagePath(pid);
 bool deny=blocked.Contains(pair[1]);var state=st==5?"已连接":st==2?"监听":st==0?"本地端口":"连接变化";
 list.Add(new Row(pair[0],(tcp?"TCP":"UDP")+(v6?"6":"4"),deny?"设有阻止规则":state,ip!=""?ip:local,pair[1],"PID "+pid+"    本机 "+local+(ip!=""?"   →   "+ip:"")+"\n连接列表来自系统端点快照。规则仅管理清晏创建的出站阻止项。"){Key=pid.ToString(),Extra=local,When=deny?"已限制":"",Size=st==5?1:0});}
 }finally{Marshal.FreeHGlobal(data);}}
 return list.OrderByDescending(x=>x.Size).ToList();}
 public static long[] Counters(){
 long r=0,w=0;foreach(var ni in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback))
 try{var s=ni.GetIPStatistics();r+=s.BytesReceived;w+=s.BytesSent;}catch{}return new[]{r,w};}
 static dynamic Policy()=>Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
 static string RuleName(string file)=>"Qingyan-Out-"+C.Hash(file.ToLowerInvariant()).Substring(0,20);
 public static HashSet<string> Rules(bool activeOnly=true){
 var res=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 try{dynamic policy=Policy();foreach(dynamic rule in policy.Rules){string name=rule.Name;if(name==null||!name.StartsWith("Qingyan-Out-"))continue;
 string p=rule.ApplicationName;if(!string.IsNullOrEmpty(p)&&name==RuleName(p)&&(int)rule.Direction==2&&(int)rule.Action==0&&rule.Grouping=="Qingyan"&&(!activeOnly||(bool)rule.Enabled))res.Add(p);}}
 catch(Exception e){throw new InvalidOperationException("无法读取出站规则",e);}return res;}
 public static void CheckFirewallTarget(string path){
 if(!C.Local(path)||C.Core(path)||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||WindowWatch.Protected(new WinRow{Path=path,Title="",Note=Path.GetFileName(path)}))throw new Exception("仅支持普通应用程序");
 }
 public static void Firewall(string path,bool add){
 if(!C.Admin)throw new Exception("需要管理员权限");
 CheckFirewallTarget(path);
 var p=Policy();var set=Rules(false);string name=RuleName(path);
 if(!add){if(!set.Contains(path))throw new Exception("未找到清晏创建的对应规则");p.Rules.Remove(name);}
 else{if(set.Contains(path))throw new Exception("该程序已有限制");if(!File.Exists(path))throw new Exception("目标程序不存在");
 dynamic r=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule"));r.Name=name;r.Grouping="Qingyan";r.ApplicationName=path;r.Action=0;r.Direction=2;r.Profiles=7;r.Protocol=256;r.Enabled=true;p.Rules.Add(r);}
 lastRules=DateTime.MinValue;if(Rules(false).Contains(path)!=add)throw new Exception("更改未获系统确认");C.Log("联网管理",add?"已添加出站阻止规则":"已撤销出站阻止规则",path);}
 public static List<Row> Check(){
 var res=new List<Row>();var def=Shield.Read();res.Add(new Row(def.Status,"病毒防护",def.Mode,def.Reason));
 foreach(var d in DriveInfo.GetDrives().Where(d=>d.IsReady&&d.DriveType==DriveType.Fixed)){
 var free=d.AvailableFreeSpace;res.Add(new Row(d.Name+"  "+d.DriveFormat,"磁盘空间",C.Fmt(free),free<d.TotalSize/10?"剩余不足 10%":"总容量 "+C.Fmt(d.TotalSize),d.Name));}
 try{int i=0;foreach(var d in C.Wmi("SELECT FriendlyName,HealthStatus,OperationalStatus,Size,MediaType FROM MSFT_PhysicalDisk",@"root\Microsoft\Windows\Storage")){
 var h=C.Read(d,"HealthStatus");long.TryParse(C.Read(d,"Size"),out var b);
 res.Add(new Row(C.Read(d,"FriendlyName"),"硬盘健康",h=="0"?"系统报告健康":h=="1"?"警告":h=="2"?"异常":"未知",C.Fmt(b)+"   "+(C.Read(d,"MediaType")=="4"?"SSD":"磁盘"),"","系统存储提供程序的健康状态，不能预测所有硬件故障。"));i++;}
 if(i==0)res.Add(new Row("未返回硬盘状态","硬盘健康","未知"));}
 catch(Exception e){res.Add(new Row("硬盘状态不可用","硬盘健康","未读取",C.Human(e)));}
 try{dynamic p=Policy();int active=p.CurrentProfileTypes;foreach(var x in new[]{1,2,4})if((active&x)!=0)res.Add(new Row(x==1?"域网络":x==2?"专用网络":"公用网络","系统防火墙",(bool)p.FirewallEnabled[x]?"已开启":"未开启","当前使用的网络配置文件"));}
 catch(Exception ex){res.Add(new Row("防火墙状态不可用","网络安全","未知",ex.Message));}
 bool restart=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")!=null||Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")!=null;
 res.Add(new Row("Windows 更新","重启状态",restart?"待重启":"未检测到","检查系统组件与更新的待重启标记"));
 return res;}
 public static string Integrity(bool fix,Work w){
 if(!C.Admin)throw new Exception("请切换到管理员窗口");w.Info="正在运行系统文件检查，可能需要几分钟";
 string msg=C.Proc(C.Sys("sfc.exe"),fix?"/scannow":"/verifyonly",7200000,false,s=>{var t=s.Replace("\0","").Trim();if(t.Contains("%"))w.Info="系统文件检查  "+C.Limit(t,50);});
 msg=Encoding.Unicode.GetString(Encoding.Default.GetBytes(msg)).Trim('\0',' ','\r','\n');C.Log("系统文件",fix?"检查并修复":"完整性验证",C.Limit(msg,200));return msg;}
 public static string Point(){if(!C.Admin)throw new Exception("请使用管理员权限");string m=C.PS("Checkpoint-Computer -Description 'Qingyan' -RestorePointType 'MODIFY_SETTINGS' -WarningAction Stop",180000);C.Log("系统恢复","已请求创建还原点",m);return "已请求系统还原点。可在系统保护页查看。"+m;}
}
