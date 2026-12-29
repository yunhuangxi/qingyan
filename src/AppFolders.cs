using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

public sealed class AppFolder:Row{
 public bool Possible;
 public int Count,Skipped,Dirs;
 internal string DirectoryId;
 public string Volume=>Skipped==0?(Size>0?C.Fmt(Size):Count>0?"仅空文件":Dirs>0?"仅空目录":"空文件夹"):Size>0?"至少 "+C.Fmt(Size):"未能完整读取";
}
public sealed class AppFolders{
 public readonly List<AppFolder> Confirmed=new List<AppFolder>(),Possible=new List<AppFolder>();
 public int Shared,Unavailable;
 public string Summary{
  get{
   var partial=Confirmed.Any(x=>x.Skipped!=0);
   long n=Confirmed.Sum(x=>x.Size);
   string bytes=n>0?(partial?"至少 ":"")+C.Fmt(n):partial?"大小未核实":Confirmed.Count==0?"未找到明确关联":"仅含空目录或空文件";
   return "明确关联 "+Confirmed.Count+" 个    ·    "+(n>0?"实测占用 ":"")+bytes+
    (Shared>0?"    ·    排除共享 "+Shared:"")+(Unavailable>0?"    ·    未能核实 "+Unavailable:"");
  }
 }
}
public partial class Files{
 // Measure directory entries, including locked files. Delete permission is irrelevant to measurement.
 public static AppFolder MeasureAppFolder(string path,Work w){
  Guard(path);var result=new AppFolder{Path=path,Name=Path.GetFileName(path)};
  void walk(string dir,int level){
   w.Check();if(level>255){result.Skipped++;return;}
   uint flags=GetFileAttributes(Long(dir));
   if(flags==uint.MaxValue||(flags&16)==0)throw new IOException("目录已变化或不可读取");
   using(var pin=InspectNode(dir,false,true,true,flags,out var meta)){
    if(level==0)result.DirectoryId=meta.ID;
    foreach(var e in Children(dir)){
     if(((result.Count+result.Dirs)&255)==0){w.Check();w.Info="核对 "+result.Name+"    "+result.Count.ToString("N0")+" 个文件";}
     if((e.attr&0x4C1400)!=0){result.Skipped++;continue;}
     if((e.attr&16)!=0){
      result.Dirs++;
      try{walk(dir+@"\"+e.name,level+1);}catch(OperationCanceledException){throw;}
      catch(Exception ex)when(ex is IOException||ex is UnauthorizedAccessException||ex is System.ComponentModel.Win32Exception){result.Skipped++;}
     }else{result.Count++;result.Size+=((long)e.hi<<32)|e.lo;}
    }
   }
  }
  walk(path,0);
  result.Value=result.Volume;result.When=result.Count.ToString("N0")+" 个文件";
  result.More="按目录项统计文件逻辑大小，含隐藏与被占用文件。"+(result.Skipped>0?"有 "+result.Skipped+" 项为链接、脱机或无法读取，未计入。":"");
  return result;
 }
}
public static partial class Programs{
 static readonly StringComparer Ignore=StringComparer.OrdinalIgnoreCase;
 static readonly HashSet<string> CommonNames=new HashSet<string>(new[]{
  "users","documents","downloads","desktop","public","music","videos","pictures","program files","program files (x86)","programdata","programs","appdata","local","roaming","locallow","packages",
  "common files","microsoft","windows","windowsapps","google","adobe","tencent","kingsoft","openai","mozilla","lenovo","baidu","intel","nvidia","nvidia corporation","amd","apple","autodesk","jetbrains",
  "cache","temp","tmp","log","logs","data","user data","application","applications","apps","client","runtime","webview","resources","app","update","updater","bin","lib","shared","common","tools","setup","installer","uninstall","uninstaller","launcher","support","crashdumps","system","software","config","backup","packages","package cache","driver","drivers","plugins","service","services","profiles","system32","electron"
 },Ignore);
 static string LeafOf(string p)=>C.Local(p)?Path.GetFileName(p.TrimEnd('\\')):"";
 static string ParentOfFile(string p)=>C.Local(p)?Path.GetDirectoryName(p):"";
 static bool Specific(string name)=>!string.IsNullOrWhiteSpace(name)&&name.Length>=2&&name.Length<=120&&name==name.Trim()&&!name.EndsWith(".")&&!CommonNames.Contains(name)&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!name.All(x=>char.IsDigit(x)||x=='.'||x=='-');
 static string Product(string s){
  s=(s??"").Trim();
  for(int i=0;i<3;i++)s=Regex.Replace(s,@"\s+(?:\((?:x86|x64|arm64|user|system|32[- ]bit|64[- ]bit|当前用户)\)|(?:version\s*|v)?\d+(?:\.\d+){1,4}|x64|x86|arm64)$","",RegexOptions.IgnoreCase).Trim();
  return s;
 }
 static string Vendor(string s)=>Regex.Replace((s??"").Trim(),@"[ ,，]*(?:Co\.,?\s*Ltd\.?|Corporation|Inc\.?|Limited|LLC|有限公司)$","",RegexOptions.IgnoreCase).Trim();
 static bool SameProgram(Row a,Row b){
  if(ReferenceEquals(a,b))return true;
  if(!string.IsNullOrWhiteSpace(a.AppIdentity)&&!string.IsNullOrWhiteSpace(b.AppIdentity))
   return C.Eq(a.AppIdentity,b.AppIdentity)&&C.Eq(a.Name,b.Name)&&C.Eq(a.Path,b.Path);
  return C.Eq(a.Name,b.Name)&&C.Eq(a.Key,b.Key)&&C.Eq(a.Path,b.Path)&&C.Eq(a.Extra,b.Extra);
 }
 static bool Overlaps(string dir,string other)=>C.Local(other)&&(C.Under(other,dir)||C.Under(dir,other));
 static bool SharedWithAnother(string dir,Row app,IEnumerable<Row> installed){
  foreach(var r in installed){
   if(SameProgram(r,app))continue;
   if(Overlaps(dir,r.Path)||Overlaps(dir,r.InstallLocation))return true;
   if(C.Local(r.DisplayExe)&&C.Under(r.DisplayExe,dir)||C.Local(r.RemoveExe)&&C.Under(r.RemoveExe,dir))return true;
  }
  return false;
 }
 static bool IsContainer(string p,Row app){
  if(!CandidateDirectory(p))return true;
  var leaf=LeafOf(p);
  if(!Specific(leaf)||C.Eq(leaf,app.Extra)||C.Eq(leaf,Vendor(app.Extra)))return true;
  foreach(var root in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.CommonDocuments,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.UserProfile,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
   string protectedRoot=Environment.GetFolderPath(root);
   if(!string.IsNullOrEmpty(protectedRoot)&&C.Under(protectedRoot,p))return true;
  }
  return false;
 }
 internal static bool SafeAppPath(string path,Row app,IEnumerable<Row> installed)=>!IsContainer(path,app)&&!SharedWithAnother(path,app,installed);
 internal static void VerifyAppPath(Row app,string path,AppFolder match,AppInventory known=null){
  if(!C.Local(path)||!C.Eq(path,match?.Path??app.Path))throw new IOException("所选目录已变化，请刷新。");
  var inventory=known??Inventory(false);
  if(!SafeAppPath(path,app,inventory.Installed))throw new IOException("系统、厂商共享目录或其他软件正在使用该位置，已保留。");
  if(match==null&&!app.HasInstallFolder)throw new IOException("没有已核实的安装位置。");
  if(app.HasInstallFolder&&!string.IsNullOrEmpty(app.AppIdentity)&&!inventory.Installed.Any(z=>SameProgram(z,app)&&z.HasInstallFolder))
   throw new IOException("安装登记已变化，请重新选择软件。");
  if(match!=null&&match.Kind!="安装目录"&&inventory.Installed.Any(z=>!SameProgram(z,app)&&C.Eq(Product(z.Name),Product(app.Name))))throw new IOException("存在多个同名安装，无法确认该目录归属。");
 }
 static string DeletedKey(Row r)=>C.Hash(r.AppIdentity+"|"+r.Name+"|"+r.Path+"|"+r.Note);
 internal static void RememberRemoved(Row app){
  if(!app.HasInstallFolder||string.IsNullOrEmpty(app.AppIdentity)||Probe(app.Path,true)!=Proof.Missing)return;
  var ids=C.Get<List<string>>("removed-software.json");string key=DeletedKey(app);
  if(!ids.Contains(key)){ids.Insert(0,key);C.Put("removed-software.json",ids.Take(500).ToList());}
 }
 static IEnumerable<string> Places(){
  foreach(var id in new[]{Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86})
   yield return Environment.GetFolderPath(id);
  string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  if(C.Local(local)){yield return Path.Combine(local,"Programs");yield return Path.Combine(Path.GetDirectoryName(local),"LocalLow");}
 }
 // Product-specific aliases are only applied to an exact product name. Never search by publisher substring.
 static readonly Dictionary<string,string[]> DataNames=new Dictionary<string,string[]>(Ignore){
  {"Microsoft Visual Studio Code",new[]{"Code"}},{"Visual Studio Code",new[]{"Code"}},
  {"Google Chrome",new[]{@"Google\Chrome"}},{"Microsoft Edge",new[]{@"Microsoft\Edge"}},
  {"Mozilla Firefox",new[]{@"Mozilla\Firefox"}},{"WPS Office",new[]{@"Kingsoft\WPS Office"}},
  {"微信",new[]{@"Tencent\WeChat",@"Tencent\Weixin"}},{"WeChat",new[]{@"Tencent\WeChat",@"Tencent\Weixin"}},
  {"QQ",new[]{@"Tencent\QQ",@"Tencent\QQNT"}},{"腾讯QQ",new[]{@"Tencent\QQ",@"Tencent\QQNT"}},
  {"百度网盘",new[]{"BaiduNetdisk"}},{"Google Antigravity",new[]{"Antigravity"}},{"Codex",new[]{"Codex"}},{"Antigravity",new[]{"Antigravity"}},{"ixBrowser",new[]{"ixBrowser"}},{"TRAE SOLO CN",new[]{"TRAE SOLO CN"}}
 };
 static Dictionary<string,string> Rules(Row app){
  var rules=new Dictionary<string,string>(Ignore);
  string title=Product(app.Name),vendor=Vendor(app.Extra);
  void add(string name,string proof){
   if(!Specific(name)||C.Eq(name,app.Extra)||C.Eq(name,vendor))return;
   if(!rules.ContainsKey(name)||proof!="")rules[name]=proof;
  }
  add(title,"");
  if(DataNames.TryGetValue(title,out var known))foreach(string rule in known)rules[rule]="产品专属路径";
  foreach(string parent in new[]{vendor,app.Extra}.Distinct(Ignore)){
   if(string.IsNullOrWhiteSpace(parent)||parent.Length<2||parent.Length>100||parent.IndexOfAny(Path.GetInvalidFileNameChars())>=0||parent.EndsWith(".")||parent!=parent.Trim()||C.Eq(parent,title))continue;

   if(Specific(title)&&!C.Eq(title,vendor))rules[Path.Combine(parent,title)]="厂商与产品目录均匹配";
  }
  return rules;
 }
 public static AppFolders InspectApp(Row app,Work w)=>InspectApp(app,w,Places(),Inventory(false).Installed);
 public static AppFolders InspectApp(Row app,Work w,IEnumerable<string> searchRoots,IEnumerable<Row> inventory){
  if(app==null||string.IsNullOrWhiteSpace(app.Name))throw new ArgumentException("请选择一款软件。");
  w.Check();var result=new AppFolders();var roots=searchRoots.Where(C.Local).Distinct(Ignore).ToList();var programs=inventory.ToList();
  var others=programs.Where(x=>!SameProgram(x,app)).ToArray();
  var competing=new HashSet<string>(others.SelectMany(x=>Rules(x).Keys),Ignore);
  bool multiple=others.Any(x=>C.Eq(Product(app.Name),Product(x.Name)));
  var candidates=new Dictionary<string,Tuple<string,string>>(Ignore);
  var rejected=new HashSet<string>(Ignore);
  void offer(string path,string type,string reason,bool ambiguous=false){
   w.Check();path=Absolute(path??"");
   if(path==""||candidates.ContainsKey(path)||rejected.Contains(path))return;
   var state=Probe(path,true);if(state==Proof.Missing)return;
   if(state==Proof.Unknown){result.Unavailable++;rejected.Add(path);return;}
   if(ambiguous||!SafeAppPath(path,app,programs)){result.Shared++;rejected.Add(path);return;}
   if(candidates.Keys.Any(x=>Overlaps(path,x)))return;
   candidates.Add(path,Tuple.Create(type,reason));
  }
  if(C.Local(app.Path)){
   bool registered=app.HasInstallFolder||C.Eq(app.InstallLocation,app.Path);
   bool sameBinary=C.Eq(ParentOfFile(app.DisplayExe),app.Path)&&C.Eq(ParentOfFile(app.RemoveExe),app.Path)&&!C.Eq(app.DisplayExe,app.RemoveExe);
   bool namedExe=C.Eq(ParentOfFile(app.DisplayExe),app.Path)&&C.Eq(Product(app.Name),LeafOf(app.Path))&&C.Eq(Product(app.Name),Path.GetFileNameWithoutExtension(LeafOf(app.DisplayExe)))&&Probe(app.DisplayExe,false)==Proof.Exists;
   if(registered)offer(app.Path,"安装目录","Windows 安装位置登记");
   else if(namedExe)offer(app.Path,"安装目录","程序路径与产品名均匹配");
   else if(sameBinary&&!(app is AppEntry))offer(app.Path,"安装目录","主程序与卸载器位于同一目录");
  }
  foreach(var pair in Rules(app)){
   bool ambiguous=competing.Contains(pair.Key)||multiple;
   foreach(var root in roots){
    if(!C.Local(root))continue;
    if(pair.Value=="产品专属路径"&&!new[]{"Local","Roaming","LocalLow","ProgramData"}.Contains(LeafOf(root),Ignore))continue;
    if(C.Eq(pair.Key,"Code")&&pair.Value=="产品专属路径"&&!C.Eq(LeafOf(root),"Roaming"))continue;
    string path=Path.Combine(root,pair.Key);
    if(!C.Under(path,root))continue;
    bool weak=pair.Value=="";
    offer(path,weak?"同名候选":"数据目录",weak?"仅名称相同，归属未确认":pair.Value,ambiguous);
   }
  }
  foreach(var pair in candidates){
   w.Check();
   try{
    var row=Files.MeasureAppFolder(pair.Key,w);
    row.Kind=pair.Value.Item1;row.Note=pair.Value.Item2;row.Possible=row.Kind=="同名候选";row.More=row.Note+"。"+row.More;
    (row.Possible?result.Possible:result.Confirmed).Add(row);
   }catch(OperationCanceledException){throw;}catch(Exception ex)when(ex is IOException||ex is UnauthorizedAccessException||ex is System.ComponentModel.Win32Exception){result.Unavailable++;}
  }
  result.Confirmed.Sort((a,b)=>b.Size.CompareTo(a.Size));result.Possible.Sort((a,b)=>b.Size.CompareTo(a.Size));return result;
 }
}
