using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Run against an extracted build. Only this program's own scratch files and helper are targeted.
class ProtectionCheck{
 static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 static int tests;
 static void Check(bool ok,string test){
  if(!ok)throw new Exception("FAIL "+test);Console.WriteLine("PASS "+test);tests++;
 }
 static IEnumerable<T> All<T>(DependencyObject node) where T:DependencyObject{
  if(node is T t)yield return t;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
   foreach(var item in All<T>(VisualTreeHelper.GetChild(node,i)))yield return item;
 }
 static void Click(Window win,string label){
  win.UpdateLayout();var button=All<Button>(win).FirstOrDefault(b=>(b.Content as string)==label&&b.IsEnabled);
  if(button==null)throw new Exception("Missing button "+label);
  button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 }
 [STAThread]static int Main(string[] args){
  if(args.Length==2&&args[0]=="holdUI"){
   using(var fs=new FileStream(args[1],FileMode.Open,FileAccess.Read,FileShare.None)){
    var form=new Window{Left=-6000,Top=-6000,Width=220,Height=100,Title="QY lock fixture",Content="QA",ShowActivated=false,ShowInTaskbar=true};
    var shutdown=new DispatcherTimer{Interval=TimeSpan.FromSeconds(40)};
    shutdown.Tick+=(s,e)=>form.Close();shutdown.Start();
    form.Loaded+=(s,e)=>Console.WriteLine("locked");
    new Application().Run(form);
   }
   return 0;
  }
  if(args.Length==2&&args[0]=="hold"){
   using(var fs=new FileStream(args[1],FileMode.Open,FileAccess.Read,FileShare.None)){
    Console.WriteLine("locked");Thread.Sleep(45000);
   }
   return 0;
  }
  AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>e.Name.StartsWith("清晏,")?Assembly.LoadFrom(Environment.GetEnvironmentVariable("QY_TEST_APP")):null;
  try{return Test();}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
 static Process Holder(string path,bool ui=false){
  var p=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,(ui?"holdUI":"hold")+" \""+path+"\""){
   CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,WindowStyle=ui?ProcessWindowStyle.Normal:ProcessWindowStyle.Hidden});
  if(p.StandardOutput.ReadLine()!="locked")throw new Exception("Fixture unavailable");return p;
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 static int Test(){
  string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);C.Root=Path.Combine(root,"data");
  C.Write(C.Data("settings.json"),"{\"Tray\":false}");
  var opt=C.Opt;Check(opt.UpdateBeforeScan&&opt.ConfirmExit&&!opt.Tray&&!C.SettingsWarning,"old settings");
  opt.JointDefender=opt.UpdateBeforeScan=opt.AIEnabled=opt.Tray=opt.Monitor=opt.RequestAdmin=opt.Daily=false;C.Save(opt);
  var now=DateTime.Now;var g=new GuardState{Known=true,Database="1.1",SignatureTime=now.AddHours(-23)};
  object Logic(string method,params object[] args)=>typeof(Shield).GetMethod(method,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,args);
  Check(!(bool)Logic("NeedsUpdate",g,now),"fresh signatures");g.SignatureTime=now.AddDays(-1);
  Check((bool)Logic("NeedsUpdate",g,now),"24h refresh");g.SignatureTime=null;
  Check((bool)Logic("NeedsUpdate",g,now),"unknown signature timestamp");
  Check(!(bool)Logic("DueForRetry",now.AddMinutes(-59),now)&&(bool)Logic("DueForRetry",now.AddHours(-1),now),"automatic retry interval");
  var t=new GuardState{Known=true,ThreatsKnown=true};g.ThreatsKnown=true;
  Check(!(bool)Logic("SameThreats",t,g),"no empty remediation");
  t.Threats.Add("test id");g.Threats.Add("test id");
  Check((bool)Logic("SameThreats",t,g),"same list");g.Threats.Add("new id");
  Check(!(bool)Logic("SameThreats",t,g),"changed list");
  t.ThreatsKnown=false;g.Threats.RemoveAt(1);
  Check(!(bool)Logic("SameThreats",t,g),"incomplete list");
  var target=Directory.CreateDirectory(Path.Combine(root,"sample")).FullName;
  var file=Path.Combine(target,"locked.txt");File.WriteAllText(file,"fixture");
  string keep=Path.Combine(root,"keep.txt");File.WriteAllText(keep,"keep");
  var stale=Path.Combine(root,"changed.txt");File.WriteAllText(stale,"initial");
  var plan=Files.PreviewRemoval(stale,opt,new Work(),true,true,true);
  File.AppendAllText(stale,"new");bool refused=false;
  try{Files.DeleteReviewed(plan,opt,new Work());}catch(IOException){refused=true;}
  Check(refused&&File.Exists(stale),"changed file preserved");
  opt.Exclusions=target;bool refusedScope=false;
  try{Files.PreviewRemoval(file,opt,new Work(),true,true,true);}catch{refusedScope=true;}
  Check(refusedScope,"excluded scope");opt.Exclusions="";
  C.Write(C.Data("window-0.state"),"1");
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};var shell=new Shell();
  shell.WindowStartupLocation=WindowStartupLocation.Manual;shell.ShowInTaskbar=false;shell.Left=-5100;shell.Top=-5100;
  object Call(string name,params object[] args)=>typeof(Shell).GetMethod(name,Private).Invoke(shell,args);
  object Field(string name)=>typeof(Shell).GetField(name,Private).GetValue(shell);
  Call("TrackSession",app);
  string choose=null,expect=null;Exception failed=null;bool once=false;int code=1;
  bool allowFailed=false;Action during=null;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(75)};
  timer.Tick+=(s,e)=>{
   var win=shell.OwnedWindows.Cast<Window>().FirstOrDefault(x=>x.IsVisible);if(win==null)return;
   var label=choose;choose=null;if(label==null&&win.Title=="未完成的项目"&&allowFailed){
    label="关闭";allowFailed=false;
   }
   try{
    if(label==null)throw new Exception("Unexpected dialog "+win.Title+" "+string.Join(" ",All<TextBox>(win).Select(x=>x.Text)));
    if(expect!=null){
     string txt=string.Join("\n",All<TextBox>(win).Select(x=>x.Text));
     if(!txt.Contains(expect)||!txt.Contains("PID ")||txt.Split(new[]{"PID "},StringSplitOptions.None).Length!=2)
      throw new Exception("Unexpected owner list "+txt);
    }
    expect=null;var move=during;during=null;move?.Invoke();Click(win,label);
   }catch(Exception err){failed=err;win.Close();}
  };timer.Start();
  async Task Wait(){
   for(int i=0;i<180;i++){
    await Task.Delay(100);
    if(failed!=null)throw failed;
    if(!(bool)Field("busy")&&choose==null&&shell.OwnedWindows.Count==0)return;
   }
   var footer=Field("footer") as TextBlock;
   throw new Exception("timeout "+choose+" "+footer?.Text);
  }
  shell.ContentRendered+=async(s,e)=>{
   if(once)return;once=true;
   try{
    await Wait();
    Check((int)Field("resumePage")==1,"unclean session");
    shell.Go(9);await Wait();Click(shell,All<Button>(shell).Select(x=>x.Content as string).First(x=>x!=null&&x.StartsWith("返回上次页面")));await Wait();
    Check((int)Field("page")==1,"safe page restored");
    choose="关闭";Click(shell,"病毒库详情");await Wait();Check(true,"intelligence dialog");
    var fixtures=Directory.CreateDirectory(Path.Combine(new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory).Parent.FullName,"offline-"+Guid.NewGuid().ToString("N"))).FullName;
    string[] samples={Path.Combine(fixtures,"无害示例 A.txt"),Path.Combine(fixtures,"sample B.txt")};
    foreach(var fixture in samples)File.WriteAllText(fixture,"QINGYAN-LOCAL-SCAN-CHECK-17");
    File.WriteAllText(Path.Combine(fixtures,"control.txt"),"clean");
    Call("Antivirus",3,fixtures);await Wait();
    Check(shell.table.Items.Count==2&&shell.table.Items.OfType<Row>().All(x=>x.Kind.Contains("YARA-X")),"offline hits shown");
    Click(shell,"全选本页");await Wait();
    Check(shell.table.SelectedItems.Count==2,"select local hits");
    choose="加密隔离";Click(shell,"隔离所选");await Wait();
    Check(samples.All(x=>!File.Exists(x))&&shell.table.Items.Count==0,"single confirmation isolates both files");
    Click(shell,"打开隔离区");await Wait();await Task.Delay(350);
    Check(shell.table.Items.Count==2,"isolation view");
    Click(shell,"全选本页");await Wait();choose="恢复原件";Click(shell,"恢复所选");await Wait();
    Check(samples.All(x=>File.ReadAllText(x)=="QINGYAN-LOCAL-SCAN-CHECK-17"),"batch restore in UI");
    using(var p=Holder(file)){
     bool blocked=false;
     try{Files.PreviewRemoval(file,opt,new Work(),true,true);}catch(IOException){blocked=true;}
     Check(blocked&&File.Exists(file),"normal deletion respects lock");
     var rm=FileOwners.Query(file);Check(rm.Contains(p.Id+"-"+p.StartTime.ToFileTimeUtc()),"owner identity");
     Call("Visit",target);await Wait();
     shell.table.SelectedItem=shell.table.Items.OfType<BrowserRow>().Single(x=>x.Path==file);
     choose="取消";expect="PID "+p.Id;Click(shell,"强制删除");await Wait();
     Check(File.Exists(file)&&!p.HasExited,"cancel preserves file and owner");
     choose="强制结束并删除";expect="PID "+p.Id;Click(shell,"强制删除");await Wait();
     Check(p.HasExited&&!File.Exists(file),"locked file and helper");
    }
    File.WriteAllText(file,"normal");
    using(var p=Holder(file,true)){
     Call("Visit",target);await Wait();
     shell.table.SelectedItem=shell.table.Items.OfType<BrowserRow>().Single(x=>x.Path==file);
     choose="正常关闭并删除";expect="PID "+p.Id;Click(shell,"强制删除");await Wait();
     Check(p.HasExited&&!File.Exists(file),"normal close and delete");
    }
    File.WriteAllText(file,"switch");
    using(var p=Holder(file,true)){
     Call("Visit",target);await Wait();
     shell.table.SelectedItem=shell.table.Items.OfType<BrowserRow>().Single(x=>x.Path==file);
     Process replacement=null;
     during=()=>{
      if(!p.CloseMainWindow()||!p.WaitForExit(4000))throw new Exception("Fixture did not release lock");
      replacement=Holder(file,true);
     };
     choose="强制结束并删除";expect="PID "+p.Id;
     // The second dialog should only report a failed file, with no new process confirmation.
     allowFailed=true;Click(shell,"强制删除");
     await Wait();Check(!allowFailed,"changed owner reported");
     Check(replacement!=null&&!replacement.HasExited&&File.Exists(file),"replacement owner preserved");
     replacement.CloseMainWindow();replacement.WaitForExit(4000);replacement.Dispose();
    }
    File.WriteAllText(file,"second");File.WriteAllText(Path.Combine(target,"other.txt"),"second");
    using(var p=Holder(file)){
     Call("Visit",root);await Wait();
     shell.table.SelectedItem=shell.table.Items.OfType<BrowserRow>().Single(x=>x.Path==target);
     choose="强制结束并删除";expect="PID "+p.Id;Click(shell,"强制删除");await Wait();
     Check(p.HasExited&&!Directory.Exists(target)&&File.ReadAllText(keep)=="keep","folder and sibling boundary");
    }
    choose="取消";shell.Close();await Wait();Check(shell.IsVisible,"decline exit");
    choose="关闭界面";shell.Close();await Wait();
    Check(!shell.IsVisible&&File.ReadAllText(C.Data("window-0.state"))=="-1","clean exit");
    Console.WriteLine("PASS total "+tests);code=0;
   }catch(Exception ex){Console.WriteLine(ex);}
   finally{timer.Stop();typeof(Shell).GetField("tracked",Private).SetValue(shell,false);app.Shutdown();}
  };
  app.Run(shell);return code;
 }
}
