using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Threading;
using System.Diagnostics;
public class AIPlace{
 public string Root,App,Type;
 public AIPlace(string root,string name,string type){Root=root.TrimEnd('\\');App=name;Type=type;}
}
public partial class AI{
 public Files Scan; public ReviewBook Book=new ReviewBook();
 public class Area:Row{public ReviewGroup FilesGroup=new ReviewGroup();public long Stamp;public bool TopFiles;public bool Stale,Version;public string Description,Detail,Alias;internal string OriginalNote;public long OldBefore;}
 public Dictionary<string,Area> Areas=new Dictionary<string,Area>(StringComparer.OrdinalIgnoreCase);
 void CollectArea(Item item,string project,string label,bool stale){
 var basePath=project+@"\work";int split=item.P.IndexOf('\\',basePath.Length+1);string key=split<0?basePath:item.P.Substring(0,split);
 if(!Areas.TryGetValue(key,out var area)){
 area=new Area{Name=split<0?"工作区直属文件":Path.GetFileName(key),Path=key,Kind=label,TopFiles=true,Stale=stale};
 area.FilesGroup.Name=label+"   /   "+area.Name;area.FilesGroup.Level=1;Areas.Add(key,area);}
 area.Stamp=Math.Max(item.Stamp,area.Stamp);area.FilesGroup.Add(item);
 }
 public void FinalizeAreas(){foreach(var area in Areas.Values.Concat(Iterations.Values).Concat(Environments.Values)){
 var g=area.FilesGroup;area.Size=g.Bytes;area.Value=C.Fmt(area.Size);area.When=C.Safe(()=>DateTime.FromFileTime(area.Stamp).ToString("yyyy-MM-dd"),"未知");
 area.Note=g.Data.Count.ToString("N0")+" 项 · "+(area.Version?area.Description:area.Stale?"待复核":"近期项目");
 area.More=string.Join("   /   ",g.Data.GroupBy(f=>f.Category.Name).OrderByDescending(z=>z.Sum(f=>f.S)).Take(5).Select(z=>z.Key+" "+C.Fmt(z.Sum(f=>f.S))))+"    双击展开文件。";
 if(area.OldBefore>0){UpdateDeviceInfo(area);area.Note=(area.Stale?"久未修改":"近期修改")+" · "+area.Description;area.More=area.Detail+"    "+area.More;}
 }}

 public List<AIPlace> Locations=new List<AIPlace>();public int Pending;public long PendingBytes;
 public static readonly string[] Apps={"Codex","Antigravity","Claude","Cursor","Windsurf"};
 public static int Days(Options o)=>Math.Min(3650,Math.Max(1,o.AIAge));
 public static int Interval(Options o)=>Math.Min(365,Math.Max(1,o.AIEvery));
 public static bool CacheBlob(string n)=>Regex.IsMatch(n,@"^(?:[a-f0-9]{8,64}_[0-9s]+|f_[a-f0-9]{5,12}|data_[0-9]|[a-f0-9]{32,64})$",RegexOptions.IgnoreCase);
 static bool Any(string p,params string[] keys){foreach(string s in keys)if(p.Contains(s))return true;return false;}
 static bool Ends(string p,string keys)=>keys.Contains("|"+Files.Ext(p)+"|");
 public static List<AIPlace> Places(Options o){
 string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
 string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 string roam=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
 string docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
 var places=new List<AIPlace>();
 void add(string path,string app,string type){
 if(!C.Local(path)||!Directory.Exists(path)||places.Any(z=>C.Eq(z.Root,path)))return;
 places.Add(new AIPlace(path,app,type));}
 add(Path.Combine(home,".codex"),"Codex","codex");
 add(Environment.GetEnvironmentVariable("CODEX_HOME"),"Codex","custom");
 add(Path.Combine(home,@"Documents\Codex"),"Codex","work");
 add(Path.Combine(docs,"Codex"),"Codex","work");
 add(Path.Combine(home,@".gemini\antigravity"),"Antigravity","gemini");
 add(Path.Combine(home,@".gemini\antigravity-ide"),"Antigravity","gemini");
 add(Path.Combine(home,".antigravity"),"Antigravity","gemini");
 add(Path.Combine(home,".antigravity-ide"),"Antigravity","gemini");
 add(Path.Combine(local,"antigravity-updater"),"Antigravity","updater");
 foreach(var name in Apps){
 foreach(var parent in new[]{home,Path.Combine(home,".gemini"),Path.Combine(local,"Temp")}){
 var prefix=C.Eq(parent,home)?"."+name:name;
 foreach(var dir in C.Safe(()=>Directory.GetDirectories(parent,prefix+"*"),new string[0])){
 var basename=Path.GetFileName(dir);if(!basename.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))continue;
 string rest=basename.Substring(prefix.Length).ToLowerInvariant();
 if(Any(rest,"backup",".bak",".old","-old","_old","备份"))add(dir,name,"backup");
 else if(C.Eq(parent,Path.Combine(local,"Temp"))&&(rest==""||rest.StartsWith("-")||rest.StartsWith("_")||rest.StartsWith(".")))add(dir,name,"trace");
 }}

 add(Path.Combine(roam,name),name,"desktop");add(Path.Combine(local,name),name,"desktop");
 if(name!="Codex"&&name!="Antigravity")add(Path.Combine(home,"."+name.ToLowerInvariant()),name,"agent");
 foreach(string baseDir in new[]{local,roam}){
 foreach(var d in C.Safe(()=>Directory.GetDirectories(baseDir,name+"*"),new string[0])){
 var basename=Path.GetFileName(d);if(basename.Length<name.Length)continue;var rest=basename.Substring(name.Length).ToLowerInvariant();if(rest.Contains("backup")||rest.Contains("old")||rest.Contains("备份"))add(d,name,"backup");}}
 }
 foreach(string pkg in C.Safe(()=>Directory.GetDirectories(Path.Combine(local,"Packages"),"OpenAI.Codex_*"),new string[0])){
 foreach(var part in new[]{@"LocalCache\Roaming",@"LocalCache\Local"}){
 var sub=Path.Combine(pkg,part);
 foreach(string d in C.Safe(()=>Directory.GetDirectories(sub,"Codex*"),new string[0]))
 add(d,"Codex",C.Eq(Path.GetFileName(d),"Codex")?"desktop":"backup");}
 foreach(string part in new[]{"LocalState","TempState","AC"})add(Path.Combine(pkg,part),"Codex","agent");}
 foreach(var p in (o.AIFolders??"").Split('|'))if(p.Length>3)add(p,"附加目录","custom");
 return places.OrderByDescending(z=>z.Root.Length).ToList();}
 static readonly Regex repeat=new Regex(@"(?:\.resolved\.\d+|[_. -](?:v|ver|rev|draft|iter|copy|version)\d+(?:\.\w+)?|\(\d+\)\.\w+|\.bak|\.old)$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly Regex dated=new Regex(@"^\d{4}-\d{2}-\d{2}$",RegexOptions.Compiled);
 static readonly Regex cacheArea=new Regex(@"\\(?:cache\\cache_data|code cache\\(?:js|wasm)|gpucache|grshadercache|dawnwebgpucache|shadercache|dawngraphitecache|gpupersistentcache)\\[^\\]+$",RegexOptions.Compiled);
 static readonly string[] personal={@"\.git\",@"\.ssh\",@"\.aws\",@"\.gnupg\",@"\secrets\",@"\auth.json",@"\credentials",@"\cookies",@"\login data",@"\local storage\",@"\indexeddb\",@"\session storage\",@"\network\",@"\history",@"\sessions\",@"\archived_sessions\",@"\conversations\",@"\memories\",@"\memory\",@"\knowledge\",@"\settings.json",@"\keychain",@"\globalstorage\",@"\workspaceStorage\".ToLowerInvariant(),@"\config.toml",@"\.env",@"\transcript.jsonl",@"\artifacts\memory\",@"\skills\",@"\plugins\",@"\automations\",@"\worktrees\",@"\user_rules\",@"\generated_images\",@"\token",@"\.sandbox",@"\profiles\"};
 public static HashSet<string> BusyTools(){
 var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var p in Process.GetProcesses())using(p)try{
 string name=p.ProcessName.ToLowerInvariant();foreach(string a in Apps)if(name.StartsWith(a.ToLowerInvariant()))set.Add(a);
 if(name.StartsWith("language_server_windows"))set.Add("Antigravity");
 }catch{}return set;}
 static bool IsWork(AIPlace root,string file,out string project,out string rel){
 project="";rel="";if(root.Type!="work")return false;
 var part=file.Substring(root.Root.Length+1).Split(new[]{'\\'},4);
 if(part.Length<4||!dated.IsMatch(part[0])||!C.Eq(part[2],"work"))return false;
 project=Path.Combine(root.Root,part[0],part[1]);rel=@"\"+part[3].ToLowerInvariant();return true;}
 static string AbsoluteFolder(string p){var ix=p.LastIndexOf('\\');return ix>2?p.Substring(0,ix):"";}
 public static bool ConfirmCopy(Item f,Stream input,Work w){
 if(f.KeepPath==null)return true;
 var fi=new FileInfo(f.KeepPath);if(!fi.Exists||fi.Length!=f.S)return false;
 var alt=new Item{P=f.KeepPath,S=fi.Length,Stamp=fi.LastWriteTimeUtc.ToFileTimeUtc()};
 using(var fs=Files.Open(alt,out var id,false,true)){
 if(id==f.Suggested)return false;
 var b=new byte[65536];var c=new byte[65536];int n;input.Position=0;
 while((n=input.Read(b,0,b.Length))>0){w.Check();if(fs.Read(c,0,n)!=n)return false;for(int i=0;i<n;i++)if(b[i]!=c[i])return false;}
 input.Position=0;return fs.ReadByte()<0;}}
 public static AI Analyze(Options o,Work w,List<AIPlace> places=null,bool manual=true){
 var ai=new AI{Scan=new Files(o),Locations=places??Places(o)};
 var scan=ai.Scan;
 if(ai.Locations.Count==0){scan.Done=true;scan.Scope="未找到已知目录";return ai;}
 scan.Scan(ai.Locations.Select(x=>x.Root),w,true);
 if(manual){ai.FindLinkedEnvironments(o,w);ai.CollectEnvironments(o,w);}
 var cutoff=DateTime.UtcNow.AddDays(-Days(o)).ToFileTimeUtc();var running=BusyTools();
 var activity=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
 var outputs=new Dictionary<string,List<Item>>(StringComparer.OrdinalIgnoreCase);
 var python=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 var work=ai.Locations.Where(x=>x.Type=="work").ToList();
 foreach(var f in scan.Items){
 if(f.P.EndsWith(".py",StringComparison.OrdinalIgnoreCase)&&!f.Cloud)python.Add(f.P);
 foreach(var l in work)if(C.Under(f.P,l.Root)){
 var v=f.P.Substring(l.Root.Length+1).Split(new[]{'\\'},4);if(v.Length<4||!dated.IsMatch(v[0]))break;
 var project=Path.Combine(l.Root,v[0],v[1]);long time;activity.TryGetValue(project,out time);if(f.Stamp>time)activity[project]=f.Stamp;
 if(C.Eq(v[2],"outputs")&&f.S>0&&!f.Cloud){string k=project+"|"+f.S;if(!outputs.ContainsKey(k))outputs[k]=new List<Item>();outputs[k].Add(f);}
 break;}}
 var appRoot=Path.GetDirectoryName(C.Bin);
 var exclusions=(o.Exclusions??"").Split('|',';','\n').Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
 var labels=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 var roots=ai.Locations.Select(z=>new {Location=z,Prefix=z.Root+@"\"}).ToArray();
 int n=0;foreach(var f in scan.Items){
 if((++n&255)==0){w.Check();w.Info="检查 AI 工具的缓存、会话与项目副本    "+n.ToString("N0")+" / "+scan.Items.Count.ToString("N0");}
 if(f.EnvironmentKey!=null)continue;
 if(AndroidPart(f.P)){f.Policy=3;continue;}
 AIPlace root=null;foreach(var loc in roots)if(f.P.StartsWith(loc.Prefix,StringComparison.OrdinalIgnoreCase)){root=loc.Location;break;}if(root==null)continue;
 string path=f.P.Substring(root.Root.Length).ToLowerInvariant();string app=root.App;
 bool old=f.Stamp>0&&f.Stamp<cutoff&&f.S>0;
 bool excluded=f.Cloud||(f.Attr&(1|4|0x4000))!=0||C.Under(f.P,C.Root)||C.Under(f.P,appRoot)||exclusions.Any(x=>C.Under(f.P,x));
 bool isWork=IsWork(root,f.P,out var project,out var rel);
 bool codex=root.Type=="work"||root.Type=="codex"||C.Eq(root.App,"Codex");
 if(codex){if(isWork){if(!labels.TryGetValue(project,out app))labels[project]=app=Path.GetFileName(Path.GetDirectoryName(project))+"  "+Path.GetFileName(project);}
 else app=root.Type=="work"?"交付目录与其他资料":(root.Type=="backup"||root.Type=="trace")?"历史备份与临时目录":"客户端与本地数据";}
 bool safe=old&&!excluded;
 bool skipOpen=running.Contains(root.App);
 void add(string category,string why,byte policy=3){
 f.Policy=excluded?(byte)3:policy;
 if(f.Policy==1){if(!isWork)f.Tool=root.App;
 if(!safe){f.Policy=2;}
 else if(skipOpen&&!isWork){ai.Pending++;ai.PendingBytes+=f.S;f.Policy=3;why+=" · 应用在运行，本轮不自动处理";}
 else{ai.Book.Suggest(f,scan);if(f.Suggested==null)f.Policy=3;}}
 if(f.Policy==3)return;
 ai.Book.Add(f,app,category,why,codex?root.App:null);
 if(isWork)ai.CollectArea(f,project,app,activity.TryGetValue(project,out long modified)&&modified<cutoff);}
 if(excluded){add("已保护或未下载","按本地排除规则或文件属性保留");continue;}
 if(root.Type=="trace"){add("临时目录留痕","按工具目录名匹配，可能来自安装或进行中的任务，保留");continue;}
 if(root.Type=="backup"){add("历史整包备份","旧配置或备份可能是唯一恢复点，先核实版本");continue;}
 if(root.Type=="work"&&!isWork){
 if(path.Contains(@"\outputs\"))add("最终交付","最终文件与已发布版本始终保留");
 else add("其他项目资料","不属于约定的 work 目录，保留");continue;}
 if(root.Type=="gemini"&&(path.StartsWith(@"\brain\")||path.StartsWith(@"\conversations\")||path.StartsWith(@"\knowledge\"))){
 if(repeat.IsMatch(f.Name))add("记忆迭代快照","可能用于还原推理过程，保留原件");
 else if(path.Contains(@"\.system_generated\"))add("过程记录与上下文","可能关联会话恢复，默认保留");
 else add("记忆与会话","包含历史会话、工作计划或长期记忆");continue;}
 if(Any(path,personal)||Ends(path,"|.pb|.db|.sqlite|.sqlite3|.db-shm|.db-wal|.pem|.key|.kdbx|.pfx|.cer|.jsonl|")||path.Contains(@"\outputs\")){
 add(Any(path,@"\sessions\",@"\memories\",@"\memory\",@"\history",@"\archived_sessions\",@"\conversations\")?"记忆与会话":"配置、源码与持久数据","保留登录、记忆、插件、数据库和其他不可再生数据");continue;}
 if(isWork){
 bool stale=activity.TryGetValue(project,out long last)&&last<cutoff;
 bool test=Any(rel,@"\qa\",@"\tests\",@"\test\",@"\fixtures\",@"\smoke\",@"\screenshots\",@"\previews\",@"\preview\",@"\test-results\",@"\snapshots\",@"\validation\");
 bool build=Any(rel,@"\build\",@"\release\",@"\releases\",@"\dist\",@"\out\",@"\artifacts\",@"\packaging\");
 bool version=repeat.IsMatch(f.Name);
 bool tool=Any(rel,@"\tools\",@"\node_modules\",@"\.venv\",@"\venv\",@"\site-packages\",@"\vendor\",@"\runtime\",@"\packages\");
 int py=path.LastIndexOf(@"\__pycache__\",StringComparison.Ordinal);bool compiled=py>=0&&path.EndsWith(".pyc",StringComparison.Ordinal);
 if(compiled){
 var nm=f.Name;int mark=nm.IndexOf(".cpython-",StringComparison.OrdinalIgnoreCase);if(mark<0)mark=nm.Length-4;
 var src=root.Root+path.Substring(0,py)+@"\"+nm.Substring(0,mark)+".py";
 if(!python.Contains(src)){add("独立字节码","无法找到匹配的 Python 源码，保留");continue;}
 f.SourcePath=src;
 }
 if(compiled||Any(rel,@"\.pytest_cache\v\cache\",@"\.ruff_cache\",@"\.mypy_cache\")&&Ends(path,"|.json|.cache|.bin|")||build&&Ends(path,"|.ilk|.tlog|")){
 add("可再生构建缓存",stale?"旧项目的编译中间文件或测试缓存":"项目近期仍在修改，暂不处理",stale?(byte)1:(byte)3);continue;}
 if(tool){add("工具与项目依赖","环境、依赖或本地工具，删除后可能需要重新安装");continue;}
 if(stale&&safe&&(build||test||version)&&!Ends(path,"|.cs|.cpp|.h|.py|.js|.ts|.md|.txt|.java|.json|.ps1|.yml|.xml|.toml|")&&outputs.TryGetValue(project+"|"+f.S,out var candidates)){
 try{using(var input=Files.Open(f,out _,false,true)){
 foreach(var a in candidates.Take(12)){f.KeepPath=a.P;if(ConfirmCopy(f,input,w))break;f.KeepPath=null;}
 }}catch(OperationCanceledException){throw;}catch(Exception e){f.KeepPath=null;scan.Issue(f.P,e.Message,"副本核验");}
 if(f.KeepPath!=null){add("与交付一致的副本","已逐字节核对另存的 outputs，删除前再次核验",1);continue;}}
 if(Ends(path,"|.vhd|.vhdx|.qcow2|.vmdk|.vdi|.iso|"))add("虚拟磁盘与镜像","可能含独立环境，仅供定位");
 else if(Ends(path,"|.cs|.py|.ts|.cpp|.ps1|.js|.java|.h|.rs|.sh|.go|.ipynb|.env|.ini|.yaml|.yml|.toml|"))add("项目源码","保留可编辑源文件");
 else if(test||version||build||rel.EndsWith(".tmp")){
 string cat=test?"测试样本与预览":version?"迭代版本":build?"构建与发布暂存":"临时过程文件";
 add(cat,stale?"没有确认完全相同的最终副本，需要人工判断":"近期项目，暂不清理",3);}
 else add("其他过程资料","工作目录可能含独有输入和中间成果，保留");continue;}
 if(root.Type=="custom"){add("附加目录资料","仅统计自定义范围，不参与自动清理");continue;}
 if(root.Type=="desktop"&&cacheArea.IsMatch(path)&&CacheBlob(f.Name)){
 add("网页与渲染缓存","可由应用重新生成，跳过正在运行的工具",old?(byte)1:(byte)3);continue;}
 if(root.Type=="codex"&&path.StartsWith(@"\cache\remote_plugin_catalog\")&&path.EndsWith(".json")){
 add("插件目录缓存","远端插件目录索引，联网时可重建，保留安装的插件",old?(byte)1:(byte)3);continue;}
 if((root.Type=="codex"||root.Type=="gemini"||root.Type=="desktop")&&Any(path,@"\tmp\",@"\.tmp\",@"\temp\")&&Ends(path,"|.tmp|.cache|.part|")&&f.S<256L*1048576){add("过期临时片段","限临时目录内的旧片段",old?(byte)1:(byte)3);continue;}
 if((path.StartsWith(@"\logs\")||path.StartsWith(@"\crashpad\")||path.StartsWith(@"\crashes\"))&&Ends(path,"|.log|.dmp|.mdmp|.etl|.log.gz|")){add("诊断日志与转储","可能有排错价值，手动复核",old?(byte)2:(byte)3);continue;}
 if(Any(path,@"\scratch\",@"\tmp\",@"\.tmp\",@"\cache\",@"\code cache\",@"\gpucache\"))add("其他缓存与草稿","可能包含会话状态或独有草稿，保留");
 else if(root.Type=="updater"||Any(path,@"\packages\",@"\bin\",@"\lib\"))add("运行库与安装包","含正在使用的运行时或未完成的更新");
 else add("其他持久数据","未命中明确可删除的规则，保留");
 }
 if(manual){ai.CollectIterations(o,w);
 foreach(var area in ai.Iterations.Values)foreach(var f in area.FilesGroup.Data){
 if(f.Owner?.Parent?.Name!="项目版本")continue;
 foreach(var l in work)if(C.Under(f.P,l.Root)&&IsWork(l,f.P,out var dir,out _)){
 ai.CollectArea(f,dir,area.Kind,activity.TryGetValue(dir,out var modified)&&modified<cutoff);break;}}}
 ai.FinalizeAreas();return ai;}
 static string Key(Options o)=>o.AIAnchor+"|"+o.AIClock+"|"+Interval(o)+"|"+Days(o);
 static DateTime Scheduled(Options o,DateTime now,out DateTime due){
 var marker=C.Safe(()=>File.ReadAllText(C.Data("ai-next")),"").Split(';');
 if(marker.Length==3&&marker[0]==Key(o)&&DateTime.TryParseExact(marker[1],"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime cycle)&&DateTime.TryParseExact(marker[2],"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime wake)){due=wake;return cycle;}
 DateTime date;if(!DateTime.TryParseExact(o.AIAnchor,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))date=now.Date.AddDays(Interval(o));
 TimeSpan time;if(!TimeSpan.TryParseExact(o.AIClock,@"hh\:mm",CultureInfo.InvariantCulture,out time))time=TimeSpan.Zero;
 due=date.Date+time;return due;}
 public static DateTime Next(Options o,DateTime now){Scheduled(o,now,out var due);return due;}
 static void SetNext(Options opt,DateTime date,DateTime wake){C.Write(C.Data("ai-next"),Key(opt)+";"+date.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)+";"+wake.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture));C.Write(C.Data("ai-due"),opt.AIEnabled?wake.ToUniversalTime().ToFileTimeUtc().ToString():"0");}
 public static void Schedule(Options o,DateTime now,bool reset){
 if(reset||string.IsNullOrEmpty(o.AIAnchor))o.AIAnchor=now.Date.AddDays(Interval(o)).ToString("yyyy-MM-dd");
 C.Save(o);var date=Scheduled(o,now,out var due);SetNext(o,date,due);}
 public static void Due(){
 if(C.Admin)return;
 using(var m=new Mutex(true,@"Local\Qingyan.AI."+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value,out bool mine)){
 if(!mine)return;var opt=C.Opt;if(!opt.AIEnabled)return;var now=DateTime.Now;
 var date=Scheduled(opt,now,out var wake);if(string.IsNullOrWhiteSpace(opt.AIAnchor)){Schedule(opt,now,false);return;}
 if(now<wake){SetNext(opt,date,wake);return;}
 try{var w=new Work();var ai=Analyze(opt,w,wake==date?null:Places(opt).Where(x=>x.Type!="work"&&x.Type!="custom").ToList(),false);Apply(ai,w,opt,date);
 }catch(Exception e){C.Log("AI 专清","自动任务失败",C.Human(e),true);C.Write(C.Data("ai-due"),DateTime.UtcNow.AddHours(4).ToFileTimeUtc().ToString());}
 }}
 public static void Apply(AI ai,Work w,Options opt,DateTime date){
 bool valid(){var latest=C.Opt;return latest.AIEnabled&&Key(latest)==Key(opt)&&latest.AIFolders==opt.AIFolders&&latest.Exclusions==opt.Exclusions;}
 if(C.Admin||!opt.AIEnabled||date>DateTime.Now||!valid())return;
 var rows=ai.Book.Root.Ready.Where(f=>f.Policy==1&&f.Suggested!=null).Select(f=>new FileRow(f,opt){Identity=f.Suggested}).Where(r=>r.Allowed).ToList();
 var msg=rows.Count==0?"无符合条件的旧缓存或已核实副本":Vault.Batch(rows,"永久删除","",ai.Scan,w,valid);
 var result=msg+" · 工具运行中跳过 "+ai.Pending+" 项 · 扫描异常或跳过 "+ai.Scan.Issues.Count+" 项";
 if(w.Stop||!valid()){C.Log("AI 专清","自动任务中止",result);return;}
 C.Log("AI 专清","自动清理完成",result,ai.Scan.Issues.Count>0);C.Write(C.Data("ai-result"),C.Now+"   "+result);
 if(!valid())return;
 var now=DateTime.Now;var retry=now.AddHours(3);
 if(ai.Pending>0&&retry<date.AddDays(1)){SetNext(opt,date,retry);return;}
 while(date<=now)date=date.AddDays(Interval(opt));SetNext(opt,date,date);
 }
}
