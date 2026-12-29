using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
public sealed class ReviewRow:Row{
 public ReviewGroup Branch;public bool Updating;
}
public sealed class ReviewGroup{
 public ReviewGroup Source;
 public HashSet<string> Targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);public string Name,Why;public long Bytes;public int Level;public ReviewGroup Parent;
 public Dictionary<string,ReviewGroup> Children=new Dictionary<string,ReviewGroup>(StringComparer.OrdinalIgnoreCase);
 public List<Item> Data=new List<Item>(),Ready=new List<Item>();
 public ReviewGroup Child(string label,string why){if(!Children.TryGetValue(label,out var g))Children[label]=g=new ReviewGroup{Name=label,Level=Level+1,Why=why,Parent=this};return g;}
 public void Add(Item f){Data.Add(f);if(!f.Cloud)Bytes+=f.S;if(f.Suggested!=null)Ready.Add(f);}
}
public sealed class ReviewBook{
 public ReviewGroup Root=new ReviewGroup{Name="按应用汇总"};
 public long SuggestedBytes;
 public void Add(Item f,string owner,string cat,string explanation,string family=null){
 var parent=Root;
 if(!string.IsNullOrEmpty(family)){parent=Root.Child(family,"按客户端、交付目录和各工作项目汇总");parent.Add(f);}
 var a=parent.Child(owner,"按安装位置或专属目录归类。可展开查看具体类别。");var b=a.Child(cat,explanation);
 f.Category=b;f.Owner=a;Root.Add(f);a.Add(f);b.Add(f);
 if(f.Suggested!=null)SuggestedBytes+=f.S;}
 public void Suggest(Item f,Files scan){
 try{using(Files.Open(f,out string id,false,true))f.Suggested=id;}
 catch(Exception e){scan.Issue(f.P,e.Message,"预选跳过");}}
 static readonly Dictionary<string,string> labels=new Dictionary<string,string>{
 {@"\google\chrome\","Google Chrome"},{@"\microsoft\edge\","Microsoft Edge"},{@"\bravesoftware\","Brave"},{@"\mozilla\firefox\","Firefox"},{@"\opera software\","Opera"},
 {@"\google\chrome beta\","Chrome Beta"},{@"\microsoft\teams\","Microsoft Teams"},{@"\microsoft\onedrive\","OneDrive"},
 {@"\tencent\wechat\","微信"},{@"\wechat files\","微信"},{@"\tencent\weixin\","微信"},{@"\xwechat_files\","微信"},{@"\tencent\qq\","QQ"},{@"\tencent\qqnt\","QQ"},
 {@"\kingsoft\wps","WPS Office"},{@"\wps office\","WPS Office"},{@"\appdata\roaming\code\","Visual Studio Code"},
 {@"\.codex\","Codex"},{@"\documents\codex\","Codex"},{@"\appdata\roaming\codex\","Codex"},{@"\appdata\local\codex\","Codex"},{@"\openai.codex_","Codex"},{@"\antigravity\","Antigravity"},{@"\.antigravity\","Antigravity"},
 {@"\cursor\","Cursor"},{@"\.cursor\","Cursor"},{@"\claude\","Claude"},{@"\.claude\","Claude"},{@"\windsurf\","Windsurf"},{@"\steam\","Steam"},{@"\discord\","Discord"},
 {@"\pip\cache\","Python · pip"},{@"\npm-cache\","Node.js · npm"},{@"\.gradle\","Gradle"},{@"\.m2\","Maven"},{@"\.nuget\","NuGet"},{@"\uv\cache\","Python · uv"}};
 static readonly string[] anchors={@"\appdata\local\programs\",@"\appdata\local\",@"\appdata\roaming\",@"\programdata\",@"\program files (x86)\",@"\program files\"};
 readonly Dictionary<string,string> cached=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,string> installs=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 internal string[] SearchRoots(Func<string,bool> match){
  return labels.Where(pair=>match(pair.Value)).Select(pair=>pair.Key)
   .Concat(installs.Where(pair=>match(pair.Value)).Select(pair=>pair.Key+@"\")).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 }
 public string ResolveOwner(Item f)=>Owner(f);
 string Owner(Item f){
 string dir=f.P.Substring(0,f.P.LastIndexOf('\\'));if(cached.TryGetValue(dir,out string owner))return owner;
 string low=f.P.ToLowerInvariant();
 foreach(var kv in labels)if(low.Contains(kv.Key)){owner=kv.Value;break;}
 if(owner==null){for(string part=dir;part.Length>3;){if(installs.TryGetValue(part,out owner))break;int i=part.LastIndexOf('\\');if(i<=2)break;part=part.Substring(0,i);}}
 if(owner==null&&C.Core(f.P))owner="Windows 系统";
 if(owner==null)foreach(var marker in anchors){int i=low.IndexOf(marker,StringComparison.Ordinal);if(i<0)continue;
 string child=f.P.Substring(i+marker.Length).Split('\\')[0];if(child.Length>0&&child.Length<60&&!child.Contains(".tmp")&&child!=f.Name&&!new[]{"temp","tmp","cache","packages","microsoft","programs","common files"}.Contains(child.ToLowerInvariant())&&!Guid.TryParse(child,out _))owner=child;break;}
 if(owner!=null){if(cached.Count<50000)cached[dir]=owner;return owner;}
 if(f.Cat==1)return "公共临时目录";if(f.Cat==6)return "下载与安装包";if(f.Cat==4)return "开发工具缓存";return "归属待核对";}
 public static ReviewBook Build(Files s,Options o,Work w){
 var book=new ReviewBook();foreach(var a in Programs.List(false))if(C.Local(a.Path)&&a.Path.Length>4)book.installs[a.Path.TrimEnd('\\')]=a.Name;
 int i=0;bool byFolder=s.Roots.Count>0&&s.Roots.All(p=>p.Length>3);string[] prefixes=s.Roots.Select(p=>p.TrimEnd('\\')+@"\").ToArray();foreach(var f in s.Items){if(++i%1000==0){w.Check();w.Info="按应用归类  "+i.ToString("N0")+" / "+s.Items.Count.ToString("N0");}
 string owner=null,target=null;
 if(byFolder){foreach(var root in prefixes)if(f.P.StartsWith(root,StringComparison.OrdinalIgnoreCase)){
 int j=f.P.IndexOf('\\',root.Length);
 if(j>0){target=f.P.Substring(0,j);owner=f.P.Substring(root.Length,j-root.Length);}
 else owner="当前目录直属文件";
 if(prefixes.Length>1)owner+="  ·  "+root.TrimEnd('\\');break;}}
 if(f.S>=Math.Max(1L,o.MB)*1048576L)f.Guide=FileGuide.Describe(f,book.Owner(f));
 if(!byFolder&&(f.Cloud||f.Cat==0||f.Cat==8||f.Cat==9||f.Cat==11||f.Cat==13||f.Cat==14||f.Cat==15))continue;
 if(LowRisk(f,o))book.Suggest(f,s);
 book.Add(f,owner??book.Owner(f),Files.Types[f.Cat],Files.Reasons[f.Cat]);
 if(target!=null)f.Owner.Targets.Add(target);
 else if(!byFolder){
 foreach(var marker in anchors){
 int start=f.P.IndexOf(marker,StringComparison.OrdinalIgnoreCase);if(start<0)continue;start+=marker.Length;
 int stop=f.P.IndexOf('\\',start);if(stop<=start)break;
 string child=f.P.Substring(start,stop-start);
 if(C.Eq(f.Owner.Name,child)&&!new[]{"temp","cache","packages","microsoft","programs","common files","windows","shared","users","public"}.Contains(child.ToLowerInvariant()))f.Owner.Targets.Add(f.P.Substring(0,stop));break;}}
 }
 book.cached.Clear();return book;}
 static bool LowRisk(Item f,Options opt){
 if(f.S<=0||f.Stamp<=0||f.Stamp>DateTime.UtcNow.AddDays(-7).ToFileTimeUtc()||f.Cat>4||Files.Personal(f))return false;
 if(Files.Protect(f,opt)!="")return false;
 string p=f.P.ToLowerInvariant();string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 if(!C.Under(f.P,local)&&!C.Under(f.P,Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)))return false;
 if(p.Contains(@"\codex\")||p.Contains(@"\antigravity\")||p.Contains(@"\claude\")||p.Contains(@"\cursor\")||p.Contains(@"\windsurf\"))return false;
 return (f.Cat==1&&C.Under(f.P,Path.Combine(local,"Temp"))&&p.EndsWith(".tmp")&&f.S<104857600)
 ||(f.Cat==2&&p.Contains(@"\cache\cache_data\")&&AI.CacheBlob(f.Name))||((f.Cat==2||f.Cat==3)&&p.Contains(@"\gpucache\")&&AI.CacheBlob(f.Name));}
}
