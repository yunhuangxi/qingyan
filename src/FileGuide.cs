using System;
using System.IO;
using System.Linq;

// Local evidence only. Advice never grants permission to delete a file.
public sealed class FileGuide{
 public string Owner,Purpose,Advice,Impact,Evidence;
 public bool Preserve;
 public string Hint=>Advice+" · "+Impact;
 public string Summary=>(Owner=="Windows · WHESvc"?"Windows 健康状况和优化体验（WHESvc）":Owner)+"    /    "+Purpose+"    ·    "+Hint;
 public bool Match(string q)=>new[]{Owner,Purpose,Advice,Impact}.Any(s=>s.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);
 static string Segment(string path,string marker){
  int at=path.IndexOf(marker,StringComparison.OrdinalIgnoreCase);
  if(at<0)return "";
  return path.Substring(at+marker.Length).Split('\\')[0];
 }
 static readonly string[] drives={@"\steamapps\common\",@"\wegameapps\",@"\xboxgames\",@"\epic games\",@"\riot games\"};
 public static FileGuide Describe(Item f,string owner=null){
  string p=f.P,s=p.ToLowerInvariant(),n=f.Name.ToLowerInvariant(),ext=Files.Ext(p);
  string where="目录和文件名";
  FileGuide g(string app,string use,string advice,string effect,bool keep=true)=>new FileGuide{Owner=app,Purpose=use,Advice=advice,Impact=effect,Preserve=keep,Evidence=where};
  if(f.Cloud)return g("云端或链接","占位项","保留","删除可能同步到其他设备");
  if(p.LastIndexOf('\\')==2){
   if(n=="pagefile.sys")return g("Windows","虚拟内存分页","系统管理","禁用会降低内存上限，应用可能崩溃");
   if(n=="hiberfil.sys")return g("Windows","休眠与快速启动","系统管理","关闭休眠也会停用快速启动");
   if(n=="swapfile.sys")return g("Windows","应用内存交换","系统管理","移除会影响应用挂起与恢复");
   if(n=="memory.dmp")return g("Windows","内存转储","排错后可删","失去这次故障的诊断数据",false);
  }
  if(s.Contains(@"\recovery\customizations\")&&ext==".ppkg")return g("Windows 恢复","出厂预配包","建议保留","重置时可能无法恢复预装应用");
  if(s.Contains(@"\windows\temp\whesvc\")&&n.StartsWith("whesvc_")&&ext==".etl"){
   string what=n.Contains("slow_app_launch")?"应用启动慢":n.Contains("input_delay")?"输入延迟":n.Contains("long_delay")?"系统长延迟":"性能";
   where="Windows 临时目录与 WHESvc 跟踪文件名";
   return g("Windows · WHESvc",what+"跟踪","空闲可删","丢失这段诊断记录，系统可能再生成",false);}
  if((s.Contains(@"\windows\livekernelreports\")||s.Contains(@"\windows\minidump\")||s.EndsWith(@"\windows\memory.dmp"))&&ext==".dmp"){
   bool network=n.StartsWith("ndis-")||s.Contains(@"\ndis\");
   return g(network?"Windows · NDIS":"Windows",network?"网络驱动转储":"内核故障转储","排错后可删","仅失去此次故障的排查资料",false);}
  if(s.Contains(@"\windows\softwaredistribution\download\"))return g("Windows 更新","更新下载缓存","用存储设置清理","更新中删除可能导致安装失败或重新下载");
  if(s.Contains(@"\windows\installer\")||s.Contains(@"\programdata\package cache\"))return g("Windows 安装服务","程序修复与卸载缓存","建议保留","可能无法修复、升级或卸载软件");
  if(s.Contains(@"\windows\temp\"))return g("Windows 临时目录",ext==".etl"?"事件跟踪日志":"临时工作文件","空闲再删","来源进程未确认，使用中删除可能中断任务",false);
  int device=s.LastIndexOf(@".avd\",StringComparison.Ordinal);
  if(device>=0){
   string avd=p.Substring(0,device);avd=avd.Substring(avd.LastIndexOf('\\')+1);
   var app="安卓 · "+avd;where="虚拟设备目录 "+avd+".avd";
   if(s.Contains(@"\snapshots\"))return g(app,n=="ram.img"?"快速启动内存快照":"模拟器快照","可清整份快照","丢失暂停状态，下次冷启动。单删可能损坏快照");
   if(n.StartsWith("userdata"))return g(app,"虚拟手机数据盘","停用后整组删","会丢失应用、账号设置和本地存档");
   if(n.StartsWith("cache."))return g(app,"模拟器缓存盘","退出后可重建","下次启动可能变慢");
   return g(app,"虚拟设备组件","按环境处理","单删可能导致虚拟设备无法启动");
  }
  if(s.Contains(@"\system-images\")&&(ext==".img"||n.StartsWith("kernel-"))){
   string api=Segment(p,@"\system-images\"),abi=Path.GetFileName(Path.GetDirectoryName(p));
   bool test=s.Contains(@"\android-test\")||s.Contains(@"\work\");
   return g(test?"安卓测试 SDK":"Android SDK",api+" · "+abi,"按版本卸载","依赖该镜像的模拟器将无法启动，同名镜像可能分属不同环境");}
  if(n=="userdata-qemu.img.qcow2")return g("安卓模拟器","虚拟手机数据盘","建议保留","删除会丢失虚拟设备中的应用和数据");
  if(s.Contains(@"\英雄联盟\")||s.Contains(@"\league of legends\")){
   if(s.Contains(@"\tft\")&&s.Contains(@"\content\paks\"))return g("云顶之弈","游戏资源包","建议保留","可能无法加载游戏，需修复或重新下载");
   if(n.EndsWith(".wad.client")||ext==".wad")return g("英雄联盟",s.Contains(@"\maps\")?"地图资源":"客户端资源包","建议保留","可能缺少资源或需要修复客户端");}
  if(ext==".vsix"||n.Contains("visualstudio")&&n.Contains("copilot")){
   bool temporary=s.Contains(@"\temp\")||s.Contains(@"\downloads\");
   return g(n.Contains("copilot")?"GitHub Copilot":"Visual Studio 系列",ext==".vsix"?"扩展安装包":"扩展组件",temporary?"安装后可删":"建议保留",temporary?"再次安装需要重新下载":"可能影响扩展加载或修复",!temporary);}
  if(ext==".vhdx"&&s.Contains(@"\docker\"))return g("Docker Desktop","容器数据盘","建议保留","可能丢失镜像、容器和数据卷");
  if(n=="ext4.vhdx"&&(s.Contains(@"\wsl\")||s.Contains(@"\packages\")))return g("Windows · WSL","Linux 文件系统","先导出备份","删除会丢失该发行版的项目与配置");
  if(s.Contains(@"\.ollama\models\"))return g("Ollama","模型数据分块","按模型移除","分块可能由多个模型共用，删除会影响加载");
  if(s.Contains(@"\huggingface\hub\"))return g("Hugging Face","模型与数据集缓存","确认后清理","离线加载可能失败，联网时需重新下载");
  if(s.Contains(@"\android\sdk\")&&s.Contains(@"\platforms\"))return g("Android SDK","编译平台文件","按版本卸载","使用该版本的项目将无法编译");
  if(s.Contains(@"\node_modules\"))return g("Node.js 项目","项目依赖","按项目处理","单删可能导致构建失败，需重新安装依赖");
  if((s.Contains(@"\.venv\")||s.Contains(@"\venv\"))&&s.Contains(@"\site-packages\"))return g("Python 环境","项目依赖","按环境处理","单删可能导致导入模块失败");
  if(s.Contains(@"\.git\objects\"))return g("Git","版本库对象","建议保留","历史提交可能无法读取或恢复");
  if(s.Contains(@"\.codex\sessions\")||s.Contains(@"\.codex\archived_sessions\"))return g("Codex","对话与任务记录","有备份再删","本地历史与任务可能无法恢复");
  if(s.Contains(@"\.gemini\antigravity\brain\"))return g("Antigravity","项目会话和过程资料","有备份再删","可能丢失方案、记录和中间成果");
  if(s.Contains(@"\outputs\")&&s.Contains(@"\documents\codex\"))return g("Codex 项目","交付文件","先核实版本","可能丢失最终成品");
  if(s.Contains(@"\xwechat_files\")||s.Contains(@"\wechat files\"))return g("微信","聊天数据或附件","有备份再删","附件原件可能无法再次下载");
  if(s.Contains(@"\tencent files\"))return g("QQ","聊天数据或附件","有备份再删","可能丢失本地聊天记录或原件");
  foreach(string a in drives){var game=Segment(p,a);if(game!=""&&game!=f.Name)return g(game,"游戏安装目录文件","建议保留","可能导致游戏缺少资源，需重新下载");}
  if(string.IsNullOrWhiteSpace(owner)||owner=="当前目录直属文件"||owner=="归属待核对")owner="归属待确认";
  where=owner=="归属待确认"?"仅有文件类型线索":"按安装位置或目录推断";
  if(ext==".ppkg")return g(owner,"Windows 预配包","先核实来源","可能用于重置或部署应用");
  if(ext==".img"||ext==".iso")return g(owner,"磁盘镜像","核实后再删","可能是系统、安装介质或虚拟设备数据");
  if(ext==".ucas"||ext==".utoc"||ext==".pak"||ext==".wad")return g(owner,"应用资源包","建议保留","应用可能无法加载资源");
  if(ext==".exe"||ext==".dll"||ext==".sys"||ext==".drv"){
   if(f.Cat!=6)return g(owner,ext==".sys"||ext==".drv"?"系统或驱动组件":"程序或运行库","建议保留","相关程序或设备可能无法正常工作");}
  if(ext==".dmp"||ext==".mdmp"||ext==".etl"||ext==".log"||f.Cat==5)return g(owner,"日志或诊断数据","排错后可删","无法回查这段运行记录",false);
  if(f.Cat==13||ext==".qcow2")return g(owner,"虚拟磁盘","建议保留","可能丢失整台虚拟机或容器数据");
  if(f.Cat==14)return g(owner,"本地模型权重","停用后再删","模型将无法加载，可能需要重新下载");
  if(f.Cat==16)return g(owner,"备份或旧版本","核实后再删","丢失此还原点");
  if(f.Cat==6||ext==".msi"||ext==".apk")return g(owner,"软件安装包","安装后核实","可能需要重新下载安装或修复文件",false);
  if(f.Cat==10)return g(owner,"聊天缓存或附件","核实后再删","可能丢失聊天中的原图和文件");
  if(f.Cat==1)return g(owner,"临时工作文件","空闲再删","可能影响运行中的任务或安装",false);
  if(f.Cat>=2&&f.Cat<=4)return g(owner,Files.Types[f.Cat],"关闭后可清","再次使用可能变慢或需要重新下载",false);
  if(f.Cat==12||f.Cat==17||f.Cat==11)return g(owner,Files.Types[f.Cat],"系统管理",Files.Reasons[f.Cat]);
  if("|.mp4|.mov|.mkv|.avi|.flv|.mp3|.wav|.png|.jpg|.jpeg|.webp|".Contains("|"+ext+"|"))return g(owner,"影音或图片素材","有备份再删","可能是唯一的原始素材");
  if("|.zip|.7z|.rar|.tar|.gz|".Contains("|"+ext+"|"))return g(owner,"压缩归档","解压后核实","可能丢失备份或交付包");
  if("|.db|.db3|.sqlite|.sqlite3|.mdb|.pst|.ost|".Contains("|"+ext+"|"))return g(owner,"本地数据库","建议保留","可能丢失应用记录或邮件");
  if(f.Group!=0)return g(owner,"已核对重复内容","至少留一份","即使内容相同，原路径也可能被引用",false);
  return g(owner,ext==""?"用途待确认":C.Limit(ext.TrimStart('.').ToUpperInvariant(),13)+" 文件 · 待核实","先核实","用途未确认，可能丢失唯一副本或影响程序",false);
 }
}
