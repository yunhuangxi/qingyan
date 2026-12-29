using System;
using System.Linq;
using System.IO;

public static partial class Shield{
 internal static bool NeedsUpdate(GuardState s,DateTime now){
  if(!s.Known)return false;
  if(string.IsNullOrWhiteSpace(s.Database)||s.Database=="0.0.0.0")return true;
  if(!s.SignatureTime.HasValue)return s.Age<0||s.Age>=1;
  return s.SignatureTime.Value>now.AddMinutes(5)||now-s.SignatureTime.Value>=TimeSpan.FromHours(24);
 }
 internal static bool DueForRetry(DateTime last,DateTime now)=>last>now||now-last>=TimeSpan.FromHours(1);
 static string AutoUpdate(Work w){
  string path=C.Data("signature-attempt");
  if(!DueForRetry(File.GetLastWriteTimeUtc(path),DateTime.UtcNow))return "近期已尝试更新，本次使用本机病毒库";
  C.Write(path,C.Now);return Scan(0,"",w);
 }
 internal static string UpdateResult(GuardState before,GuardState after){
  if(!after.Known||string.IsNullOrWhiteSpace(after.Database))return "更新请求已返回，无法复核病毒库版本";
  if(NeedsUpdate(after,DateTime.Now))return "更新后病毒库仍需核对  ·  "+before.Database+" → "+after.Database;
  if(before.Database==after.Database)return "更新检查已完成，版本未变  ·  "+after.Database;
  return "病毒库版本  ·  "+before.Database+" → "+after.Database;
 }
 static string ThreatSummary(GuardState s)=>!s.ThreatsKnown?"无法读取活动威胁，请核对保护历史":
  "当前活动威胁 "+s.Threats.Count+" 项，详见保护历史";
 public static string Details(GuardState s){
  string value(string x)=>string.IsNullOrWhiteSpace(x)?"未提供":x;
  return "Microsoft Defender  ·  "+s.Mode+"\n\n病毒库版本    "+value(s.Database)+
   "\n情报更新时间    "+s.Updated+"\n引擎版本    "+value(s.Engine)+"\n网络检查签名    "+value(s.Network)+
   "\n\n"+s.Reason+"\n"+ThreatSummary(s)+"\n"+string.Join("\n",s.Threats)+
   "\n\n使用系统指定的更新源。启用扫描前更新后，情报满 24 小时或日期不明时会尝试更新。自动更新每小时最多尝试一次，也可随时手动更新。";
 }
 internal static bool SameThreats(GuardState shown,GuardState current)=>
  shown.Known&&current.Known&&shown.ThreatsKnown&&current.ThreatsKnown&&shown.Threats.Count>0&&
  shown.Threats.SequenceEqual(current.Threats,StringComparer.Ordinal);
 public static string Remediate(GuardState shown,Work w){
  if(!C.Admin)throw new UnauthorizedAccessException("请通过顶栏申请管理员权限后再处理");
  if(!SameThreats(shown,Read()))throw new InvalidOperationException("威胁列表已变化或读取不完整，请刷新后重新确认");
  w.Info="正在请求 Defender 处理活动威胁…";
  C.Log("病毒防护","已请求处理活动威胁",string.Join("\n",shown.Threats));
  try{
   C.PS(@"Import-Module (Join-Path $PSHOME 'Modules\Defender\Defender.psd1') -Force -ErrorAction Stop; Defender\Remove-MpThreat -ErrorAction Stop",300000);
   var now=Read();string result="处置请求已返回  ·  "+ThreatSummary(now);
   C.Log("病毒防护",result,"",!now.ThreatsKnown||now.Alert);return result;
  }catch(Exception e){C.Log("防护异常","处置未能确认",C.Human(e),true);throw;}
 }
}
public partial class Shell{
 void ShowIntelligence()=>Run(w=>Shield.Read(),s=>Message("病毒库与引擎",Shield.Details(s)));
 void ReviewThreats()=>Run(w=>Shield.Read(),s=>{
  if(!s.Known||!s.ThreatsKnown){Message("无法核对活动威胁",s.Reason+"\n请在 Windows 安全中心检查保护历史。");return;}
  if(s.Threats.Count==0){Status("Defender 当前没有报告活动威胁。过往记录可在保护历史查看。");return;}
  if(!C.Admin){Message("需要管理员权限","通过顶栏申请管理员权限后再处理，或打开 Windows 安全中心。\n\n"+string.Join("\n",s.Threats));return;}
  if(!Dialog("处理全部活动威胁","Defender 将处理执行时所有活动威胁，包括此时新检测到的项目。可能涉及隔离或删除文件。单独选择项目请使用 Windows 安全中心。\n\n"+string.Join("\n",s.Threats),"交给 Defender 处理"))return;
  Run(w=>Shield.Remediate(s,w),msg=>{Go(1);Status(msg);});
 });
}
