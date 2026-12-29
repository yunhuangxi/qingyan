using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Shell{
 int RetryChoice(DeleteBatch batch,bool remaining){
  int answer=0;
  var win=new Window{Owner=this,Title="需要管理员权限",WindowStartupLocation=WindowStartupLocation.CenterOwner,
   WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,Width=560,
   SizeToContent=SizeToContent.Height,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,FontFamily=FontFamily};
  var detail=T("Windows 拒绝了部分访问请求。授权后将重新核对本批目标，确认前不会删除。",13,"sub");
  detail.TextWrapping=TextWrapping.Wrap;detail.Margin=M(0,10,0,10);
  var why=string.Join("\n",batch.Failed.Concat(batch.Plans.SelectMany(p=>p.Reasons)).Take(5));
  var paths=new TextBox{Text=why,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   MaxHeight=160,Foreground=B("ink"),Background=B("bg"),Padding=M(10),Margin=M(0,0,0,15),BorderThickness=M()};
  var buttons=H(Btn("取消",()=>win.Close(),2));
  if(remaining)buttons.Children.Add(Btn("仅复核可删项",()=>{answer=2;win.Close();}));
  buttons.Children.Add(Btn("管理员重试",()=>{answer=1;win.Close();},1));
  buttons.HorizontalAlignment=HorizontalAlignment.Right;
  win.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)win.Close();};
  win.Content=Box(V(T("需要管理员权限",21,"ink",true),detail,paths,buttons),22);
  win.ShowDialog();return answer;
 }
 void RequestAdminDelete(DeleteRequest request,Action<DeleteBatch,string> finish){
  request.ExtraExclusions=opt.Exclusions;
  Run(w=>AskWindows(request,w),result=>{
   if(result.Item1==null){Status(result.Item2,true);return;}
   finish(result.Item1,result.Item2);
  });
 }

 // All decisions are made in the foreground review window. No command-line
 // argument or message from the initiating process can accept the confirmation.
 static Tuple<DeleteBatch,string> ShowAdminReview(DeleteRequest request){
  var work=new Work();
  DeleteBatch batch=null,completed=null;
  bool running=true,started=false;
  string status="已取消管理员复核，勾选保持不变。";
  var window=new Window{Title="清晏 · 管理员复核",Width=696,Height=510,MinWidth=460,MinHeight=330,
   FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=13,WindowStartupLocation=WindowStartupLocation.CenterScreen,
   Background=Hex("#0B1118"),Foreground=Hex("#E6ECEF")};
  var panel=new DockPanel{Margin=M(24)};window.Content=panel;
  var title=new TextBlock{Text="正在核对删除范围",FontSize=22,FontWeight=FontWeights.SemiBold};
  var help=new TextBlock{Text="以管理员权限重新检查文件和文件夹。",TextWrapping=TextWrapping.Wrap,Foreground=Hex("#A4B6C7"),Margin=M(0,8,0,14)};
  Place(panel,title,Dock.Top);Place(panel,help,Dock.Top);
  var line=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Hex("#A4B6C7"),VerticalAlignment=VerticalAlignment.Center,Margin=M(0,0,12,0)};
  var footer=new DockPanel{Margin=M(0,16,0,0)};
  var cancel=new Button{Content="取消",Padding=M(16,7,16,7),Margin=M(0,0,10,0)};
  var ok=new Button{Content="确认永久删除",IsEnabled=false,Padding=M(16,7,16,7),Background=Hex("#E09F3E"),Foreground=Hex("#101A24"),BorderThickness=M()};
  Place(footer,ok,Dock.Right);Place(footer,cancel,Dock.Right);footer.Children.Add(line);
  Place(panel,footer,Dock.Bottom);
  var pager=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Visibility=Visibility.Collapsed,Margin=M(0,8,0,0)};
  var prev=new Button{Content="上一页",Padding=M(10,3,10,3)};
  var next=new Button{Content="下一页",Padding=M(10,3,10,3)};
  var pageText=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=M(12,0,12,0)};
  pager.Children.Add(prev);pager.Children.Add(pageText);pager.Children.Add(next);Place(panel,pager,Dock.Bottom);
  var list=new TextBox{Text="请稍候…",IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=M(14),Background=Hex("#121B26"),Foreground=Hex("#E6ECEF"),BorderBrush=Hex("#263747")};
  panel.Children.Add(list);
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(220)};
  timer.Tick+=(s,e)=>{if(running)line.Text=work.Info;};
  window.Closing+=(s,e)=>{if(running){work.Stop=true;e.Cancel=true;cancel.IsEnabled=false;}};
  cancel.Click+=(s,e)=>window.Close();
  window.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)window.Close();};
  window.ContentRendered+=async(s,e)=>{
   if(started)return;
   started=true;
   timer.Start();
   try{
    batch=await Task.Run(()=>PrepareDelete(request,work));
    running=false;
    if(work.Stop){window.Close();return;}
    bool allowed=batch.Plans.Any(p=>p.CanRemove);
    var issues=batch.Failed.Concat(batch.Plans.SelectMany(p=>p.Reasons)).Take(12).ToArray();
    string details=issues.Length==0?"":"\n\n未通过核对\n"+string.Join("\n",issues);
    if(!allowed){
     title.Text="没有可删除的项目";
     help.Text="已进入管理员模式。请按下方原因处理，无需重复授权。";
     list.Text=details.Trim();status="未删除任何内容。"+C.Limit(issues.FirstOrDefault()??"请核对文件状态。",150);
     cancel.Content="关闭";line.Text="保留原有勾选";return;
    }
    title.Text="确认永久删除   ·   "+batch.Caption;
    help.Text="管理员操作将直接删除下列目标。请核对完整路径，文件夹包含其中所有可删除的内容。";
    var summary=batch.Summary();
    if(request.Products!=null)summary=ProductWarning(request.Products)+summary;
    if(request.Software!=null)summary=(request.Measured?.Possible==true?"仅名称相似，无法确认目录归属。":"删除可能清除个人配置并留下卸载登记。")+"\n"+summary;
    int page=0,pages=(batch.Plans.Count+DeleteBatch.ReviewSize-1)/DeleteBatch.ReviewSize;
    void ShowPage(){
     prev.IsEnabled=page>0;next.IsEnabled=page+1<pages;
     pageText.Text=(page+1)+" / "+pages+"   ·   确认将处理全部页";
     list.Text=summary+"\n\n"+batch.Details(page*DeleteBatch.ReviewSize)+details;list.ScrollToHome();
    }
    if(pages>1){
     pager.Visibility=Visibility.Visible;
     prev.Click+=(a,b)=>{if(page>0){page--;ShowPage();}};
     next.Click+=(a,b)=>{if(page+1<pages){page++;ShowPage();}};
    }
    ShowPage();
    line.Text="只授权本次操作，删除后无法撤销。";
    ok.IsEnabled=true;
   }catch(Exception ex){running=false;if(!(ex is OperationCanceledException))status="管理员复核失败。"+Access.Describe(ex);window.Close();}
  };
  ok.Click+=async(s,e)=>{
   if(running||batch==null||!ok.IsEnabled)return;
   running=true;ok.IsEnabled=false;pager.IsEnabled=false;cancel.Content="停止";
   title.Text="正在执行已确认的删除";
   try{status=await Task.Run(()=>CommitDelete(request,batch,work));}
   catch(Exception ex){status="处理已停止。"+Access.Describe(ex);batch.Failed.Add(status);}
   completed=batch;running=false;window.Close();
  };
  try{window.ShowDialog();}finally{timer.Stop();}
  return Tuple.Create(completed,status);
 }
}
