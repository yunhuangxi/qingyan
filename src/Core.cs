using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using System.Web.Script.Serialization;
[assembly: AssemblyVersion("0.17.0.0")]
[assembly: AssemblyFileVersion("0.17.0.0")]
[assembly: AssemblyProduct("清晏")]
[assembly: AssemblyTitle("清晏 · Windows 防护与清理")]
[assembly: AssemblyDescription("本地安全状态、磁盘分析与应用管理")]
public class Row:INotifyPropertyChanged{
 internal string RegisteredCommandId;
 internal bool HasInstallFolder; public string AppIdentity{get;set;} public string DisplayExe{get;set;} public string RemoveExe{get;set;} public string InstallLocation{get;set;}
 public double Cpu{get;set;} public long Rate{get;set;}
 public void Notify(string field){PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(field));}
 public string Name{get;set;} public string Kind{get;set;} public string Value{get;set;} public string Note{get;set;} public string Path{get;set;} public string More{get;set;}
 public long Size{get;set;} public string When{get;set;} public string Key{get;set;} public string Extra{get;set;}
 public string Brief=>String.IsNullOrWhiteSpace(Path)?More:Path;
 public bool Allowed{get;set;} public bool Warn{get;set;}
 bool chosen;
 public bool Chosen{get=>chosen;set{if(chosen==value)return;chosen=value&&Allowed;PropertyChanged?.Invoke(this,new PropertyChangedEventArgs("Chosen"));}}
 public event PropertyChangedEventHandler PropertyChanged;
 public Row(){}
 public Row(string n,string k,string v="",string h="",string path="",string more=""){Name=n; Kind=k; Value=v; Note=h; Path=path;More=more;}
 public bool Match(string s)=>new SearchQuery(s).RowMatch(this);
}
public class Options{
 public string Theme="墨蓝";public bool JointDefender=true,UseClam=false,UpdateBeforeScan=true,ConfirmExit=true,RequestAdmin=true,AutoPick=true,Daily=true, Usb=false, Quiet=true, Observe=true, Pop=true, AutoClean=false, Tray=true, Monitor=true;
 public bool AIEnabled=true; public int AIEvery=7, AIAge=7;public string AIClock="00:00",AIAnchor="",AIFolders="";
 public int Days=180, MB=100, Idle=8, Interval=1, Threshold=2048;
 public string Roots="",Exclusions="",LastMove="",Mode="恢复区";
}
public class Rule{
 public string File,Class,Title,Action; public string Display=>System.IO.Path.GetFileName(File)+" · "+Class;
}
public static class C{
 public const string Brand="清晏";public static string Bin{get;}=Assembly.GetExecutingAssembly().Location;
 public static string Root=System.IO.Path.Combine(Admin?Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData):Environment.GetEnvironmentVariable("LOCALAPPDATA")??Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Qingyan");
 public static string Data(string f){Directory.CreateDirectory(Root);return System.IO.Path.Combine(Root,f);}
 public static bool Admin=>new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
 public static string Sys(string f)=>Path.Combine(Environment.SystemDirectory,f);
 public static string Now=>DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
 public static string Day=>DateTime.Now.ToString("yyyy-MM-dd");
 public static string Fmt(long n){double x=Math.Max(0,n);int i=0;while(x>=1024&&i<5){x/=1024;i++;}return x.ToString(i==0?"0":x<10?"0.00":"0.#")+" "+new[]{"B","KB","MB","GB","TB","PB"}[i];}
 public static string Hash(string s){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-","").ToLowerInvariant();}
 public static bool Eq(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
 public static bool Under(string p,string root)=>!string.IsNullOrWhiteSpace(root)&&(Eq(p.TrimEnd('\\'),root.TrimEnd('\\'))||p.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase));
 public static T Safe<T>(Func<T> f,T def=default(T)){try{return f();}catch{return def;}}
 public static string Human(Exception e){while(e.InnerException!=null)e=e.InnerException;return e.Message;}
 public static string Quote(string s){if(s.IndexOf('"')>=0)throw new Exception("路径包含无效字符");return "\""+s.TrimEnd('\\')+(s.EndsWith("\\")?"\\\\":"")+"\"";}
 public static string Text(object o)=>o==null?"":o.ToString().Trim();
 public static string Enc(string x)=>Convert.ToBase64String(Encoding.UTF8.GetBytes(x));
 public static string Dec(string x)=>Encoding.UTF8.GetString(Convert.FromBase64String(x));
 public static string Js(object o)=>new JavaScriptSerializer(){MaxJsonLength=32000000}.Serialize(o);
 public static T Parse<T>(string s)=>new JavaScriptSerializer(){MaxJsonLength=32000000}.Deserialize<T>(s);
 public static T Get<T>(string f) where T:new(){return Safe(()=>Parse<T>(File.ReadAllText(Data(f))),new T())??new T();}
 public static void Put(string f,object o){Write(Data(f),Js(o));}
 public static void Write(string path,string s){var tmp=path+"."+Guid.NewGuid().ToString("N")+".part";bool owned=false;
 try{using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
 owned=true;var bytes=new UTF8Encoding(false).GetBytes(s);stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
 if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);owned=false;}
 finally{if(owned)try{File.Delete(tmp);}catch{}}}
 public static bool SettingsWarning{get;private set;}
 static Options ReadOptions(){
 string content=File.ReadAllText(Data("settings.json")).Trim();
 if(!content.StartsWith("{")||!content.EndsWith("}"))throw new InvalidDataException();
 var fields=Parse<Dictionary<string,object>>(content);
 if(fields==null||!fields.Any(x=>typeof(Options).GetField(x.Key)!=null))throw new InvalidDataException();
 foreach(var f in typeof(Options).GetFields())if(fields.TryGetValue(f.Name,out var v)&&
 (v==null||!f.FieldType.IsInstanceOfType(v)))throw new InvalidDataException();
 var o=Parse<Options>(content);
 if(o.Days<1||o.Days>36500||o.MB<1||o.MB>10000000||o.Interval<1||o.Interval>365||o.Idle<1||o.Idle>360||
 o.AIEvery<1||o.AIEvery>365||o.AIAge<1||o.AIAge>3650||!TimeSpan.TryParseExact(o.AIClock,@"hh\:mm",System.Globalization.CultureInfo.InvariantCulture,out _)||
 o.AIAnchor!=""&&!DateTime.TryParseExact(o.AIAnchor,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out _))throw new InvalidDataException();
 return o;}
 public static Options Opt{get{
 try{var o=ReadOptions();SettingsWarning=false;return o;}
 catch(FileNotFoundException){SettingsWarning=false;return new Options();}
 catch{SettingsWarning=true;return new Options{UpdateBeforeScan=false,AIEnabled=false,Monitor=false,Tray=false,Daily=false,AutoClean=false,AutoPick=false,Observe=false,Pop=false,Usb=false,RequestAdmin=false};}
 }}
 public static void Save(Options x,bool repair=false){
 string file=Data("settings.json");
 try{ReadOptions();}catch(FileNotFoundException){}catch{
 if(!repair)throw new Exception("配置异常，已暂停自动任务。请先在偏好设置中检查并保存。");
 File.Copy(file,file+"."+Guid.NewGuid().ToString("N")+".bak");}
 Put("settings.json",x);SettingsWarning=false;}
 public static void Log(string kind,string msg,string detail="",bool alert=false){
 try{using(var mx=new Mutex(false,@"Local\QingYan.Log."+WindowsIdentity.GetCurrent().User.Value)){
 bool ok=false;try{try{ok=mx.WaitOne(2000);}catch(AbandonedMutexException){ok=true;}if(!ok)return;
 string f=Data("activity.jsonl");if(File.Exists(f)&&new FileInfo(f).Length>2097152){var lines=File.ReadAllLines(f);Write(f,string.Join("\n",lines.Skip(lines.Length/2))+"\n");}
 File.AppendAllText(f,Js(new Row(msg,kind,Now,detail){Warn=alert,When=Now})+"\n",Encoding.UTF8);if(alert)Write(Data("attention"),Now);
 }finally{if(ok)mx.ReleaseMutex();}}}catch{}
 }
 public static List<Row> Logs(){return Safe(()=>File.ReadAllLines(Data("activity.jsonl")).Reverse().Select(z=>Safe(()=>Parse<Row>(z))).Where(x=>x!=null).ToList(),new List<Row>());}
 public static void Launch(string path,string args="",bool elevate=false){var i=new ProcessStartInfo(path,args){UseShellExecute=true};if(elevate)i.Verb="runas";Process.Start(i);}
 public static void Reveal(string p){if(string.IsNullOrWhiteSpace(p))throw new Exception("此项目没有可定位的路径");if(!Path.IsPathRooted(p)||p.StartsWith(@"\\")||p.IndexOf('"')>=0)throw new Exception("仅支持在资源管理器定位本机路径");if(!Directory.Exists(p)&&!File.Exists(p)){p=Path.GetDirectoryName(p);if(!Directory.Exists(p))throw new Exception("路径不存在或权限不足");}Launch(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,"+Quote(p));}
 public static string Proc(string file,string args,int timeout=60000,bool utf=false,Action<string> report=null){
 var i=new ProcessStartInfo(file,args){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=utf?Encoding.UTF8:Encoding.Default,StandardErrorEncoding=utf?Encoding.UTF8:Encoding.Default,WorkingDirectory=Environment.SystemDirectory};
 using(var p=new Process{StartInfo=i}){StringBuilder b=new StringBuilder();
 DataReceivedEventHandler line=(o,e)=>{if(!string.IsNullOrWhiteSpace(e.Data)){lock(b)if(b.Length<2000000)b.AppendLine(e.Data);report?.Invoke(e.Data);}};
 p.OutputDataReceived+=line;p.ErrorDataReceived+=line;p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
 if(!p.WaitForExit(timeout))throw new Exception("等待超时，系统任务可能仍在运行。请到系统中核对状态。");p.WaitForExit();
 var txt=b.ToString().Trim();if(p.ExitCode!=0)throw new Exception("系统返回 0x"+p.ExitCode.ToString("X8")+"   "+txt.Substring(0,Math.Min(700,txt.Length)));return txt;}
 }
 public static IEnumerable<ManagementObject> Wmi(string q,string ns=@"root\cimv2"){
 using(var a=new ManagementObjectSearcher(ns,q,new EnumerationOptions(){Timeout=TimeSpan.FromSeconds(12),ReturnImmediately=true,Rewindable=false}))using(var list=a.Get()){foreach(ManagementObject mo in list)using(mo)yield return mo;}
 }
 public static string Read(ManagementBaseObject o,string n)=>Safe(()=>Text(o[n]),"");
 public static string Exe(string input){if(string.IsNullOrWhiteSpace(input))return "";string s=Environment.ExpandEnvironmentVariables(input.Trim());
 if(s.StartsWith("\""))return s.Substring(1).Split('"')[0]; if(s.StartsWith(@"\??\"))s=s.Substring(4);
 if(s.StartsWith(@"\SystemRoot\",StringComparison.OrdinalIgnoreCase))s=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),s.Substring(12));
 if(s.StartsWith(@"System32\",StringComparison.OrdinalIgnoreCase))s=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),s);
 foreach(var ext in new[]{".exe",".sys",".dll",".cmd",".bat",".ps1",".lnk"}){int i=s.IndexOf(ext,StringComparison.OrdinalIgnoreCase);if(i>=0){s=s.Substring(0,i+ext.Length);break;}}
 if(!s.Contains("\\")&&File.Exists(Sys(s)))s=Sys(s);return s;}
 public static string LocalExe(int pid)=>Machine.ImagePath(pid);
 public static bool Local(string path)=>!string.IsNullOrEmpty(path)&&path.Length>=3&&char.IsLetter(path[0])&&path[1]==':'&&path[2]=='\\'&&!path.Substring(2).Contains(":");
 public static bool Core(string p)=>Under(p,Environment.GetFolderPath(Environment.SpecialFolder.Windows))||Under(p,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)+@"\Windows Defender")||Under(p,Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)+@"\Microsoft\Windows Defender")||Eq(p,Bin);
 public static string Limit(string s,int n=92)=>s!=null&&s.Length>n?s.Substring(0,n-1)+"…":s;
 public static string Publisher(string p)=>Safe(()=>FileVersionInfo.GetVersionInfo(p).CompanyName,"")??"";
 public static string Powershell=>Sys(@"WindowsPowerShell\v1.0\powershell.exe");
 public static string PS(string script,int timeout=90000)=>Proc(Powershell,"-NoProfile -NonInteractive -Command "+Quote("[Console]::OutputEncoding=[Text.Encoding]::UTF8; $ErrorActionPreference='Stop'; "+script),timeout,true);
}
public class Work{
 public volatile string Info="正在准备"; public volatile bool Stop,Pause;
 public void Check(){while(Pause&&!Stop)Thread.Sleep(75);if(Stop)throw new OperationCanceledException();}
}
public static class MainApp{
 [STAThread]public static void Main(string[] args){
 try{
 AppDomain.CurrentDomain.UnhandledException+=(o,a)=>C.Log("运行异常",C.Limit(a.ExceptionObject.ToString(),800));
 if(args.Length>0&&args[0]=="--admin-review"){Environment.ExitCode=Shell.AdminReview(args);return;}
 if(args.Contains("--tray")){Resident.Run();return;}
 if(args.Contains("--maintenance")){Resident.Maintain(args.Length==2?args[1]:"watch");return;}
 if(DesktopSession.Start(args))return;
 StartWindow(args);
 }catch(Exception e){C.Log("启动失败",C.Human(e));if(args.Length==0||args.Contains("--admin"))System.Windows.Forms.MessageBox.Show("清晏未能启动\n"+C.Human(e),"清晏");}}
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 static void StartWindow(string[] args){
  var app=new System.Windows.Application();
  var window=new Shell();
  window.TrackSession(app);
  window.Introduce(args);
  app.Run(window);
 }
}
