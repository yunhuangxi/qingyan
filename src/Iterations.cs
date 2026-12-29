using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
public partial class AI{
 public readonly Dictionary<string,Area> Iterations=new Dictionary<string,Area>(StringComparer.OrdinalIgnoreCase);
 static readonly Regex versionTag=new Regex(@"(?:(?:^|[\s_.()（）\-])(?:v(?:er(?:sion)?)?|rev|iter|build|demo|alpha|beta|rc|draft|prototype|playtest|test)[\s_.\-]*|(?:测试版?|迭代版?|试玩版?|第|版本|第[一二三四五六七八九十]+版|备份|副本|草稿)[\s_.\-]*)(?<ver>\d{1,10}(?:[._-]\d{1,10}){0,4})(?!\d)|(?:^|[ _\-])(?<ver>\d{1,6}(?:\.\d{1,6}){1,4})(?!\d)|[（(](?<ver>\d{1,6})[)）]|(?<ver>\d{1,5})(?:版|稿|次迭代)",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly Regex testTag=new Regex(@"(^|[ ._\-])(qa|tests?|testing|testresults|test-results|playtests?|smoke|screenshots?|snapshots?|previews?|validation|demo|prototype|beta|alpha|debug|trial|drafts?|fixtures|temp|tmp|extract)([ ._\-\d]|$)|测试|预览|试玩|迭代|草稿|临时版|副本|旧版|样机",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly Regex buildTag=new Regex(@"^(?:builds?|releases?|dist|out|exports?|artifacts|packag(?:ing|ed)|windowsnoeditor|win64|windowsbuild|构建|打包|发布包)(?:[ _\-].*)?$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly Regex customBuild=new Regex(@"(?:^|[_. -])(?:package[_. -]?check|build|release|test[_. -]?build|package[_. -]?reviewed|validation|checks?|unpacked|package)(?:[_. -](?:\d+|v\d+|validation|debug|x64|win64|android))?$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly Regex nonArtifact=new Regex(@"(?:^|[\\ _.-])(?:backup|backups|toolchain|tools|deps|sdk|ndk|gradle|cache|vendor|dependencies|source|runtime-source|storage|user-data|saves|备份|存档|原始素材|源码)(?:\\|[_. -]|$)",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly Regex shipped=new Regex(@"最终|正式版|交付|定稿|(?:^|[ ._\-])(final|production|stable|gold)(?:$|[ ._\-])",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly string[] skipParts={@"\src\",@"\source\",@"\scripts\",@"\assets\scripts\",@"\node_modules\",@"\.venv\",@"\venv\",@"\tools\",@"\vendor\",@"\site-packages\",@"\packages\",@"\runtime\",@"\projectsettings\",@"\saves\",@"\savegames\",@"\userdata\",@"\.godot\",@"\.vs\",@"\.idea\",@"\.vscode\",@"\input\",@"\inputs\",@"\backup\",@"\backups\",@"\存档\"};
 sealed class VersionSet{
  public string Key,Project,Label,Family,Number,Kind;public bool Delivery;public List<Item> Data=new List<Item>();
 }
 static readonly string[] protectBuild={@"\.m2\",@"\.nuget\",@"\.gradle\",@"\node_modules\",@"\.git\",@"\.venv\",@"\__pycache__\",@"\site-packages\",@"\third_party\",@"\plugins\",@"\library\packagecache\",@"\engine\",@"\sdk\",@"\android-toolchain\",@"\build-tools\",@"\python-tools\",@"\bridge-deps\",@"\js-tools\",@"\runtime-source\",@"\cocos-engine-plugin\"};
 static Dictionary<string,string> ProjectTitles(List<Item> items){
  var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var weights=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
  foreach(var f in items){
   if(f.P.IndexOf(@"\outputs\",StringComparison.OrdinalIgnoreCase)<0)continue;
   string parent=C.Safe(()=>Path.GetDirectoryName(f.P));if(string.IsNullOrEmpty(parent))continue;if(!C.Eq(Path.GetFileName(parent),"outputs"))continue;
   string key=Path.GetDirectoryName(parent);
   var ext=Files.Ext(f.P).ToLowerInvariant();int weight=ext==".exe"||ext==".apk"||ext==".aab"?4:ext==".html"?3:ext==".zip"?1:0;
   if(weight==0)continue;
   long rank=weight*100000000000L+Math.Min(f.S,99999999999L);
   if(weights.TryGetValue(key,out long prior)&&prior>=rank)continue;
   string title=Path.GetFileNameWithoutExtension(f.Name);
   title=Regex.Replace(title,@"(?i)(?:[-_ ](?:v?\d+(\.\d+){0,4}|win(?:dows)?|x64|android|[^-_ ]{1,9}版))+$","").Trim();
   if(title.Length<2||C.Eq(title,"index")||C.Eq(title,"game"))continue;
   weights[key]=rank;map[key]=title;}
  return map;}
 static string Rank(string version){
  var parts=version.Split('.','_','-');return string.Join(".",Enumerable.Range(0,5).Select(i=>(i<parts.Length?parts[i]:"0").PadLeft(10,'0')));}
 // Classify manual candidates independently. A project scan can never promote these to the automatic policy.
 void CollectIterations(Options opt,Work w){
  var buckets=new Dictionary<string,VersionSet>(StringComparer.OrdinalIgnoreCase);
  var roots=Locations.OrderByDescending(l=>l.Root.Length).ToArray();
  var titles=ProjectTitles(Scan.Items);
  string binary=Path.GetDirectoryName(C.Bin);int i=0;
  foreach(var f in Scan.Items){
   if((i++&255)==0){w.Check();w.Info="按项目整理测试包和迭代版本  "+i.ToString("N0");}
   if(f.EnvironmentKey!=null||AndroidPart(f.P))continue;
   if(f.Cloud||(f.Attr&(1|4|0x4000))!=0)continue;
   AIPlace root=null;foreach(var l in roots)if(C.Under(f.P,l.Root)){root=l;break;}
   if(root==null)continue;
   bool custom=root.Type=="custom"&&root.App=="附加目录";
   string rel=f.P.Substring(root.Root.Length+1);var pieces=rel.Split('\\');
   bool scratch=root.Type=="gemini"&&pieces.Length>=3&&C.Eq(pieces[0],"scratch");
   if(!custom&&root.Type!="work"&&!scratch)continue;
   var low=@"\"+rel.ToLowerInvariant();
   if(Any(low,protectBuild)||Any(low,personal)||Any(low,skipParts)||Ends(low,"|.cs|.py|.cpp|.c|.h|.hpp|.ts|.tsx|.jsx|.gd|.gdscript|.rs|.java|.vue|.lua|.go|.sh|.ps1|.cmd|.bat|.sln|.csproj|.unity|.unitypackage|.tscn|.godot|.uproject|.uasset|.blend|.psd|.md|.txt|.log|.ini|.json|.xml|.cfg|.yaml|.yml|.toml|.env|.db|.db3|.sqlite|.sqlite3|.sav|.save|.bak|.pfx|.pem|.key|.pb|.cer|.kdbx|.jsonl|.sys|.drv|.vhd|.vhdx|.vdi|.vmdk|.iso|.pyc|.docx|.xlsx|.pptx|.pdf|"))continue;
   string label=Path.GetFileName(root.Root);int at=0;
   if(root.Type=="work"&&pieces.Length>=3&&dated.IsMatch(pieces[0])){var project=Path.Combine(root.Root,pieces[0],pieces[1]);
    string projectName=pieces[1];if(projectName.StartsWith("new-chat",StringComparison.OrdinalIgnoreCase)&&titles.TryGetValue(project,out var named))projectName=named;
    label=projectName+" · "+pieces[0];at=2;}
   else if(scratch){label=pieces[1];at=2;}
   else if(!custom&&pieces.Length>1){label=pieces[0];at=1;}
   if(at<pieces.Length-1&&C.Eq(pieces[at],"work"))at++;
   bool delivery=f.P.IndexOf(@"\outputs\",StringComparison.OrdinalIgnoreCase)>=0;
   if(at<pieces.Length-1&&C.Eq(pieces[at],"outputs"))at++;
   if(at>=pieces.Length||nonArtifact.IsMatch(pieces[at]))continue;
   int version=-1,test=-1,build=-1;Match tag=null;bool final=false;
   for(int j=at;j<pieces.Length;j++){
    string name=j==pieces.Length-1?Path.GetFileNameWithoutExtension(pieces[j]):pieces[j];
    if(shipped.IsMatch(name)||j<pieces.Length-1&&nonArtifact.IsMatch(name)){final=true;break;}
    if(j>at+2)continue;
    if(version<0){var match=versionTag.Match(name);if(match.Success){version=j;tag=match;}}
    if(test<0&&testTag.IsMatch(name))test=j;
    if(build<0&&(j<pieces.Length-1&&buildTag.IsMatch(name)||customBuild.IsMatch(name)))build=j;
   }
   if(final||delivery&&version<0)continue;
   int ix=version>=0?version:test>=0&&build>=0?Math.Min(test,build):test>=0?test:build;
   if(ix<0||C.Under(f.P,binary)||C.Under(f.P,C.Root)||Files.Excluded(f.P,opt))continue;
   if(version<0&&ix<pieces.Length-2&&Regex.IsMatch(pieces[ix],@"^(?:qa|tests?|builds?|releases?|dist|out|exports?|artifacts|previews?|snapshots?)$",RegexOptions.IgnoreCase))ix++;
   if(Ends(low,"|.js|.css|.map|")&&!(build>=0&&Any(low,@"\dist\",@"\build\",@"\builds\",@"\exports\")))continue;
   var key=Path.Combine(root.Root,string.Join(@"\",pieces.Take(ix+1)));
   if(!buckets.TryGetValue(key,out var group)){
    var name=pieces[ix];string family=null,number=null;
    if(tag!=null){var v=tag.Groups["ver"];number=Rank(v.Value);
     family=Path.Combine(Path.GetDirectoryName(key),name.Substring(0,v.Index)+"#"+name.Substring(v.Index+v.Length));}
    group=new VersionSet{Key=key,Label=name,Project=label,Family=family,Number=number,Delivery=delivery,
     Kind=delivery?"旧交付版本":version>=0?"迭代版本":Regex.IsMatch(name,@"package[ _.\-]?check|validation",RegexOptions.IgnoreCase)?"打包验证":test==ix?"测试与预览":name.EndsWith("release",StringComparison.OrdinalIgnoreCase)?"发布暂存":"构建产物"};buckets.Add(key,group);}
   group.Data.Add(f);
  }
  var newest=buckets.Values.Where(g=>g.Family!=null).GroupBy(g=>g.Family,StringComparer.OrdinalIgnoreCase)
    .ToDictionary(g=>g.Key,g=>g.Select(z=>z.Number).OrderByDescending(z=>z,StringComparer.Ordinal).First(),StringComparer.OrdinalIgnoreCase);
  foreach(var g in buckets.Values){
   w.Check();bool latest=g.Family!=null&&newest[g.Family]==g.Number;
   if(g.Delivery&&latest)continue;
   var area=new Area{Name=g.Label,Path=g.Key,Kind=g.Project,TopFiles=true,Version=true,Description=g.Kind+(latest&&!g.Delivery?" · 最高版本号":""),Stale=!latest};
   area.FilesGroup.Name=g.Project+" / "+g.Label;area.FilesGroup.Level=1;
   foreach(var f in g.Data){
    if(f.Policy==3||f.Policy==0){
     f.Policy=2;
     if(Files.Protect(f,opt)!=""){f.Policy=3;continue;}
     Book.Add(f,g.Project,g.Kind,"按目录或文件名识别，仅供手动选择。不会加入定时清理。","项目版本");}
    area.FilesGroup.Add(f);area.Stamp=Math.Max(area.Stamp,f.Stamp);}
   if(area.FilesGroup.Data.Count>0)Iterations.Add(g.Key,area);
  }
 }
}
