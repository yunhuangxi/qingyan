using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

public partial class Files{
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool DeviceIoControl(SafeFileHandle h,uint code,IntPtr input,uint inBytes,byte[] buffer,uint capacity,out uint size,IntPtr overlapped);
 // Only read a junction's own metadata. Enumerate the validated canonical local path separately.
 public static string ProjectJunction(string p){
  Guard(p,false);
  using(var h=CreateFile(Long(p),0,7,IntPtr.Zero,3,0x02200000u,IntPtr.Zero)){
   byte[] data=new byte[16384];
   if(h.IsInvalid||!DeviceIoControl(h,0x900A8,IntPtr.Zero,0,data,(uint)data.Length,out var len,IntPtr.Zero)
     ||len<16||BitConverter.ToUInt32(data,0)!=0xA0000003)return null;
   int offset=16+BitConverter.ToUInt16(data,8),n=BitConverter.ToUInt16(data,10);
   if(n<16||n%2!=0||offset+n>len)return null;
   var path=Encoding.Unicode.GetString(data,offset,n);
   if(!path.StartsWith(@"\??\")||!C.Local(path.Substring(4)))return null;
   var target=Normalize(path.Substring(4));
   if(target.Length<=3||new DriveInfo(target.Substring(0,3)).DriveType!=DriveType.Fixed||
     C.Core(target)||C.Under(target,C.Root)||C.Under(target,Path.GetDirectoryName(C.Bin)))return null;
   Guard(target);return target;
  }
 }
}

public partial class AI{
 public readonly Dictionary<string,Area> Environments=new Dictionary<string,Area>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,string> linkedProjects=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static readonly Regex sdkFolder=new Regex(@"^system-images\\android-[\w.-]+\\[\w.-]+\\(?:x86_64|x86|arm64-v8a|armeabi-v7a)$",RegexOptions.IgnoreCase);
 static bool ProjectScope(AIPlace a)=>a.Type=="work"||a.Type=="custom"&&a.App=="附加目录"||a.Type=="gemini";
 static bool AndroidPart(string path)=>path.IndexOf(@".avd\",StringComparison.OrdinalIgnoreCase)>=0||path.IndexOf(@"\system-images\",StringComparison.OrdinalIgnoreCase)>=0;
 // Workspaces moved off the system drive often leave work\<project> as a junction.
 void FindLinkedEnvironments(Options o,Work w){
  var extra=new List<string>();
  foreach(var issue in Scan.Issues.Where(x=>x.Kind=="跳过目录").ToArray()){
   w.Check();string path=issue.Path;
   if(!Locations.Any(a=>ProjectScope(a)&&C.Under(path,a.Root))||Files.Excluded(path,o))continue;
   if(!Regex.IsMatch(path,@"(?i)\\(?:work|scratch)\\[^\\]+$|\\(?:android[-_]?test|test[-_]?avd|avd)$"))continue;
   try{
    string resolved=Files.ProjectJunction(path);
    if(resolved==null||Files.Excluded(resolved,o))continue;
    string[] avds=new[]{Path.Combine(resolved,"avd"),Path.Combine(resolved,"test-avd")};
    if(Regex.IsMatch(Path.GetFileName(resolved),@"(?i)^(test[-_]?)?avd$"))avds=new[]{resolved};
    foreach(var folder in avds){
     if(!Directory.Exists(folder)||Files.Excluded(folder,o))continue;
     Files.Guard(folder);
     if(!Directory.EnumerateDirectories(folder,"*.avd").Any())continue;
     string project=Path.GetDirectoryName(folder);
     linkedProjects[folder]=path;
     extra.Add(folder);
     var sdk=Path.Combine(project,@"sdk\system-images");
     if(folder!=resolved&&Directory.Exists(sdk)&&!Files.Excluded(sdk,o)){Files.Guard(sdk);extra.Add(sdk);}
     issue.Name="已另行识别本地测试环境，仅检查模拟器与项目镜像";issue.Kind="项目联接";issue.More=project;
    }
   }catch(Exception e){issue.More="联接未展开 · "+C.Human(e);}
  }
  var paths=extra.Where(p=>!Scan.Roots.Any(x=>C.Under(p,x))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  if(paths.Count==0)return;
  var part=new Files(o,false);part.Scan(paths,w,true);
  var prior=Scan.Roots.ToArray();
  foreach(var f in part.Items)if(!prior.Any(p=>C.Under(f.P,p))){
   Scan.Items.Add(f);if(f.Cloud)Scan.Placeholders++;else Scan.Bytes+=f.S;
   if((f.Attr&2)!=0)Scan.Hidden++;if(f.S==0)Scan.Zero++;}
  Scan.Issues.AddRange(part.Issues);Scan.Linked+=part.Linked;Scan.Dirs+=part.Dirs;Scan.Roots.AddRange(part.Roots);
  Scan.Scope+="  ·  "+part.Scope;
 }
 static string ReadConfig(Item f,string key,Work w){
  if(f==null||f.Cloud||f.S>262144)return "";
  try{using(var stream=Files.Open(f,out _,false,true))using(var reader=new StreamReader(stream)){
   string line;while((line=reader.ReadLine())!=null){
    w.Check();int i=line.IndexOf('=');if(i>0&&C.Eq(line.Substring(0,i).Trim(),key))return line.Substring(i+1).Trim().Replace('/','\\').TrimEnd('\\');
   }
  }}catch(OperationCanceledException){throw;}catch{}
  return "";
 }
 static readonly HashSet<string> avdNames=new HashSet<string>(("config.ini hardware-qemu.ini emulator-user.ini emu-launch-params.txt " +
 "bootcompleted.ini initrd cache.img cache.img.qcow2 encryptionkey.img encryptionkey.img.qcow2 userdata.img userdata-qemu.img userdata-qemu.img.qcow2 " +
 "sdcard.img sdcard.img.qcow2 system.img.qcow2 vendor.img.qcow2 multiinstance.lock netsim.ini qemu-version.txt read-snapshot.txt version_num.cache " +
 "quickbootChoice.ini AVD.conf snapshot.lock").Split(' '),StringComparer.OrdinalIgnoreCase);
 static readonly HashSet<string> imageNames=new HashSet<string>(("system.img vendor.img ramdisk.img userdata.img encryptionkey.img kernel-ranchu kernel-ranchu-64 "+
 "kernel-qemu build.prop advancedFeatures.ini kernel_cmdline.txt NOTICE.txt source.properties VerifiedBootParams.textproto package.xml").Split(' '),StringComparer.OrdinalIgnoreCase);
 static bool DeviceContent(string rel,bool image){
  if(!rel.Contains("\\"))return (image?imageNames:avdNames).Contains(rel);
  if(image)return Regex.IsMatch(rel,@"(?i)^data\\(?:empty_data_disk|local\.prop|misc\\(?:emulator\\(?:config\\radioconfig\.xml|version\.txt)|GoldfishSkinConfig|modem_simulator\\iccprofile_for_[\w-]+\.xml|modem_simulator\\etc\\modem_simulator\\files\\[\w.-]+\.xml|pixel_[\w-]+\\(?:devicestate\\device_state_configuration|displayconfig\\display_layout_configuration|display_settings|extra_feature)\.xml))$");
  return Regex.IsMatch(rel,@"(?i)^(?:snapshots\\[^\\]+\\(?:ram\.img|ram\.bin|compatible\.pb|hardware\.ini|screenshot\.png|snapshot\.pb|textures\.bin|[a-z_]+\.qcow2)|hardware-qemu\.ini\.lock\\pid|tmpAdbCmds\\adbcommand[\da-f-]+|modem_simulator\\(?:modem_nvram\.json|iccprofile_for_[\w-]+\.xml|etc\\modem_simulator\\files\\[\w.-]+\.xml))$");
 }
 static bool CurrentSdk(string sdk){
  foreach(var path in new[]{Environment.GetEnvironmentVariable("ANDROID_HOME"),Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Android\Sdk")}){
   if(!string.IsNullOrWhiteSpace(path)&&C.Eq(path.TrimEnd('\\'),sdk))return true;}
  return Regex.IsMatch(sdk,@"(?i)^[a-z]:\\(?:android\\)?sdk$");
 }
 sealed class Device{
  public string Dir,Base,Label,Alias,Image;
  public List<Item> Data;
 }
 public static void PruneEmptyDeviceFolders(IEnumerable<FileRow> rows,Work w){
  var parents=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var row in rows){
   var dir=Path.GetDirectoryName(row.Path);
   while(dir!=null&&C.Under(dir,row.File.EnvironmentKey)&&
    (dir.EndsWith(".avd",StringComparison.OrdinalIgnoreCase)||AndroidPart(dir))){
    parents.Add(dir);dir=Path.GetDirectoryName(dir);
   }
  }
  var prefs=C.Opt;
  foreach(var p in parents.OrderByDescending(p=>p.Length)){
   if(w.Stop)return;
   try{
    Files.Guard(p);
    if(Directory.EnumerateFileSystemEntries(p).Any())continue;
    var plan=Files.PreviewRemoval(p,prefs,w);
    if(plan.FileCount==0&&plan.DirectoryCount==1)Files.DeleteReviewed(plan,prefs,w);
   }catch(Exception e){C.Log("保留环境目录",C.Human(e),p);}
  }
 }
 public static bool EmulatorOpen(){
  foreach(var p in Process.GetProcesses())using(p){
   string n=C.Safe(()=>p.ProcessName,"");
   if(C.Eq(n,"emulator")||n.StartsWith("qemu-system-",StringComparison.OrdinalIgnoreCase))return true;}
  return false;
 }
 static void UpdateDeviceInfo(Area a){
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var images=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var file in a.FilesGroup.Data){
   string path=file.P;int x=path.LastIndexOf(@".avd\",StringComparison.OrdinalIgnoreCase);
   if(x>0)names.Add(Path.GetFileName(path.Substring(0,x)));
   int i=path.IndexOf(@"\system-images\",StringComparison.OrdinalIgnoreCase);
   if(i>0)images.Add(string.Join(@"\",path.Substring(i+1).Split('\\').Take(4)));
  }
  a.Stale=a.Stamp<a.OldBefore;
  a.Description=names.Count+" 台设备"+(images.Count>0?" · "+images.Count+" 组项目镜像":"");
  a.Detail=(names.Count>0?string.Join("、",names.OrderBy(x=>x))+"。删除会丢失虚拟机应用、存档及快照。":"仅剩环境组件。")+
    (images.Count>0?"引用项目镜像的设备需重新配置。":"")+"保留源码、交付物和未识别文件。";
  if(a.Alias!=null)a.Detail+=" 项目联接 "+a.Alias;
 }
 void CollectEnvironments(Options opt,Work w){
  var devices=new List<Device>();
  var dataFolders=new Dictionary<string,List<Item>>(StringComparer.OrdinalIgnoreCase);
  var metadata=new Dictionary<string,Item>(StringComparer.OrdinalIgnoreCase);
  var images=new Dictionary<string,List<Item>>(StringComparer.OrdinalIgnoreCase);
  var contexts=Locations.Where(ProjectScope).OrderByDescending(x=>x.Root.Length).ToArray();
  var cutoff=DateTime.UtcNow.AddDays(-Days(opt)).ToFileTimeUtc();
  int ix=0;
  foreach(var f in Scan.Items){
   if((++ix&1023)==0){w.Check();w.Info="核对项目中的安卓模拟器和系统镜像";}
   int a=f.P.LastIndexOf(@".avd\",StringComparison.OrdinalIgnoreCase);
   if(a>0){
    var d=f.P.Substring(0,a+4);if(!dataFolders.TryGetValue(d,out var list))dataFolders[d]=list=new List<Item>();
    list.Add(f);continue;}
   int b=f.P.IndexOf(@"\system-images\",StringComparison.OrdinalIgnoreCase);
   if(b>=0){
    string[] parts=f.P.Substring(b+1).Split('\\');if(parts.Length<5)continue;
    string dir=f.P.Substring(0,b+1)+string.Join(@"\",parts.Take(4));
    if(!images.TryGetValue(dir,out var list))images[dir]=list=new List<Item>();list.Add(f);
   }else if(f.P.EndsWith(".ini",StringComparison.OrdinalIgnoreCase))metadata[f.P]=f;
  }
  if(dataFolders.Count==0)return;
  bool active=EmulatorOpen();
  foreach(var pair in dataFolders){
   w.Check();var dir=pair.Key;var group=pair.Value;
   if(!group.Any(f=>f.Name.StartsWith("userdata",StringComparison.OrdinalIgnoreCase)||C.Eq(f.Name,"hardware-qemu.ini")||C.Eq(f.Name,"ram.img")))continue;
   var config=group.FirstOrDefault(f=>C.Eq(f.P,Path.Combine(dir,"config.ini")));
   if(config==null||Files.Excluded(dir,opt)||C.Core(dir))continue;
   var parent=Path.GetDirectoryName(dir);var project=Regex.IsMatch(Path.GetFileName(parent),@"(?i)^(?:test[-_]?)?avd$")?Path.GetDirectoryName(parent):parent;
   if(string.IsNullOrEmpty(project)||project.Length<=3||C.Eq(Path.GetFileName(project),".android"))continue;
   var loc=contexts.FirstOrDefault(z=>C.Under(dir,z.Root));
   linkedProjects.TryGetValue(parent,out var alias);
   if(alias==null&&loc==null)continue;
   if(alias==null&&loc.Type=="gemini"&&!C.Under(dir,Path.Combine(loc.Root,"scratch")))continue;
   var evidence=alias??dir;
   if(Any((@"\"+evidence.ToLowerInvariant()+@"\"),@"\outputs\",@"\.git\",@"\backups\",@"\node_modules\",@"\vendor\",@"\sessions\",@"\memory\"))continue;
   if(alias==null&&loc.Type=="work"&&!Regex.IsMatch(dir,@"(?i)\\work\\|\\(?:test|tests|qa|[\w-]+[-_]test)\\")&&!C.Eq(project,loc.Root))continue;
   // A default Android SDK & its global device list are not project-specific.
   if(CurrentSdk(Path.Combine(project,"sdk"))||C.Eq(parent,Environment.GetEnvironmentVariable("ANDROID_AVD_HOME")))continue;
   string image=ReadConfig(config,"image.sysdir.1",w);
   if(string.IsNullOrWhiteSpace(image)&&ReadConfig(config,"abi.type",w)=="")continue;
   string name=Path.GetFileNameWithoutExtension(dir);
   string label=Regex.Replace(name,@"(?i)[_-]android\d+(?:[._-].*)?$","");
   var date=Regex.Match(evidence,@"(?:^|\\)(\d{4}-\d{2}-\d{2})(?=\\|$)",RegexOptions.RightToLeft);
   var title=Path.GetFileName(project);
   if(!C.Eq(name,label)&&label.Length>0)title=label+" · "+title;
   else if(C.Eq(title,"work")||C.Eq(title,"qa"))title=Path.GetFileName(Path.GetDirectoryName(project))+" · "+title;
   if(date.Success)title+=" · "+date.Groups[1].Value;
   var localSdk=Path.Combine(project,"sdk");
   bool localImage=sdkFolder.IsMatch(image)&&!image.Contains("..")&&
    (alias!=null||Regex.IsMatch(project,@"(?i)\\work\\|[-_]test(?:\\|$)|\\(?:test|qa)\\"));
   devices.Add(new Device{Dir=dir,Base=project,Label=title,Alias=alias,Data=group,
    Image=localImage?Path.Combine(localSdk,image):null});
  }
  foreach(var set in devices.GroupBy(d=>d.Base,StringComparer.OrdinalIgnoreCase)){
   w.Check();var first=set.First();var data=new List<Item>();
   var area=new Area{Path=set.Key,Kind="Android 模拟器",Name=first.Label,TopFiles=true,Version=true};
   area.FilesGroup.Level=1;area.FilesGroup.Name=area.Name;
   foreach(var d in set){
    data.AddRange(d.Data.Where(f=>DeviceContent(f.P.Substring(d.Dir.Length+1),false)));
    string ini=Path.ChangeExtension(d.Dir,".ini");
    if(metadata.TryGetValue(ini,out var settings)){
     var path=ReadConfig(settings,"path",w);
     if(C.Eq(path,d.Dir)||d.Alias!=null&&C.Eq(path,Path.Combine(d.Alias,Path.GetFileName(Path.GetDirectoryName(d.Dir)),Path.GetFileName(d.Dir))))data.Add(settings);}
   }
   foreach(var sdk in set.Select(x=>x.Image).Where(x=>x!=null).Distinct(StringComparer.OrdinalIgnoreCase)){
    if(!images.TryGetValue(sdk,out var parts))continue;
    var props=parts.FirstOrDefault(f=>C.Eq(f.P,Path.Combine(sdk,"source.properties")));
    if(!C.Eq(ReadConfig(props,"SystemImage.Abi",w),Path.GetFileName(sdk)))continue;
    data.AddRange(parts.Where(f=>DeviceContent(f.P.Substring(sdk.Length+1),true)));
   }
   if(data.Count==0)continue;
   if(active||data.Any(f=>f.Cloud||(f.Attr&0x4005)!=0||Files.Excluded(f.P,opt)||C.Core(f.P)||C.Under(f.P,C.Root)||C.Under(f.P,Path.GetDirectoryName(C.Bin)))){
    Scan.Issue(set.Key,active?"模拟器运行中，退出后再扫描":"环境包含排除项或受限文件，本轮保留","暂缓测试环境");continue;}
   try{foreach(var f in data){w.Check();using(Files.Open(f,out var id,false,true))f.EnvId=id;}}
   catch(OperationCanceledException){throw;}catch(Exception e){Scan.Issue(set.Key,C.Human(e),"测试环境占用或不可读");continue;}
   area.Stamp=data.Max(f=>f.Stamp);area.OldBefore=cutoff;area.Alias=first.Alias;
   foreach(var f in data){
    f.EnvironmentKey=set.Key;f.Policy=2;
    string type=f.P.IndexOf(@"\system-images\",StringComparison.OrdinalIgnoreCase)>=0?"项目系统镜像":f.P.IndexOf(@"\snapshots\",StringComparison.OrdinalIgnoreCase)>=0?"设备快照":"虚拟设备与数据";
    Book.Add(f,area.Name,type,"仅手动操作。删除会丢失环境数据，关联设备可能无法启动。","安卓测试环境");area.FilesGroup.Add(f);}
   Environments.Add(set.Key,area);
  }
 }
}
