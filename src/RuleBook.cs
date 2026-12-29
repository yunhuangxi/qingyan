using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

// The only accepted update payloads are UTF-8 YARA source and exact SHA-256 indicators.
// No executable, precompiled YARA module, path, or command is installed from a rule feed.
internal sealed class RuleBook {
 internal const string Probe="QINGYAN-LOCAL-SCAN-CHECK-17";
 internal const string ProbeName="Qingyan_SelfCheck";
 internal readonly string Source,Revision;
 internal readonly HashSet<string> Digests;
 internal readonly int Rules;
 internal string Label=>Rules.ToString("N0")+" 条规则  ·  "+Digests.Count.ToString("N0")+" 条指纹";
 internal static string Db=>C.Data("local-v1.qdb");
 static readonly string[] Feeds={"reversinglabs/reversinglabs-yara-rules/zip/refs/heads/develop","bartblaze/Yara-rules/zip/refs/heads/master","ESET/malware-ioc/zip/refs/heads/master"};
 static readonly Regex Hex=new Regex(@"^[a-fA-F0-9]{64}$");
 static readonly Regex Rule=new Regex(@"(?m)^\s*rule\s+\w+");
 internal RuleBook(string rules,string hashes,string revision){
  if(rules.IndexOf('\0')>=0||Regex.IsMatch(rules,@"(?i)\binclude\b")||rules.Contains(ProbeName))throw new InvalidDataException("规则包含不允许的引用");
  Rules=Rule.Matches(rules).Count;
  Digests=new HashSet<string>(hashes.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries),StringComparer.OrdinalIgnoreCase);
  if(Rules<1000||Digests.Count<5000||Digests.Any(s=>!Hex.IsMatch(s))||Digests.Contains(C.Hash(""))||revision.Length>500)
   throw new InvalidDataException("本地库数据不完整");
  Source=rules;Revision=revision;
 }
 static string Read(ZipArchiveEntry e,int max){
  if(e==null||e.Length>max)throw new InvalidDataException("更新文件长度异常");
  using(var input=e.Open())using(var mem=new MemoryStream()){
   var buf=new byte[16384];int n;
   while((n=input.Read(buf,0,buf.Length))>0){if(mem.Length+n>max)throw new InvalidDataException("更新内容超出限制");mem.Write(buf,0,n);}
   return EngineHost.Utf8.GetString(mem.ToArray()).TrimStart('\uFEFF');
  }
 }
 static RuleBook Load(Stream s){
  using(var zip=new ZipArchive(s,ZipArchiveMode.Read)){
   return new RuleBook(Read(zip.GetEntry("rules.yar"),12<<20),Read(zip.GetEntry("sha256.txt"),4<<20),Read(zip.GetEntry("sources.txt"),512));
  }
 }
 internal static RuleBook Current(bool bundled=false){
  if(!bundled&&File.Exists(Db)){
   try{Files.Guard(Db);if(new FileInfo(Db).Length>18<<20)throw new InvalidDataException();using(var f=File.OpenRead(Db))return Load(f);}
   catch(Exception ex){C.Log("病毒库","已回退到随包库",C.Human(ex),true);}
  }
  using(var f=EngineHost.Resource("offline.qdb"))return Load(f);
 }
 internal void WithRules(Action<string> work){
  string path=EngineHost.Temp(".yar");
  try{
   var source=Source+"\nrule "+ProbeName+" { strings: $a = \""+Probe+"\" condition: filesize == 27 and $a }\n";
   var bytes=EngineHost.Utf8.GetBytes(source);
   using(var f=EngineHost.Temporary(path))f.Write(bytes,0,bytes.Length);
   using(EngineHost.Pin(path,C.Hash(source)))work(path);
  }finally{EngineHost.Clean(path);}
 }
 internal void Verify(Work w){
  var path=EngineHost.Temp(".txt");bool matched=false;string problem=null;
  try{
   using(var f=EngineHost.Temporary(path)){var b=EngineHost.Utf8.GetBytes(Probe);f.Write(b,0,b.Length);}
   WithRules(r=>EngineHost.Yara(r,path,false,w,s=>{if(s.Contains(ProbeName))matched=true;},s=>problem=C.Limit(s,160)));
   if(!matched||problem!=null)throw new InvalidDataException("规则自检未通过 "+problem);
  }finally{EngineHost.Clean(path);}
 }
 internal void Activate(Work w){
  Verify(w);w.Check();string tmp=EngineHost.Temp(".new");
  try{
   using(var f=EngineHost.Temporary(tmp))using(var zip=new ZipArchive(f,ZipArchiveMode.Create)){
    void write(string key,string content){using(var output=new StreamWriter(zip.CreateEntry(key).Open(),EngineHost.Utf8))output.Write(content);}
    write("rules.yar",Source);write("sha256.txt",string.Join("\n",Digests));write("sources.txt",Revision);
   }
   using(var f=File.OpenRead(tmp)){
    var check=Load(f);
    if(check.Source!=Source||!check.Digests.SetEquals(Digests))throw new InvalidDataException("写入校验未通过");
   }
   w.Check();Files.Guard(Db,false);
   if(File.Exists(Db)){Files.Guard(Db);File.Replace(tmp,Db,null);}else File.Move(tmp,Db);
  }finally{EngineHost.Clean(tmp);}
 }
 internal static RuleBook Fetch(Work w){
  var rules=new StringBuilder();var hashes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var revisions=new List<string>();
  foreach(string feed in Feeds){
   w.Check();w.Info="获取本地检测数据  ·  "+feed.Split('/')[0];
   using(var mem=new MemoryStream()){
    EngineHost.Download("https://codeload.github.com/"+feed,mem,20<<20,w);
    mem.Position=0;revisions.Add(EngineHost.Hash(mem));mem.Position=0;
    using(var zip=new ZipArchive(mem,ZipArchiveMode.Read)){
     int files=0;if(zip.Entries.Count>18000)throw new InvalidDataException("更新文件数异常");
     foreach(var entry in zip.Entries){
      w.Check();var s=entry.FullName;int at=s.IndexOf('/');if(at<0)continue;s=s.Substring(at+1);
      if(feed.StartsWith("ESET/")){
       if(!s.EndsWith("/samples.sha256",StringComparison.Ordinal))continue;
       foreach(Match match in Regex.Matches(Read(entry,1<<20),@"(?i)\b[a-f0-9]{64}\b")){
        hashes.Add(match.Value);if(hashes.Count>60000)throw new InvalidDataException("指纹数量异常");
       }
      }else{
       if(!s.StartsWith("yara/")&&!s.StartsWith("rules/")||s.Contains("/hacktools/")||s.Contains("/generic/")||
          !s.EndsWith(".yar")&&!s.EndsWith(".yara"))continue;
       rules.Append(Read(entry,1<<20)).Append("\n\n");
       if(rules.Length>12<<20)throw new InvalidDataException("规则包过大");
      }
      files++;
     }
     if(files<40)throw new InvalidDataException("上游数据量异常，保留旧库");
    }
   }
  }
  var next=new RuleBook(rules.ToString(),string.Join("\n",hashes),string.Join("\n",revisions));
  var old=Current();if(next.Rules<old.Rules*0.9||next.Digests.Count<old.Digests.Count*0.9)
   throw new InvalidDataException("检测数据骤减，保留现有库");
  return next;
 }
}
