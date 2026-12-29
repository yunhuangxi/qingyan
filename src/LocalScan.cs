using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Diagnostics;
using System.Text;

internal sealed class ThreatHit {
 public string Path,Hash,Id,Engine,Rules;
 public long Size,Stamp;
 public Item File=>new Item{P=Path,S=Size,Stamp=Stamp,Attr=Files.GetFileAttributes(Files.Long(Path)),Cat=6};
 public bool Test=>Hash==C.Hash(RuleBook.Probe);
 public Row Row()=>new Row(System.IO.Path.GetFileName(Path),Engine,C.Fmt(Size),Test?"无害自检":Rules,Path,
   (Test?"无害自检样本":"检测命中，可能误报。先核对来源和规则，建议优先隔离。")+"\n"+Rules+"\nSHA-256  "+Hash){Key=Hash,Size=Size,Warn=!Test};
}
internal sealed class ScanReport {
 public string Started=C.Now,Scope="",Updated="";
 public int Checked,Skipped,Errors,Hits;
 public long Bytes;
 public List<ThreatHit> Items=new List<ThreatHit>();
 public List<string> Notes=new List<string>(),Issues=new List<string>();
 public bool Complete=>Errors==0&&Checked>0;
 public string Summary=string.Empty;
 public void Problem(string s,bool error=true){
  lock(this){if(error)Errors++;else Skipped++;if(Issues.Count<80)Issues.Add(C.Limit(s,350));}
 }
 public string Details()=>Started+"  ·  "+Scope+"\n"+Summary+"\n\n"+string.Join("\n",Notes)+
   (Updated==""?"":"\n\n更新\n"+Updated)+(Issues.Count==0?"":"\n\n跳过及异常（前 80 条）\n"+string.Join("\n",Issues));
}
internal static class LocalScan {
 internal const string Manual="manual-scan.json",Scheduled="scheduled-scan.json";
 internal static string LastUpdate=>File.Exists(C.Data("local-db.ok"))&&File.Exists(RuleBook.Db)?
    File.GetLastWriteTime(C.Data("local-db.ok")).ToString("MM-dd HH:mm"):"随包离线库";
 static bool Due(string file,int hours){
  var t=File.GetLastWriteTimeUtc(C.Data(file));var now=DateTime.UtcNow;return now<t||now-t>=TimeSpan.FromHours(hours);
 }
 internal static string Update(Options opt,Work w,bool manual){
  if(!manual&&(!opt.UpdateBeforeScan||!Due("local-db.ok",24)||!Due("local-db.try",1)))return "";
  using(var gate=new Mutex(true,@"Local\Qingyan.EngineUpdate."+C.Hash(C.Root),out var free)){
   if(!free)return "已有病毒库更新任务，当前使用已有库";
   try{
    C.Write(C.Data("local-db.try"),C.Now);
    var lines=new List<string>();bool failed=false;
    void attempt(string engine,Func<string> run){
     w.Check();
     try{lines.Add(engine+"    "+run());}
     catch(OperationCanceledException){throw;}
     catch(Exception ex){failed=true;lines.Add(engine+" 更新失败，保留可用旧库  ·  "+C.Limit(C.Human(ex),200));}
    }
    attempt("本地双引擎",()=>{
     var next=RuleBook.Fetch(w);w.Info="编译检查与无害样本自检";
     next.Activate(w);return next.Label+"，校验通过";
    });
    if(opt.UseClam)attempt("ClamAV",()=>ClamEngine.Update(w));
    if(!failed)C.Write(C.Data("local-db.ok"),C.Now);
    if(manual&&opt.JointDefender)attempt("Defender",()=>Shield.Scan(0,"",w));
    string message=string.Join("\n",lines);
    C.Log("病毒库",failed?"部分更新未完成":"病毒库检查完成",message,failed);
    return message;
   }finally{gate.ReleaseMutex();}
  }
 }
 internal static string[] Roots(int kind,string path){
  if(kind==3)return new[]{Files.Normalize(path)};
  if(kind==2)return DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&d.IsReady).Select(d=>d.RootDirectory.FullName).ToArray();
  if(kind!=1)throw new ArgumentException("未知扫描方式");
  var dirs=new[]{Environment.GetFolderPath(Environment.SpecialFolder.Startup),Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),
   Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),
   Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Path.GetTempPath()};
  return dirs.Where(p=>C.Local(p)&&Directory.Exists(p)).Select(Files.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 }
 static IEnumerable<FileInfo> Walk(string root,ScanReport report,Work w){
  var todo=new Stack<string>();todo.Push(root);
  while(todo.Count>0){
   w.Check();string path=todo.Pop();FileSystemInfo[] entries;
   try{
    Files.Guard(path);
    entries=File.Exists(path)?new FileSystemInfo[]{new FileInfo(path)}:new DirectoryInfo(path).GetFileSystemInfos();
   }catch(Exception ex){report.Problem(path+"  "+C.Human(ex),false);continue;}
   foreach(var f in entries){
    w.Check();
    if((f.Attributes&(FileAttributes)0x4C1400)!=0||f.FullName.IndexOfAny(new[]{'\r','\n'})>=0||
       C.Under(f.FullName,C.Root)||C.Under(f.FullName,Path.GetDirectoryName(C.Bin))){
     report.Problem("链接、离线项或清晏自身  "+f.FullName,false);continue;
    }
    if(f is DirectoryInfo)todo.Push(f.FullName);
    else if(f is FileInfo file)yield return file;
   }
  }
 }
 internal static string FileHash(Stream stream,Work w,byte[] buffer=null){
  using(var sha=new SHA256Cng()){
   byte[] b=buffer??new byte[65536];int n;
   while((n=stream.Read(b,0,b.Length))!=0){w.Check();sha.TransformBlock(b,0,n,null,0);}
   sha.TransformFinalBlock(b,0,0);return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
  }
 }
 sealed class MatchLine {public string path{get;set;}public RuleName[] rules{get;set;}}
 sealed class RuleName {public string identifier{get;set;}}
 static void Inspect(string path,RuleBook book,Work w,ScanReport report,string engine,string rule,byte[] buffer,FileInfo entry=null){
  var file=entry??new FileInfo(path);
  var f=new Item{P=path,S=file.Length,Stamp=file.LastWriteTimeUtc.ToFileTimeUtc()};
  string id;
  using(var input=entry!=null?Files.ScanRead(f,out id):Files.Open(f,out id)){
   var hash=FileHash(input,w,buffer);
   if(engine=="SHA-256"){
    report.Checked++;report.Bytes+=f.S;
    if(!book.Digests.Contains(hash)&&hash!=ProbeHash)return;
    rule=hash==ProbeHash?"Qingyan_SelfCheck":"ESET 已公布样本指纹";
   }
   var existing=report.Items.FirstOrDefault(x=>C.Eq(x.Path,path));
   if(existing!=null){
    if(existing.Id!=id||existing.Hash!=hash){report.Problem("扫描期间文件变化  "+path);return;}
    if(!existing.Engine.Contains(engine)){existing.Engine+=" + "+engine;existing.Rules=C.Limit(existing.Rules+" / "+rule,650);}
    return;
   }
   report.Hits++;if(report.Items.Count>=1000){report.Problem("报告限 1000 个命中目标，请缩小范围");return;}
   report.Items.Add(new ThreatHit{Path=path,Hash=hash,Id=id,Engine=engine,Rules=C.Limit(rule,420),Size=f.S,Stamp=f.Stamp});
  }
 }
 static readonly string ProbeHash=C.Hash(RuleBook.Probe);
 static void Local(int kind,string[] roots,Options opt,Work w,ScanReport report,RuleBook book){
  string list=EngineHost.Temp(".list");var buffer=new byte[131072];var watch=Stopwatch.StartNew();
  try{
   using(var target=EngineHost.Temporary(list))using(var writer=new StreamWriter(target,EngineHost.Utf8)){
    foreach(string root in roots){
     if(!C.Local(root)||new DriveInfo(root.Substring(0,3)).DriveType==DriveType.Network)throw new IOException("请指定本地磁盘");
     foreach(var f in Walk(root,report,w)){
      try{
       if(kind!=3&&f.Length>256L<<20){report.Problem("快扫及全盘单文件上限 256 MiB  "+f.FullName,false);continue;}
       if(report.Checked%50==0)w.Info="本地指纹扫描    "+report.Checked.ToString("N0")+" 个文件    "+C.Fmt(report.Bytes);
       Inspect(f.FullName,book,w,report,"SHA-256","",buffer,f);
      }catch(OperationCanceledException){throw;}catch(Exception ex){report.Problem(f.FullName+"  "+C.Human(ex),false);continue;}
      writer.WriteLine(f.FullName);
     }
    }
   }
   report.Notes.Add("SHA-256    已读 "+C.Fmt(report.Bytes)+"，"+book.Label+"  ·  "+watch.Elapsed.TotalSeconds.ToString("0.00")+" 秒");
   if(report.Checked==0){report.Problem("没有可检查的本地文件");return;}
   using(var saved=File.OpenRead(list)){
    var wanted=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    void add(string path,string name){
     if(wanted.Count>=1000){report.Problem("命中数量超过显示上限");return;}
     wanted[path]=name;
    }
    void merge(string engine){
     if(wanted.Count==0)return;
     saved.Position=0;
     using(var reader=new StreamReader(saved,EngineHost.Utf8,false,65536,true)){
      string path;
      while(wanted.Count!=0&&(path=reader.ReadLine())!=null){
       w.Check();if(!wanted.TryGetValue(path,out var name))continue;
       wanted.Remove(path);
       try{Inspect(path,book,w,report,engine,name,buffer);}
       catch(OperationCanceledException){throw;}catch(Exception ex){report.Problem("命中目标无法复核 "+path+" "+C.Human(ex));}
      }
     }
     if(wanted.Count>0)report.Problem("引擎返回清单外的目标，已忽略");wanted.Clear();
    }
    void run(string name,Func<string> action){
     w.Check();w.Info=name+"    正在检查 "+report.Checked.ToString("N0")+" 个文件";
     watch.Restart();
     try{report.Notes.Add(action()+"  ·  "+watch.Elapsed.TotalSeconds.ToString("0.00")+" 秒");}
     catch(OperationCanceledException){throw;}catch(Exception ex){report.Problem(name+"  "+C.Human(ex));}
     merge(name);
    }
    run("YARA-X",()=>{
     void yara(RuleBook db)=>db.WithRules(rules=>EngineHost.Yara(rules,list,true,w,s=>{
       var m=C.Parse<MatchLine>(s);
       if(m?.rules==null||string.IsNullOrWhiteSpace(m.path))throw new InvalidDataException("无法识别 YARA-X 输出");
       if(m.rules.Length>0)add(m.path,string.Join("、",m.rules.Take(8).Select(x=>x.identifier)));
      },s=>report.Problem(s)));
     try{yara(book);}
     catch(IOException)when(File.Exists(RuleBook.Db)&&!w.Stop){
      report.Notes.Add("重新载入随包 YARA 规则");yara(RuleBook.Current(true));
     }
     return "YARA-X 1.25.0    "+wanted.Count+" 个文件匹配";
    });
    if(opt.UseClam)run("ClamAV",()=>ClamEngine.Scan(list,w,add,s=>report.Problem(s)));
   }
  }finally{EngineHost.Clean(list);}
 }
 internal static ScanReport Scan(int kind,string path,Options opt,Work w,bool background=false){
  var roots=Roots(kind,path);
  if(kind==3&&!File.Exists(roots[0])&&!Directory.Exists(roots[0]))throw new IOException("扫描路径无效");
  var report=new ScanReport{Scope=string.Join("  ·  ",roots)};
  try{report.Updated=Update(opt,w,false);}catch(OperationCanceledException){throw;}catch(Exception ex){report.Updated="更新失败  "+C.Human(ex);}
  if(report.Updated.Contains("失败"))report.Notes.Add("联网更新未完成，继续用上一次通过核对的本地库。");
  Local(kind,roots,opt,w,report,RuleBook.Current());
  w.Check();
  if(opt.JointDefender){
   try{report.Notes.Add("Defender    "+Shield.Scan(kind,path,w));}
   catch(Exception ex){report.Problem("Defender 不可用，本地结果保留  ·  "+C.Human(ex));}
  }
  report.Summary=(report.Complete?"扫描结束":"部分检查未完成")+"  ·  本地已读 "+report.Checked.ToString("N0")+
   " 项  ·  命中 "+report.Hits+"  ·  跳过 "+report.Skipped+"  ·  异常 "+report.Errors;
  if(report.Updated.Contains("失败"))report.Summary+="  ·  更新有异常";
  C.Put(background?Scheduled:Manual,report);
  C.Log(background?"后台病毒扫描":"本地病毒扫描",report.Summary,C.Limit(report.Details(),650),report.Hits>0||report.Errors>0);
  return report;
 }
}
