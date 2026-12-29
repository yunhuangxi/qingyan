using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;
public class Item{
 public FileGuide Guide;public string EnvironmentKey,EnvId;
 public string P,Suggested,KeepPath,Tool,SourcePath;public ReviewGroup Category,Owner;public byte Policy;public long S,Stamp;public uint Attr;public byte Cat; public int Group;
 public string Time=>C.Safe(()=>DateTime.FromFileTimeUtc(Stamp).ToLocalTime().ToString("yyyy-MM-dd HH:mm"),"未知");
 public string Type=>Group!=0?"完全重复":Files.Types[Cat];
 public string Name=>P.Substring(P.LastIndexOf('\\')+1);
 public bool Cloud=>(Attr&0x4C1400)!=0;
}
public class FileRow:Row{
 public string Software=>File.Guide?.Owner;
 public string Purpose=>File.Guide?.Purpose;
 public string Verdict=>File.Guide?.Hint;
 public Item File; public string Identity;
 // Delay display strings and ownership lookups for off-page bulk selections.
 internal bool Compact;
 internal FileRow(Item f,string identity){
  File=f;Identity=identity;Path=f.P;Size=f.S;Kind=f.Policy>0?f.Category?.Name??f.Type:f.Type;
  Allowed=true;Chosen=true;Compact=true;
 }
 public FileRow(Item f,Options op){Populate(f,op);}
 internal FileRow(Item f,Options op,string manual){Populate(f,op,manual);}
 internal void Populate(Item f,Options op,string manual=null){
 Compact=false;
 File=f;string risk=manual??Files.Protect(f,op);Name=f.Name;Kind=f.Type;Value=C.Fmt(f.S);Size=f.S;Path=f.P;When=f.Time;Note=risk!=""?risk:Files.Reasons[f.Cat];
 if(f.Group>0)Note="第 "+f.Group+" 组 · "+(risk!=""?risk:"内容一致，保留一份");
 Allowed=risk=="";if(f.Policy>0)Kind=f.Category?.Name??Kind;
 if(f.Suggested!=null&&Allowed)Note="已核验 · "+(f.KeepPath!=null?"另有相同交付":"可再生成");
 More=(f.Owner==null?"":f.Owner.Name+" · "+f.Category.Name+"    "+f.Category.Why+"    ")+"修改于 "+When+"    "+((f.Attr&2)!=0?"隐藏文件    ":"")+((f.Attr&4)!=0?"系统属性    ":"")+Files.Explain(f);
}}
public partial class Files{
 public static readonly string[] Types={"普通文件","临时文件","浏览器缓存","应用缓存","开发缓存","日志与转储","旧安装包","疑似残留","长期未改","大文件","聊天缓存","回收站","系统更新","虚拟磁盘","模型文件","云端或链接","备份文件","系统缓存"};
 public static readonly string[] Reasons={"人工核对","应用关闭后可复核","可能需要重新加载","重新使用时会重建","可能需重新下载","保留排错资料","确认无须离线安装","请核对软件归属","时间仅供参考","核对个人用途","聊天附件谨慎处理","请用系统回收站","请用系统存储设置","请在宿主中管理","可能需要重新下载","按需文件或链接","可能用于恢复","系统管理"};
 public List<Item> Items=new List<Item>();public List<Row> Issues=new List<Row>();
 public List<string> Roots=new List<string>();
 public Dictionary<string,long> Folders=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
 public Dictionary<int,List<Item>> Dup=new Dictionary<int,List<Item>>();
 public Dictionary<int,string> Hashes=new Dictionary<int,string>();
 public long Bytes,Hidden,ReadBytes,Linked,Placeholders,Dirs,Compared,Hardlinks,Zero,Reclaim;public bool Done,DedupDone; public string Scope;
 Options op;System.Collections.Concurrent.ConcurrentDictionary<string,bool> knownDirs=new System.Collections.Concurrent.ConcurrentDictionary<string,bool>();HashSet<string> apps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 public Files(Options o,bool inventory=true){op=o;if(!inventory)return;foreach(var n in Programs.List(false))foreach(var t in n.Name.Split(' ','-', '(','.','_'))if(t.Length>2)apps.Add(t);}
 public static string Ext(string p){var i=p.LastIndexOf('.');return i>p.LastIndexOf('\\')?p.Substring(i).ToLowerInvariant():"";}
 static bool Any(string a,params string[] parts){foreach(string s in parts)if(a.Contains(s))return true;return false;}
 static bool Ends(string s,string group){var e=Ext(s);return e!=""&&group.Contains("|"+e+"|");}
 public static string Explain(Item f){
 string low=f.P.ToLowerInvariant();string origin="";
 foreach(var x in new[]{@"\appdata\local\",@"\appdata\roaming\",@"\program files\",@"\program files (x86)\",@"\programdata\"}){
 var i=low.IndexOf(x,StringComparison.Ordinal);if(i>=0){origin="目录线索 · "+f.P.Substring(i+x.Length).Split('\\')[0]+"    ";break;}}
 return origin+Types[f.Cat]+"  /  "+Reasons[f.Cat]+(f.Group!=0?"。已完整比对文件内容。":"。");
 }
 byte Classify(Item f,long old,long week){
 if(f.Cloud)return 15;string s=f.P.ToLowerInvariant();
 if(s.Contains(@"\$recycle.bin\"))return 11;
 if(Any(s,@"\softwaredistribution\download\",@"\$windows.~bt\"))return 12;
 if(Ends(s,"|.vhd|.vhdx|.vmdk|.vdi|.qcow2|"))return 13;
 if(Ends(s,"|.gguf|.safetensors|.onnx|.pt|.ckpt|")||s.Contains(@"\.ollama\models\"))return 14;
 if(Any(s,@"\temp\",@"\tmp\" )||s.EndsWith(".tmp"))return 1;
 if(Any(s,@"\pip\cache\",@"\npm-cache\",@"\.gradle\caches\",@"\.nuget\packages\",@"\__pycache__\",@"\yarn\cache\",@"\node_modules\.cache\",@"\.m2\repository\",@"\uv\cache\",@"\.cargo\registry\cache\",@"\go-build\"))return 4;
 bool cache=Any(s,@"\cache\",@"\gpucache\",@"\code cache\",@"\caches\",@"\cache_data\",@"\dawncache\",@"\cache2\",@"\shadercache\",@"\htmlcache\",@"\webcache\");
 if(cache&&Any(s,@"\weixin\",@"\wechat\",@"\tencent\",@"\qq\",@"\xwechat_files\"))return 10;
 if(cache&&Any(s,@"\edge\",@"\chrome\",@"\firefox\",@"\brave-browser\",@"\opera software\","chromium"))return 2;
 if(cache)return 3;
 if(Any(s,@"\microsoft\windows\explorer\thumbcache_",@"\inetcache\",@"\d3dscache\"))return 17;
 if(Ends(s,"|.log|.dmp|.mdmp|.etl|.wer|")||s.Contains(@"\crashdumps\"))return 5;
 if(f.Stamp<week&&(Ends(s,"|.msi|.msix|.appx|.msixbundle|.cab|.iso|.apk|")||(s.EndsWith(".exe")&&Any(f.Name.ToLowerInvariant(),"install","setup","安装","installer","update"))))return 6;
 if(Ends(s,"|.bak|.old|.bkp|.backup|"))return 16;
 if(f.Stamp<old){
 foreach(string x in new[]{@"\appdata\local\",@"\appdata\roaming\",@"\programdata\"}){
 int i=s.IndexOf(x,StringComparison.Ordinal);if(i<0)continue;string seg=s.Substring(i+x.Length).Split('\\')[0];
 if(!knownDirs.TryGetValue(seg,out bool absent))knownDirs[seg]=absent=seg.Length>2&&!Any(seg,"microsoft","windows","packages","google","nvidia","intel","apple","tencent","adobe","programs","connecteddevicesplatform","system","office","mozilla","amd")&&!apps.Contains(seg)&&!apps.Any(a=>a.Length>=4&&(seg.IndexOf(a,StringComparison.OrdinalIgnoreCase)>=0||a.IndexOf(seg,StringComparison.OrdinalIgnoreCase)>=0));if(absent)return 7;
 }
 return 8;}return f.S>=Math.Max(1L,op.MB)*1048576? (byte)9:(byte)0;}
 static readonly string[] blocked={Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),AppDomain.CurrentDomain.BaseDirectory};
 public static bool Excluded(string path,Options op,bool directory=false){
 if(string.IsNullOrEmpty(op.Exclusions))return false;
 foreach(var item in op.Exclusions.Split('|','\n',';')){
 var p=item.Trim();if(p.Length>0&&(C.Under(path,p)||directory&&C.Under(p,path)))return true;}
 return false;}
 public static string Protect(Item f,Options op){
 string s=f.P.ToLowerInvariant();if(!C.Local(f.P)||C.Safe(()=>new DriveInfo(f.P.Substring(0,3)).DriveType==DriveType.Network,true))return "非本地路径";
 if(f.Cloud||(f.Attr&(1|4|0x4000))!=0)return "链接、只读或受保护";
 if(f.Policy==3)return "仅统计 · 保留";
 if(f.Policy==1||f.Policy==2){if(C.Core(f.P)||C.Under(f.P,C.Root)||C.Under(f.P,Path.GetDirectoryName(C.Bin))||Excluded(f.P,op))return "保护目录";return "";}
 if(blocked.Any(b=>C.Under(f.P,b))||C.Under(f.P,C.Root)||C.Core(f.P))return "受保护目录";
 if(Excluded(f.P,op))return "用户保护目录";
 if(Any(s,@"\windows\",@"\windows.old\",@"\$recycle.bin\",@"\system volume information\",@"\recovery\",@"\boot\",@"\efi\",@"\program files\",@"\program files (x86)\",@"\programdata\",@"\windowsapps\",@"\wps office\office",@"\appdata\local\packages\",@"\appdata\local\programs\",@"\appdata\roaming\microsoft\windows\",@"\appdata\local\microsoft\windows\",@"\windows defender\",@"\.git\",@"\.ssh\",@"\.aws\",@"\.gnupg\",@"\.codex\",@"\.claude\",@"\saved games\",@"\userdata\",@"\gamesaves\",@"\onedrive\",@"\onedrive - ",@"\dropbox\",@"\icloud",@"\synologydrive\",@"\百度网盘",@"\.qingyan\",@"\xwechat_files\",@"\wechat files\",@"\tencent files\",@"\msgattach\",@"\steamapps\"))return "系统、同步或用户数据";
 if(Ends(s,"|.sys|.drv|.dll|.ocx|.efi|.lnk|.url|.key|.pem|.pfx|.cer|.db|.db3|.sqlite|.sqlite3|.mdb|.mdf|.pst|.ost|.kdbx|.sav|.vhd|.vhdx|.vmdk|.vdi|.wallet|.dat|.reg|")||Any(s,@"\cookies",@"\login data",@"\local state",@"\bookmarks",@"\history",@"\web data",@"\ntuser.",@"\id_rsa",@"\.env"))return "重要数据";
 if(s.EndsWith(".exe")&&f.Cat!=6)return "应用程序";
 if(f.Cat==10||f.Cat==12||f.Cat==13||f.Cat==15||f.Cat==17)return "应用或系统管理";
 if(f.Cat==1&&DateTime.UtcNow.ToFileTimeUtc()-f.Stamp<TimeSpan.FromDays(1).Ticks)return "近 24 小时临时文件";
 return "";
 }
 public static bool Personal(Item f){return Ends(f.P,"|.doc|.docx|.xls|.xlsx|.pdf|.zip|.7z|.rar|.ppt|.pptx|.jpg|.jpeg|.bmp|.gif|.webp|.heic|.png|.mp3|.wav|.mp4|.mov|.mkv|.m4a|.txt|.md|.py|.cpp|.cs|.java|.kt|.go|.ts|.rs|.js|.ps1|.cmd|.psd|.sql|.xml|.ini|.json|.html|.yaml|.yml|.pyw|.css|.h|.vue|.asp|.php|.sln|.tex|.dng|.raw|")||Any(f.P.ToLowerInvariant(),@"\documents\",@"\desktop\",@"\pictures\",@"\videos\",@"\music\",@"\source\",@"\repos\",@"\projects\",@"\node_modules\",@"\src\",@"\games\");}
 public static List<FileRow> IdleCandidates(Options o,Work w){
 var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Temp");
 Guard(root);var selected=new List<FileRow>();
 foreach(var info in new DirectoryInfo(root).EnumerateFiles("*.tmp",SearchOption.TopDirectoryOnly)){
 w.Check();
 try{
 if(!info.Extension.Equals(".tmp",StringComparison.OrdinalIgnoreCase)||info.Length>=50L*1048576||info.Length==0)continue;
 var f=new Item{P=info.FullName,S=info.Length,Stamp=info.LastWriteTimeUtc.ToFileTimeUtc(),Attr=(uint)info.Attributes,Cat=1};
 if(!Low(f,o))continue;using(Open(f,out var id,false,true))selected.Add(new FileRow(f,o){Identity=id});
 if(selected.Count==10)break;
 }catch(IOException){}catch(UnauthorizedAccessException){}catch(Win32Exception){}
 }
 return selected;}
 public static bool Low(Item f,Options o){if(f.Group>0||f.Stamp>DateTime.UtcNow.AddDays(-7).ToFileTimeUtc())return false;
 if(Protect(f,o)!=""||Personal(f)||Ends(f.P,"|.doc|.docx|.xls|.xlsx|.pdf|.zip|.ppt|.pptx|.jpg|.jpeg|.png|.mp3|.mp4|.txt|.py|.cs|.java|.ts|.cpp|.ps1|.psd|.sql|.xml|.ini|.json|"))return false;
 string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 return f.Cat==1&&C.Under(f.P,Path.Combine(local,"Temp"))&&f.P.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)||f.Cat==2&&C.Under(f.P,local)&&f.P.ToLowerInvariant().Contains(@"\cache\cache_data\");}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 unsafe struct Find{public uint attr,cl,ch,al,ah,wl,wh,hi,lo,res,res2;fixed char entry[260];fixed char alt[14];
 public string name {get{fixed(char* p=entry){int n=0;while(n<260&&p[n]!=0)n++;return new string(p,0,n);}}}}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr FindFirstFileEx(string name,int info,out Find data,int search,IntPtr filter,int flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool FindNextFile(IntPtr h,out Find data);
 [DllImport("kernel32.dll")]static extern bool FindClose(IntPtr h);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]public static extern uint GetFileAttributes(string p);
 public static string Long(string p)=>p.StartsWith(@"\\")?@"\\?\UNC\"+p.Substring(2):@"\\?\"+p;
 public static string Normalize(string p){
 if(string.IsNullOrWhiteSpace(p)||p.StartsWith(@"\\")||!C.Local(p))throw new Exception("请选择本机盘符下的目录");
 var s=Path.GetFullPath(p);if(s.Length>3)s=s.TrimEnd('\\');return s;}
 public static void Guard(string path,bool leaf=true){
 if(!C.Local(path)||path.Contains(@"\..\")||path.Contains(@"\.\")||path.IndexOfAny(new[]{'*','?','/','"','\0'})>=0)throw new Exception("路径无效");
 int start=3;
 while(start<path.Length){int end=path.IndexOf('\\',start);if(end<0){if(!leaf)break;end=path.Length;}
 string part=path.Substring(0,end);if(part.EndsWith(" ")||part.EndsWith("."))throw new Exception("路径含特殊结尾");
 var a=GetFileAttributes(Long(part));if(a==uint.MaxValue)throw new Win32Exception(Marshal.GetLastWin32Error());
 if((a&0x4C1400)!=0)throw new Exception("跳过重解析点、链接或脱机文件");start=end+1;}
 }
 public void Issue(string p,string why,string kind="无法枚举"){lock(Issues)Issues.Add(new Row(why,kind,"未完成","未计入可清理空间",p));}
 public void Scan(IEnumerable<string> roots,Work w,bool ai=false){
 var paths=roots.Where(p=>!string.IsNullOrWhiteSpace(p)).Select(p=>Normalize(p.Trim())).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x.Length).ToList();var chosen=new List<string>();
 if(paths.Count==0)throw new Exception("请选择扫描范围");
 Scope=string.Join("  ·  ",paths);
 foreach(string p in paths){w.Check();
 try{Guard(p);uint attr=GetFileAttributes(Long(p));if(attr==uint.MaxValue)throw new Win32Exception(Marshal.GetLastWin32Error());
 if((attr&16)==0){Issue(p,"所选路径不是文件夹");continue;}
 if(!chosen.Any(x=>C.Under(p,x)))chosen.Add(p);}
 catch(Exception ex){Issue(p,ex.Message);}
 }
 long old=DateTime.UtcNow.AddDays(-Math.Max(1,op.Days)).ToFileTimeUtc(),week=DateTime.UtcNow.AddDays(-30).ToFileTimeUtc();
 Roots=chosen;foreach(string r in chosen){
 var todo=new System.Collections.Concurrent.ConcurrentStack<string>();todo.Push(r);
 void visit(string dir){w.Check();
 if(Interlocked.Increment(ref Dirs)%100==1)lock(Items)w.Info=$"枚举 {Items.Count:N0} 个文件    {C.Fmt(Bytes)}    {C.Limit(dir,62)}";
 if(C.Under(dir,C.Root)){Issue(dir,"保护恢复区与本地记录","清晏数据");return;}
 var current=GetFileAttributes(Long(dir));if(current==uint.MaxValue){Issue(dir,new Win32Exception(Marshal.GetLastWin32Error()).Message);return;}if((current&0x4C1400)!=0){Issue(dir,"目录在扫描中变成链接或脱机目录","跳过目录");return;}
 string pre=dir.TrimEnd('\\')+@"\";Find d;IntPtr h=FindFirstFileEx(Long(pre+"*"),1,out d,0,IntPtr.Zero,0);
 if(h==new IntPtr(-1)){int e=Marshal.GetLastWin32Error();if(e!=2)Issue(dir,new Win32Exception(e).Message);return;}
 var local=new List<Item>();try{do{
 string name=d.name;if(name=="."||name=="..")continue;var p=pre+name;
 if((d.attr&16)!=0){if((d.attr&0x4C1400)!=0){Issue(p,"目录链接或脱机目录，未跟随","跳过目录");Interlocked.Increment(ref Linked);}else todo.Push(p);continue;}
 if((local.Count&511)==0)w.Check();
 var f=new Item{P=p,S=((long)d.hi<<32)|d.lo,Stamp=((long)d.wh<<32)|d.wl,Attr=d.attr};if(!ai)f.Cat=Classify(f,old,week);local.Add(f);
 }while(FindNextFile(h,out d));int last=Marshal.GetLastWin32Error();if(last!=18)Issue(dir,new Win32Exception(last).Message);
 }finally{FindClose(h);}
 if(local.Count==0)return;
 lock(Items){Items.AddRange(local);foreach(var f in local){string p=f.P;
 if((f.Attr&2)!=0)Hidden++;if(f.Cloud)Placeholders++;else Bytes+=f.S;if(f.S==0)Zero++;
 if(ai)continue;int k=p.IndexOf('\\',r.TrimEnd('\\').Length+1);string sub=k<0?r:p.Substring(0,k);
 if(!f.Cloud){long sz;Folders.TryGetValue(sub,out sz);Folders[sub]=sz+f.S;}
 }}}
 var policy=new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=Math.Min(4,Math.Max(1,Environment.ProcessorCount/2))};
 var dirs=new string[512];
 while(!todo.IsEmpty){
 w.Check();int total=todo.TryPopRange(dirs);if(total==1){visit(dirs[0]);continue;}
 try{System.Threading.Tasks.Parallel.For(0,total,policy,i=>visit(dirs[i]));}
 catch(AggregateException e){w.Check();throw e.Flatten().InnerExceptions[0];}
 }}
 w.Info="按逻辑大小排序";Items.Sort((x,y)=>y.S.CompareTo(x.S));Done=true;
 }
 [StructLayout(LayoutKind.Sequential)]public struct FileInfoN{public uint a,c1,c2,b1,b2,w1,w2,vol,hi,lo,nlink,idxh,idxl;public string ID=>vol+"-"+idxh+"-"+idxl+"-"+c1+"-"+c2;}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string f,uint access,uint share,IntPtr sec,uint disposition,uint flags,IntPtr template);
 [DllImport("kernel32.dll",SetLastError=true)]public static extern bool GetFileInformationByHandle(SafeFileHandle h,out FileInfoN inf);
 public static FileStream Open(Item f,out string id,bool change=false,bool single=false)=>OpenChecked(f,out id,change,single,false);
 // Walk has checked the entire parent chain. Still verify the leaf, final path and metadata by handle.
 internal static FileStream ScanRead(Item f,out string id)=>OpenChecked(f,out id,false,false,true);
 static FileStream OpenChecked(Item f,out string id,bool change,bool single,bool checkedParent){
 if(change||!single&&!checkedParent)Guard(f.P);else if(!C.Local(f.P))throw new IOException("仅可处理本机文件");var h=CreateFile(Long(f.P),0x80000000u|(change?0x10000u:0),1,IntPtr.Zero,3,0x08200000,IntPtr.Zero);
 if(h.IsInvalid){int e=Marshal.GetLastWin32Error();h.Dispose();throw new Win32Exception(e);}
 var resolved=new StringBuilder(f.P.Length+20);uint len=GetFinalPathNameByHandle(h,resolved,(uint)resolved.Capacity,0);
 if(len==0||len>=resolved.Capacity||!C.Eq(resolved.ToString(),Long(f.P))){h.Dispose();throw new IOException("路径变化或目标不可核实");}
 FileInfoN data;if(!GetFileInformationByHandle(h,out data)||((data.a&0x4C1410)!=0)||((long)data.hi<<32|data.lo)!=f.S||((long)data.w2<<32|data.w1)!=f.Stamp){
 h.Dispose();throw new IOException("文件属性已改变或不可读取，请重新扫描");}
 if((single||change)&&data.nlink!=1){h.Dispose();throw new IOException("硬链接，共享实体未处理");}
 id=data.ID;return new FileStream(h,FileAccess.Read,131072,false);}
 public static string Digest(Stream fs,Work w){using(var sha=SHA256.Create()){
 byte[] buf=new byte[131072];int n;while((n=fs.Read(buf,0,buf.Length))>0){w.Check();sha.TransformBlock(buf,0,n,null,0);}
 sha.TransformFinalBlock(buf,0,0);return BitConverter.ToString(sha.Hash).Replace("-","");}}
 static bool Same(Item a,Item b,Work w){
 string x,y;using(var f=Open(a,out x,false,true))using(var g=Open(b,out y,false,true)){
 if(x==y)return false;var p=new byte[65536];var q=new byte[65536];int n;while((n=f.Read(p,0,p.Length))>0){w.Check();if(g.Read(q,0,q.Length)!=n)return false;for(int i=0;i<n;i++)if(p[i]!=q[i])return false;}return g.ReadByte()<0;}}
 public void Duplicates(Work w){
 if(DedupDone)return;
 try{FindDuplicates(w);}
 finally{if(!DedupDone){
 foreach(var f in Items)f.Group=0;
 Dup.Clear();Hashes.Clear();Reclaim=Compared=ReadBytes=Hardlinks=0;
 Issues.RemoveAll(x=>x.Kind=="查重跳过");}}}
 void FindDuplicates(Work w){
 if(!Done)throw new Exception("请先完成文件枚举");if(DedupDone)return;
 Dup.Clear();Hashes.Clear();Reclaim=Compared=ReadBytes=Hardlinks=0;foreach(var f in Items)f.Group=0;Issues.RemoveAll(x=>x.Kind=="查重跳过");
 int seq=0;
 for(int i=0;i<Items.Count;){w.Check();int j=i+1;while(j<Items.Count&&Items[j].S==Items[i].S)j++;
 if(j-i>1&&Items[i].S!=0){
 var first=new Dictionary<string,Item>();for(int n=i;n<j;n++){w.Check();var f=Items[n];if(f.Cloud)continue;
 if(n%50==0||f.S>10485760)w.Info=$"内容核验 {n+1:N0} / {Items.Count:N0}    已读 {C.Fmt(ReadBytes)}    {seq} 组";
 try{string id,hash;using(var fs=Open(f,out id,false,true)){hash=Digest(fs,w);ReadBytes+=f.S;Compared++;}
 Item a;if(first.TryGetValue(hash,out a)){if(!Same(a,f,w)){Issue(f.P,"二次比对不一致","查重跳过");continue;}
 if(a.Group==0){a.Group=++seq;Dup[seq]=new List<Item>{a};Hashes[seq]=hash;}f.Group=a.Group;Dup[a.Group].Add(f);Reclaim+=f.S;}
 else first[hash]=f;
 }catch(OperationCanceledException){throw;}catch(Exception e){if(e.Message.StartsWith("硬链接"))Hardlinks++;Issue(f.P,e.Message,"查重跳过");}
 }}i=j;
 }DedupDone=true;
 }
}
