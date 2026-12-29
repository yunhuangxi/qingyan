using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Security.Cryptography;

internal static class EngineHost {
 internal static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
 internal const string YrPin="0bcbc58048bef61b7a6a37602d68fdf2d23780bc1cf35abc25aaa3e4678979ec";
 internal static string Yr=>Path.Combine(Path.GetDirectoryName(C.Bin),"yr.exe");
 internal static Stream Resource(string name)=>typeof(EngineHost).Assembly.GetManifestResourceStream(name)??throw new IOException("缺少本地引擎资源");
 internal static string Hash(Stream s){
  using(var sha=new SHA256Cng())return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();
 }
 internal static FileStream Pin(string path,string digest){
  Files.Guard(path);
  var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
  try{if(Hash(f)!=digest)throw new IOException(Path.GetFileName(path)+" 校验失败，请重新解压官方包");return f;}
  catch{f.Dispose();throw;}
 }
 internal static string Temp(string suffix)=>C.Data("job-"+Guid.NewGuid().ToString("N")+suffix);
 internal static FileStream Temporary(string path){
  Files.Guard(path,false);
  return new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.Read);
 }
 internal static void Clean(string path){try{File.Delete(path);}catch{}}
 internal static void Download(string url,Stream dest,long limit,Work w,bool asset=false,bool tryMirror=false){
  for(int redirects=0;redirects<4;redirects++){
   var uri=new Uri(url);
   if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||
     (asset?(uri.Host!="github.com"&&uri.Host!="release-assets.githubusercontent.com"&&uri.Host!="objects.githubusercontent.com"&&uri.Host!="www.clamav.net"&&uri.Host!="clamav-site.s3.amazonaws.com"):uri.Host!="codeload.github.com"))
    throw new IOException("更新源不在许可列表");
   var req=(HttpWebRequest)WebRequest.Create(uri);
   if(ServicePointManager.SecurityProtocol!=SecurityProtocolType.SystemDefault)ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   req.UserAgent="Qingyan/0.17";req.Timeout=20000;req.ReadWriteTimeout=30000;req.AllowAutoRedirect=false;
   using(var reply=(HttpWebResponse)req.GetResponse()){
    if((int)reply.StatusCode>=300&&(int)reply.StatusCode<400){url=reply.Headers["Location"];continue;}
    if(reply.StatusCode!=HttpStatusCode.OK||reply.ContentLength>limit)throw new IOException("下载响应异常");
    using(var src=reply.GetResponseStream()){
     byte[] buf=new byte[65536];long total=0;int count;var speed=Stopwatch.StartNew();
     while((count=src.Read(buf,0,buf.Length))>0){
      w.Check();total+=count;if(total>limit)throw new IOException("下载超出安全上限");
      if(tryMirror&&speed.Elapsed.TotalSeconds>35&&total/speed.Elapsed.TotalSeconds<150000)throw new IOException("下载过慢，切换镜像");
      dest.Write(buf,0,count);if(asset)w.Info="下载 ClamAV    "+C.Fmt(total)+" / "+C.Fmt(limit);
     }
     if(total==0||reply.ContentLength>=0&&total!=reply.ContentLength)throw new IOException("下载不完整");
    }
    return;
   }
  }
  throw new IOException("更新源重定向过多");
 }
 internal static int Run(string exe,string args,Work w,Action<string> line,Action<string> error,int seconds=86400){
  var start=new ProcessStartInfo(exe,args){WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false,CreateNoWindow=true,
    RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  using(var p=new Process{StartInfo=start}){
   Exception fault=null;
   void on(string text,Action<string> callback){if(!string.IsNullOrWhiteSpace(text))try{callback(text);}catch(Exception ex){Interlocked.CompareExchange(ref fault,ex,null);}}
   p.OutputDataReceived+=(s,e)=>on(e.Data,line);p.ErrorDataReceived+=(s,e)=>on(e.Data,error);
   p.Start();var watch=Stopwatch.StartNew();
   try{
    try{p.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
    p.BeginOutputReadLine();p.BeginErrorReadLine();
    while(!p.WaitForExit(125)){
     if(w.Stop)throw new OperationCanceledException();
     if(fault!=null)throw fault;
     if(watch.Elapsed.TotalSeconds>seconds)throw new TimeoutException("本地引擎超时");
    }
    p.WaitForExit();if(fault!=null)throw fault;w.Check();return p.ExitCode;
   }finally{if(!p.HasExited)try{p.Kill();p.WaitForExit(4000);}catch{}}
  }
 }
 internal static void Yara(string rules,string targets,bool list,Work w,Action<string> line,Action<string> error){
  if(!Environment.Is64BitOperatingSystem)throw new IOException("YARA-X 需要 64 位 Windows");
  using(Pin(Yr,YrPin)){
   int rc=Run(Yr,"scan --output-format ndjson --disable-warnings --disable-console-logs --threads 2 --fast-scan "+
      (list?"--scan-list ":"")+C.Quote(rules)+" "+C.Quote(targets),w,line,error,list?86400:90);
   if(rc!=0)throw new IOException("YARA-X 未完成，返回码 "+rc);
  }
 }
}

internal static class ClamEngine {
 internal const string Version="1.5.5";
 const string ArchivePin="90169f5e551010bfbd0208b50d9b2fa8988ef396cccbd46b0cc8cae03e22a4a4";
 const string Prefix="clamav-"+Version+".win.x64";
 const string Url="https://github.com/Cisco-Talos/clamav/releases/download/clamav-"+Version+"/"+Prefix+".zip";
 internal static string Home=>C.Data(Prefix);
 internal static string Database=>C.Data("clam-definitions");
 internal static bool Installed=>File.Exists(Path.Combine(Home,"clamscan.exe"))&&File.Exists(Path.Combine(Home,"freshclam.exe"));
 static Dictionary<string,string> Manifest(){
  using(var r=new StreamReader(EngineHost.Resource("clam.manifest")))
   return r.ReadToEnd().Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).ToDictionary(x=>x.Substring(66).Replace('/','\\'),x=>x.Substring(0,64),StringComparer.OrdinalIgnoreCase);
 }
 static T Locked<T>(string root,Work w,Func<T> work){
  var handles=new List<FileStream>();
  try{
   var manifest=Manifest();
   foreach(var pair in manifest){w.Check();handles.Add(EngineHost.Pin(Path.Combine(root,pair.Key),pair.Value));}
   if(Directory.EnumerateFiles(root).Any(x=>!manifest.ContainsKey(Path.GetFileName(x))))throw new IOException("ClamAV 目录含未验证组件");
   return work();
  }finally{foreach(var f in handles)f.Dispose();}
 }
 internal static void Install(Work w,string localZip=null){
  if(!Environment.Is64BitOperatingSystem)throw new IOException("ClamAV 组件需要 64 位 Windows");
  if(Installed){Locked(Home,w,()=>true);return;}
  var temp=EngineHost.Temp(".zip");string stage=EngineHost.Temp(".install");
  try{
   if(localZip==null){
    using(var f=EngineHost.Temporary(temp)){
     try{EngineHost.Download("https://www.clamav.net/downloads/production/"+Prefix+".zip",f,225800047,w,true,true);}
     catch(Exception ex)when(ex is WebException||ex is IOException){
      w.Check();w.Info="切换到 Cisco Talos 的 GitHub 发布页";f.SetLength(0);f.Position=0;
      EngineHost.Download(Url,f,225800047,w,true);
     }
    }
   }
   w.Info="核对 ClamAV 下载包和组件 SHA-256";
   using(var file=EngineHost.Pin(localZip??temp,ArchivePin)){
    file.Position=0;using(var zip=new ZipArchive(file,ZipArchiveMode.Read)){
     Files.Guard(stage,false);Directory.CreateDirectory(stage);
     foreach(var pair in Manifest()){
      w.Check();var entry=zip.GetEntry(Prefix+"/"+pair.Key.Replace('\\','/'))??throw new IOException("组件缺失");
      string path=Path.Combine(stage,pair.Key);Directory.CreateDirectory(Path.GetDirectoryName(path));Files.Guard(path,false);
      using(var input=entry.Open())using(var output=EngineHost.Temporary(path))input.CopyTo(output);
     }
     Locked(stage,w,()=>true);Directory.Move(stage,Home);
    }
   }
  }finally{if(localZip==null)EngineHost.Clean(temp);}
 }
 internal static string Update(Work w){
  if(!Installed)throw new IOException("请先下载 ClamAV");
  return Locked(Home,w,()=>{
   Files.Guard(Database,false);Directory.CreateDirectory(Database);Files.Guard(Database);
   string conf=EngineHost.Temp(".conf"),last="";
   try{
    using(var stream=EngineHost.Temporary(conf)){
     byte[] cfg=Encoding.ASCII.GetBytes("DatabaseMirror database.clamav.net\nTestDatabases yes\nMaxAttempts 1\nConnectTimeout 15\nReceiveTimeout 90\n");
     stream.Write(cfg,0,cfg.Length);stream.Flush();
     void note(string s){last=C.Limit(s,180);w.Info="FreshClam  ·  "+last;}
     int rc=EngineHost.Run(Path.Combine(Home,"freshclam.exe"),"--config-file="+C.Quote(conf)+" --datadir="+C.Quote(Database)+" --stdout",w,note,note,1800);
     if(rc!=0||!Ready)throw new IOException("FreshClam 未完成  "+rc+"  "+last);
     return "ClamAV  "+Version+" · "+C.Fmt(new DirectoryInfo(Database).GetFiles().Sum(x=>x.Length));
    }
   }finally{EngineHost.Clean(conf);}
  });
 }
 internal static bool Ready=>new[]{"daily","main"}.All(n=>new[]{".cvd",".cld"}.Any(ext=>File.Exists(Path.Combine(Database,n+ext))));
 internal static string Scan(string list,Work w,Action<string,string> found,Action<string> error){
  if(!Ready)throw new IOException("ClamAV 病毒库尚未就绪，请更新病毒库");
  return Locked(Home,w,()=>{
   Files.Guard(Database);
   string count="",sigs="";
   void read(string s){
    if(s.EndsWith(" FOUND",StringComparison.Ordinal)){
     int i=s.LastIndexOf(": ",StringComparison.Ordinal);
     if(i>2)found(s.Substring(0,i),s.Substring(i+2,s.Length-i-8));else error(s);
    }else if(s.StartsWith("Scanned files:"))count=s.Substring(14).Trim();
    else if(s.StartsWith("Known viruses:"))sigs=s.Substring(14).Trim();
    else if(s.IndexOf("ERROR",StringComparison.OrdinalIgnoreCase)>=0||s.StartsWith("WARNING:"))error(s);
   }
   int rc=EngineHost.Run(Path.Combine(Home,"clamscan.exe"),"--official-db-only --stdout --infected --follow-dir-symlinks=0 --follow-file-symlinks=0 --database="+C.Quote(Database)+" --file-list="+C.Quote(list),w,read,error);
   if(rc!=0&&rc!=1||count=="")throw new IOException("ClamAV 扫描未完成，返回码 "+rc);
   return "ClamAV    "+count+" 文件，"+sigs+" 条已加载签名";
  });
 }
}
