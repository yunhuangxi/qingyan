using System;
using System.Linq;
using System.Collections.Generic;

// Compile once per query. Use the same terms for rendering, paging and actions.
internal sealed class SearchQuery{
 readonly string text,scopeKey;
 readonly bool literal,digits,guide;
 readonly SearchQuery[] terms;
 readonly string[] appRoots;
 const StringComparison comparison=StringComparison.OrdinalIgnoreCase;
 public bool Empty=>text.Length==0&&scopeKey==null;
 public SearchQuery(string input,bool includeGuide=false,ReviewBook book=null){
  guide=includeGuide;
  text=(input??"").Trim();
  if(text.Length>2&&text[0]=='"'&&text[text.Length-1]=='"'&&text.IndexOf('"',1)==text.Length-1){
   literal=true;text=text.Substring(1,text.Length-2);return;
  }
  if(text.IndexOfAny(new[]{' ','\t','　'})>=0&&!(text.Length>2&&text[1]==':')){
   var parts=new List<string>();int start=0;bool inQuotes=false;
   for(int i=0;i<=text.Length;i++){
    if(i<text.Length&&text[i]=='"')inQuotes=!inQuotes;
    if(i<text.Length&&(inQuotes||!char.IsWhiteSpace(text[i])))continue;
    if(i>start)parts.Add(text.Substring(start,i-start));start=i+1;
   }
   if(parts.Count>1&&parts.Count<=16){terms=parts.Select(x=>new SearchQuery(x,guide,book)).ToArray();return;}
  }
  if(text.Length>=3&&(text[2]==':'||text[2]=='：')){
   var prefix=text.Substring(0,2);
   if(prefix=="名称"||prefix=="软件"||prefix=="路径"||prefix=="类别"||prefix=="说明"||prefix=="原文"){
    scopeKey=prefix;text=text.Substring(3).Trim().Trim('"');literal=prefix=="原文";
   }
  }
  digits=!literal&&text.Length>0&&text.All(c=>c>='0'&&c<='9');
  if(scopeKey=="软件"&&book!=null&&text.Length>0)appRoots=book.SearchRoots(Name);
 }
 bool Raw(string value)=>text.Length>0&&!string.IsNullOrEmpty(value)&&value.IndexOf(text,comparison)>=0;
 static bool Opaque(string s,int at,int length){
  int left=at,right=at+length;
  while(left>0&&Uri.IsHexDigit(s[left-1]))left--;
  while(right<s.Length&&Uri.IsHexDigit(s[right]))right++;
  if(right-left>=8&&right-left>length)return true;
  // Avoid matching an isolated UUID component. An explicit literal still works.
  if(right-left==4&&left>0&&right<s.Length&&s[left-1]=='-'&&s[right]=='-')return true;
  return false;
 }
 bool Name(string value){
  if(!digits)return Raw(value);
  if(string.IsNullOrEmpty(value))return false;
  if(text=="360"&&(value.IndexOf("奇虎",StringComparison.Ordinal)>=0||value.IndexOf("Qihoo",comparison)>=0))return true;
  for(int start=0;start<value.Length;){
   int i=value.IndexOf(text,start,StringComparison.Ordinal);if(i<0)return false;
   int end=i+text.Length;start=end;
   char before=i>0?value[i-1]:'\0',after=end<value.Length?value[end]:'\0';
   if(char.IsDigit(before)||char.IsDigit(after))continue;
   if(before=='.'&&i>1&&char.IsDigit(value[i-2])||after=='.'&&end+1<value.Length&&char.IsDigit(value[end+1]))continue;
   if(Opaque(value,i,text.Length))continue;
   if(i>0&&before!='\\'&&before!='/'&&before!='"'&&before!='（'&&before!='('&&!char.IsWhiteSpace(before))continue;
   if((after=='x'||after=='X'||after=='×')&&end+1<value.Length&&char.IsDigit(value[end+1]))continue;
   if((after=='p'||after=='P')&&(end+1==value.Length||!char.IsLetter(value[end+1])))continue;
   if(after=='.'&&(value.IndexOf(".tmp",end,comparison)==end||value.IndexOf(".log",end,comparison)==end))continue;
   return true;
  }
  return false;
 }
 bool Leaf(string path){
  if(text.Length==0||string.IsNullOrEmpty(path))return false;
  int i=path.LastIndexOf('\\')+1;
  return i<path.Length&&path.IndexOf(text,i,comparison)>=0;
 }
 public bool RowMatch(Row row)=>Record(row,false);
 public bool Software(Row row)=>Record(row,true);
 bool ProductPath(string value){
  if(string.IsNullOrEmpty(value))return false;
  if(text.IndexOf('\\')>=0||text.IndexOf('/')>=0)return Name(value);
  var path=value.TrimEnd('\\');
  int split=path.LastIndexOf('\\');
  string last=path.Substring(split+1);
  if(Name(last))return true;
  if(split<=2||!(C.Eq(last,"bin")||C.Eq(last,"Application")||C.Eq(last,"x64")||C.Eq(last,"x86")))return false;
  int from=path.LastIndexOf('\\',split-1)+1;
  return Name(path.Substring(from,split-from));
 }
 bool Record(Row row,bool software){
  if(Empty)return true;
  if(terms!=null){foreach(var term in terms)if(!term.Record(row,software))return false;return true;}
  switch(scopeKey){
   case "名称":return Raw(row.Name);
   case "路径":return Raw(row.Path)||Raw(row.InstallLocation)||Raw(row.DisplayExe);
   case "类别":return Raw(row.Kind);
   case "说明":return Raw(row.Note)||Raw(row.More)||Raw(row.When)||Raw(row.Value);
   case "软件":return Name(row.Name)||software&&Name(row.Extra)||ProductPath(row.DisplayExe)||ProductPath(row.InstallLocation);
  }
  if(literal)return Raw(row.Name)||Raw(row.Path)||Raw(row.Extra)||Raw(row.Kind)||Raw(row.Value)||Raw(row.When)||Raw(row.Note)||Raw(row.More);
  if(Name(row.Name))return true;
  // A shared ancestor is not a software name. Full paths stay available via 路径:.
  if(software)return Name(row.Extra)||ProductPath(row.Path)||ProductPath(row.InstallLocation)||ProductPath(row.DisplayExe)||!digits&&Raw(row.Kind);
  // In a directory every row shares the same parent. A plain word should find
  // children, not select everything merely because the parent matched.
  if((!(row is BrowserRow)||text.IndexOf('\\')>=0)&&Name(row.Path))return true;
  if(digits)return false;
  return Raw(row.Kind)||Raw(row.Note)||Raw(row.Value);
 }
 public bool File(Item f){
  if(Empty)return true;
  if(terms!=null){foreach(var term in terms)if(!term.File(f))return false;return true;}
  var g=guide?f.Guide:null;
  switch(scopeKey){
   case "名称":return Leaf(f.P);
   case "路径":return Raw(f.P);
   case "类别":return Raw(f.Category?.Name)||Raw(f.Type);
   case "软件":
    if(Name(f.Owner?.Name)||Name(f.Tool)||Name(g?.Owner))return true;
    if(appRoots!=null)foreach(var root in appRoots)if(f.P.IndexOf(root,comparison)>=0)return true;
    return false;
   case "说明":return Raw(Files.Reasons[f.Cat])||Raw(f.Category?.Why)||Raw(g?.Purpose)||Raw(g?.Advice)||Raw(g?.Impact);
  }
  if(Name(f.P)||Name(f.Owner?.Name)||Name(g?.Owner))return true;
  return !digits&&(Raw(f.Type)||Raw(f.Category?.Name)||Raw(f.Tool)||Raw(g?.Purpose)||Raw(g?.Advice)||Raw(g?.Impact));
 }
 bool GroupTitle(ReviewGroup g){
  if(Empty)return true;
  if(terms!=null){foreach(var term in terms)if(!term.GroupTitle(g))return false;return true;}
  if((scopeKey==null||scopeKey=="路径")&&g.Targets.Count>0&&g.Targets.All(p=>scopeKey=="路径"?Raw(p):Name(p)))return true;
  if(scopeKey=="名称")return Raw(g.Name);
  if(scopeKey=="路径"||scopeKey=="类别"||scopeKey=="说明"||scopeKey=="软件"&&g.Level>1)return false;
  return Name(g.Name);
 }
 // A match inside a group must not turn into a whole-folder operation.
 public ReviewGroup Group(ReviewGroup original,Func<bool> cancelled){
  if(GroupTitle(original))return original;
  ReviewGroup subset=null;
  int count=0;
  foreach(var f in original.Data){
   if((count++&255)==0&&cancelled())return null;
   if(!File(f))continue;
   if(subset==null)subset=new ReviewGroup{Name=original.Name,Level=original.Level,Parent=original.Parent,Source=original,Why="只处理匹配的文件"};
   subset.Data.Add(f);if(!f.Cloud)subset.Bytes+=f.S;
  }
  return subset;
 }
 public AI.Area Area(AI.Area row,Func<bool> cancelled){
  if(scopeKey==null&&terms==null&&(Empty||Name(row.Name)||Name(row.Kind)))return row;
  if(scopeKey=="名称"&&Raw(row.Name)||scopeKey=="类别"&&Raw(row.Kind))return row;
  var g=Group(row.FilesGroup,cancelled);
  if(g==null)return null;
  if(g==row.FilesGroup)return row;
  return new AI.Area{Name=row.Name,Kind=row.Kind,Path=row.Path,FilesGroup=g,TopFiles=true,
   Stamp=row.Stamp,Stale=row.Stale,Version=row.Version,Size=g.Bytes,Value=C.Fmt(g.Bytes),When=row.When,
   Note="仅匹配 "+g.Data.Count+" 项",Detail="只处理符合搜索条件的文件。",Allowed=true};
 }
}
public partial class Shell{
 void AddSearchScope(System.Windows.Controls.DockPanel header){
  var button=Btn("范围 ▾",()=>{},2);button.Height=31;button.Padding=M(6,0,6,0);button.Margin=M(3,0,0,0);
  button.ToolTip="指定要查找的字段。空格可组合多个条件。";
  button.Click+=(s,e)=>{
   var choices=new Dictionary<string,Action>();
   void scope(string scopeKey){
    string value=filter.Text.Trim();
    if(value.Length>=3&&"名称 软件 路径 类别 说明 原文".Split(' ').Contains(value.Substring(0,2))&&
      (value[2]==':'||value[2]=='：'))value=value.Substring(3);
    if(scopeKey!=""&&value.Contains(" ")&&!value.StartsWith("\""))value="\""+value+"\"";
    filter.Text=(scopeKey==""?"":scopeKey+":")+value;
    filter.Focus();filter.Select(scopeKey==""?0:3,value.Length);
   }
   choices["综合搜索"]=()=>scope("");
   foreach(var key in new[]{"名称","软件","路径","类别","说明","原文"}){
    if(key=="软件"&&page!=2&&page!=5&&page!=11)continue;
    choices[key=="原文"?"原文包含（含数字片段）":key=="软件"&&page==5?"软件或发行方":key]=()=>scope(key);
   }
   choices["清除筛选"]=()=>{filter.Clear();filter.Focus();};
   Menu(button,choices);
  };
  Place(header,button,System.Windows.Controls.Dock.Left);
 }
 IEnumerable<Row> FilterRows(){
  var q=new SearchQuery(filter.Text);
  return q.Empty?source:page==5?source.Where(q.Software):source.Where(q.RowMatch);
 }
}
