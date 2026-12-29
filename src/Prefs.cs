using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
public partial class Shell{
 Func<Action> editorState;
 void SaveDraft(ScrollViewer scroller,bool ai,params Control[] fields){
  editorState=()=>{
   var values=fields.Select(el=>el is TextBox t?(object)t.Text:((CheckBox)el).IsChecked).ToArray();
   double y=scroller.VerticalOffset;
   return ()=>{
    if(ai)AISettings();
    if(restoreDraft!=null)restoreDraft(values,y);
   };
  };
  restoreDraft=(values,y)=>{
   if(values.Length!=fields.Length)return;
   for(int i=0;i<values.Length;i++){
    if(fields[i] is TextBox t)t.Text=(string)values[i];
    else ((CheckBox)fields[i]).IsChecked=(bool?)values[i];
   }
   scroller.ScrollToVerticalOffset(y);
  };
 }
 Action<object[],double> restoreDraft;
 void Settings(){
 var p=V();p.VerticalAlignment=VerticalAlignment.Top;var scroll=Scroll(p);var anchors=new Dictionary<string,Border>();

 CheckBox check(string title,bool on){return new CheckBox{Content=title,IsChecked=on,Margin=M(0,6,24,8)};}
 var login=check("登录时启动托盘",Resident.Login);var elevation=check("打开主界面时申请管理员权限",opt.RequestAdmin);var prepick=check("扫描后预选低风险项",opt.AutoPick);
 var tray=check("打开清晏时启动后台守护",opt.Tray);
 var monitor=check("记录新增登录项与软件安装变动",opt.Monitor);
 var quiet=check("全屏时推迟空闲任务",opt.Quiet);
 var updates=check("每 24 小时更新本地库并在扫描前检查",opt.UpdateBeforeScan);
 var joint=check("联合 Microsoft Defender 扫描",opt.JointDefender);
 var clam=check("启用 ClamAV（先在病毒查杀页下载）",opt.UseClam);
 var exitPrompt=check("关闭界面或退出托盘前确认",opt.ConfirmExit);
 var daily=check("空闲自动快扫",opt.Daily);var usb=check("插入可移动盘时查毒",opt.Usb);
 var pop=check("拦截已确认的推广窗口",opt.Pop);var observe=check("记录未知推广窗口的来源",opt.Observe);
 var auto=check("每日空闲时暂存安全临时文件",opt.AutoClean);
 TextBox input(string val,int width=74)=>new TextBox{Width=width,Text=val,Height=32,Margin=M(7,2,18,2)};
 var idle=input(opt.Idle.ToString());var interval=input(opt.Interval.ToString());var days=input(opt.Days.ToString());var mb=input(opt.MB.ToString());var threshold=input(opt.Threshold.ToString());
 var exclude=new TextBox{Text=(opt.Exclusions??"").Trim('|').Replace("|","\n"),AcceptsReturn=true,Height=80,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=M(0,10,0,5)};
 Label(idle,"空闲分钟");Label(interval,"快扫间隔天数");Label(days,"长期未改天数");Label(mb,"大文件阈值 MB");Label(threshold,"缓存提醒阈值 MB");Label(exclude,"额外保护目录");
 int read(TextBox t,int max){if(!int.TryParse(t.Text,out int v)||v<1||v>max){t.BringIntoView();t.Focus();t.SelectAll();throw new Exception(System.Windows.Automation.AutomationProperties.GetName(t)+"应为 1 到 "+max+" 之间的整数");}return v;}
 void save(){
 if(auto.IsChecked==true&&!opt.AutoClean&&!Dialog("启用自动暂存","每天空闲时仅处理用户临时目录第一层、超过 7 天的 .tmp 文件。每次最多 10 个，单个小于 50 MB。只暂存到恢复区，不永久清除。","启用"))return;
 var n=C.Parse<Options>(C.Js(opt));n.Idle=read(idle,360);n.Interval=read(interval,365);n.Days=read(days,36500);n.MB=read(mb,10000000);n.Threshold=read(threshold,10000000);
 if(clam.IsChecked==true&&!ClamEngine.Installed)throw new Exception("请先在病毒查杀页下载 ClamAV 组件");
 n.JointDefender=joint.IsChecked==true;n.UseClam=clam.IsChecked==true;n.UpdateBeforeScan=updates.IsChecked==true;n.ConfirmExit=exitPrompt.IsChecked==true;
 n.RequestAdmin=elevation.IsChecked==true;n.AutoPick=prepick.IsChecked==true;n.Daily=daily.IsChecked==true;n.Monitor=monitor.IsChecked==true;n.Pop=pop.IsChecked==true;n.Observe=observe.IsChecked==true;n.Tray=tray.IsChecked==true;n.Usb=usb.IsChecked==true;n.Quiet=quiet.IsChecked==true;n.AutoClean=auto.IsChecked==true;
 n.Exclusions=string.Join("|",exclude.Text.Split(new[]{'\n','\r',';','|'},StringSplitOptions.RemoveEmptyEntries).Select(s=>Files.Normalize(s.Trim())));
 if(!C.Admin&&opt.Tray&&!n.Tray&&!AllowTrayExit())return;
 if(login.IsChecked!=Resident.Login)Resident.Login=login.IsChecked==true;
 bool changed=n.Tray!=opt.Tray,reset=n.MB!=opt.MB||n.Exclusions!=opt.Exclusions,repair=C.SettingsWarning;
 C.Save(n,true);opt=n;if(reset)ResetDisk();if(changed&&!C.Admin){if(n.Tray)Resident.Start();else Resident.Exit();}
 if(repair)Go(10);Status(repair?"已备份异常配置并保存，自动任务请按需启用。":reset?"保护目录已更新，请重新扫描。":"设置已保存，保留本次扫描结果。新阈值下次扫描生效。");}
 Heading("偏好设置","启动时可申请管理员权限，后台托盘以普通权限运行。",Btn("保存设置",save,1));
 void block(string label,string help,params UIElement[] elements){
 var title=T(label,17,"ink",true);title.Margin=M(0,0,0,6);var sub=T(help,12.5,"sub");sub.TextWrapping=TextWrapping.Wrap;sub.Margin=M(0,0,0,10);
 var a=V(title,sub);foreach(var el in elements)a.Children.Add(el);var b=Box(a,19);b.Margin=M(0,0,7,12);p.Children.Add(b);anchors[label]=b;}
 var themes=H();
 foreach(string s in new[]{"墨蓝","浅色","跟随系统"}){
  var option=Btn(s,()=>{opt.Theme=s;C.Save(opt);Theme();Status("外观已更新，其余设置保存后生效。");});
  MarkTab(option,s==opt.Theme);themes.Children.Add(option);
 }
 void jump(string name){var card=anchors[name];scroll.ScrollToVerticalOffset(card.TranslatePoint(new Point(0,0),p).Y);}
 var jumps=new[]{"外观","操作权限","托盘与静默守护","防护计划","清理规则","额外保护目录"};
 var links=jumps.Select(x=>Btn(x,()=>jump(x),2)).ToArray();TabStrip(links.Length,0,links);
 scroll.ScrollChanged+=(s,e)=>{
  if(anchors.Count<6)return;
  int active=0;
  for(int i=0;i<jumps.Length;i++)if(anchors[jumps[i]].TranslatePoint(new Point(0,0),p).Y<=scroll.VerticalOffset+12)active=i;
  for(int i=0;i<links.Length;i++)MarkTab(links[i],i==active);
 };
 if(Resident.OtherFolder())block("正在运行其他目录的守护","右键退出旧托盘，再打开本版清晏。若需要登录启动，请在下方勾选并保存，让登录项指向本版。");
 if(C.SettingsWarning)block("配置读取异常","自动任务已暂停。请核对各项开关和保护目录。保存时会先备份异常文件。");
 block("外观","选择后立即生效。切换外观会保留当前填写的设置。",themes);
 block("操作权限","标题栏可随时打开管理员窗口。普通模式删除遇到权限不足，可单独授权本批操作，保留原扫描结果。",Wrap(elevation,prepick,exitPrompt));

 block("托盘与静默守护","关闭主窗口释放界面内存。托盘右键可退出。登录项与软件约 15 分钟复核一次，扩展启动项约 6 小时一次。",Wrap(tray,login,monitor,quiet,pop,observe),
 Wrap(Btn("启动后台",()=>{if(C.Admin)throw new Exception("请在普通权限窗口启动托盘");Resident.Start();Status("已请求启动后台");}),Btn("退出后台",()=>{if(!AllowTrayExit())return;Resident.Exit();Status("已请求停止托盘守护");})));
 block("防护计划","自动任务依赖托盘运行，保留 Defender 现有保护策略。全屏延后不影响实时保护。",Wrap(daily,usb,updates),Wrap(joint,clam),Wrap(T("间隔天数"),interval,T("空闲分钟"),idle));
 block("清理规则","这些阈值用于分类与提醒。文件时间取最后修改日期，不能证明文件已废弃。",Wrap(T("长期未改 / 天"),days,T("大文件 / MB"),mb,T("缓存提示 / MB"),threshold),auto);
 block("额外保护目录","每行一个本地路径。会列出大小，不允许勾选清理。",exclude,Wrap(Btn("添加目录",()=>{var s=Folder();if(s!="")exclude.AppendText((exclude.Text==""?"":"\n")+s);}),Btn("保存设置",save,1)));
 block("清晏  0.17.0   ·   本地预览版","不提供在线 AI，不上传文件或哈希。更新规则会连接 GitHub，启用 ClamAV 后也会连接官方更新源。Windows 的云保护与遥测遵循系统设置。",
 Wrap(Btn("数据和迁移说明",()=>Message("迁移与移除","数据目录\n"+C.Root+"\n\n移动程序前请先取消登录启动并保存。退出托盘，迁移完整程序目录，再按需重新开启。删除程序前请先恢复所需文件并撤销清晏创建的网络限制。保留数据目录不会自动运行清晏。")),Btn("打开数据目录",()=>C.Launch(C.Data("")))));
 body.Children.Add(scroll);if(openPlan){openPlan=false;scroll.Loaded+=(s,e)=>jump("防护计划");}SaveDraft(scroll,false,login,elevation,prepick,exitPrompt,tray,monitor,quiet,daily,usb,updates,joint,clam,pop,observe,auto,idle,interval,days,mb,threshold,exclude);}
}
