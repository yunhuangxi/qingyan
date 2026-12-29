using System;
using System.IO;
using System.IO.Pipes;
using System.ComponentModel;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

public partial class Shell{
 // One local connection per explicit review. The command line contains no paths
 // or operations. Both ends pin the peer PID; the client cannot be impersonated.
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool GetNamedPipeClientProcessId(SafePipeHandle handle,out int pid);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool GetNamedPipeServerProcessId(SafePipeHandle handle,out int pid);
 const int WireVersion=2;
 static readonly Encoding wireText=new UTF8Encoding(false,true);
 static void WriteText(BinaryWriter w,string s,int limit=1048576){
  var b=wireText.GetBytes(s??"");if(b.Length>limit)throw new InvalidDataException("记录过长");
  w.Write(b.Length);w.Write(b);
 }
 static string ReadText(BinaryReader r,int limit=131072){
  int n=r.ReadInt32();if(n<0||n>limit)throw new InvalidDataException("管理员复核数据长度无效");
  var bytes=r.ReadBytes(n);if(bytes.Length!=n)throw new EndOfStreamException();
  return wireText.GetString(bytes);
 }
 static void WriteReview(BinaryWriter writer,DeleteRequest request){
  writer.Write(WireVersion);
  writer.Write(request.Service!=null);
  if(request.Service!=null){
   var spec=request.Service;writer.Write((byte)spec.Kind);WriteText(writer,spec.User);
   writer.Write(spec.Ids.Length);foreach(var id in spec.Ids)WriteText(writer,id);
   writer.Flush();return;
  }
  writer.Write(request.Folders);writer.Write(request.LastCopies);
  WriteText(writer,request.ExtraExclusions);
  void writeApp(Row app,AppFolder measured){
   foreach(var s in new[]{app.Name,app.Path,app.Key,app.Extra,app.AppIdentity})WriteText(writer,s);
   writer.Write(app.HasInstallFolder);writer.Write(measured!=null);
   if(measured!=null){
    WriteText(writer,measured.DirectoryId);WriteText(writer,measured.Kind);writer.Write(measured.Possible);
   }
  }
  writer.Write(request.Software!=null);
  if(request.Software!=null)writeApp(request.Software,request.Measured);
  writer.Write(request.Products!=null);
  writer.Write(request.Paths.Length);
  foreach(string p in request.Paths){
   WriteText(writer,p);WriteText(writer,request.RootIds.TryGetValue(p,out var saved)?saved:"");
   if(request.Products!=null)writeApp(request.Products[p].App,request.Products[p].Measured);
   bool has=request.Snapshots.TryGetValue(p,out var row);
   writer.Write(has);
   if(has){writer.Write(row.Size);writer.Write(row.File.Stamp);WriteText(writer,row.Identity);}
  }
  writer.Flush();
 }
 static DeleteRequest ReadReview(BinaryReader reader){
  if(reader.ReadInt32()!=WireVersion)throw new InvalidDataException("版本不同，请重新打开清晏。");
  if(reader.ReadBoolean()){
   var task=(SystemTask)reader.ReadByte();string user=ReadText(reader,256);int count=reader.ReadInt32();
   if(!Enum.IsDefined(typeof(SystemTask),task)||count<1||count>10000||user!=Account())throw new InvalidDataException("操作、数量或账户不符，请用同一账户授权。");
   var ids=new HashSet<string>();var list=new string[count];
   for(int i=0;i<count;i++){
    string key=ReadText(reader,64);if(key.Length!=64||!key.All(Uri.IsHexDigit)||!ids.Add(key))throw new InvalidDataException("重复或无效的选择");
    list[i]=key;
   }
   return new DeleteRequest{Service=new ServiceRequest{Kind=task,User=user,Ids=list}};
  }
  var request=new DeleteRequest{Folders=reader.ReadBoolean(),LastCopies=reader.ReadInt32(),ExtraExclusions=ReadText(reader,1048576)};
  FolderOwner readApp(string path){
   var app=new Row{Name=ReadText(reader,4096),Path=ReadText(reader),Key=ReadText(reader),Extra=ReadText(reader,4096),
    AppIdentity=ReadText(reader),HasInstallFolder=reader.ReadBoolean()};
   var match=reader.ReadBoolean()?new AppFolder{Path=path,DirectoryId=ReadText(reader,256),Kind=ReadText(reader,256),Possible=reader.ReadBoolean()}:null;
   return new FolderOwner{App=app,Measured=match};
  }
  if(reader.ReadBoolean()){var link=readApp(null);request.Software=link.App;request.Measured=link.Measured;}
  if(reader.ReadBoolean())request.Products=new Dictionary<string,FolderOwner>(StringComparer.OrdinalIgnoreCase);
  int n=reader.ReadInt32();
  if(request.Products!=null&&(n>10000||request.Software!=null||!request.Folders))throw new InvalidDataException("软件目录选择无效");
  if(n<=0||n>1000000||request.Software!=null&&(n!=1||!request.Folders))throw new InvalidDataException("删除范围无效，请分批操作。");
  var paths=request.Paths=new string[n];long chars=0;
  for(int i=0;i<n;i++){
   var path=ReadText(reader);chars+=path.Length;
   if(path.Length>32000||chars>128000000||path.Length<=3||!C.Local(path)||path!=Files.Normalize(path)||
      path.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))
    throw new InvalidDataException("文件路径不是可明确核对的本机路径。");
   paths[i]=path;
   string id=ReadText(reader,256);if(id!="")request.RootIds[path]=id;
   if(request.Products!=null)request.Products.Add(path,readApp(path));
   if(reader.ReadBoolean()){
    var f=new Item{P=path,S=reader.ReadInt64(),Stamp=reader.ReadInt64()};
    id=ReadText(reader,256);request.Snapshots[path]=new FileRow(f,id==""?null:id);
   }
  }
  if(request.Measured!=null)request.Measured.Path=paths[0];
  return request;
 }
 static void SendResult(BinaryWriter output,DeleteBatch batch,string status){
  output.Write(batch!=null);WriteText(output,status,32000000);
  if(batch!=null){
   WriteText(output,batch.Plans.Select(p=>p.FirstBlockedFile).FirstOrDefault(C.Local));
   var problems=batch.Failed.Concat(batch.Plans.SelectMany(p=>p.Reasons)).Take(12).ToArray();
   output.Write(problems.Length);foreach(var error in problems)WriteText(output,error);
   foreach(var tree in batch.Done.Trees){output.Write((byte)1);WriteText(output,tree);}
   foreach(var file in batch.Done.Exact){output.Write((byte)2);WriteText(output,file);}
   output.Write((byte)0);
  }
  output.Flush();
 }
 static Tuple<DeleteBatch,string> ReadResult(BinaryReader input,DeleteRequest request){
  bool ran=input.ReadBoolean();var status=ReadText(input,request.Service!=null?32000000:1048576);
  if(!ran)return Tuple.Create((DeleteBatch)null,status);
  if(request.Service!=null){
   if(ReadText(input)!=""||input.ReadInt32()!=0||input.ReadByte()!=0)throw new InvalidDataException("批次回执异常");
   return Tuple.Create(new DeleteBatch(),status);
  }
  var result=new DeleteBatch{RemotePath=request.Paths[0],RemoteBlocked=ReadText(input)};
  int issues=input.ReadInt32();if(issues<0||issues>12)throw new InvalidDataException();
  for(int i=0;i<issues;i++)result.Failed.Add(ReadText(input,1048576));
  var scope=new RemovedSet();scope.Trees.UnionWith(request.Paths);
  for(byte code=input.ReadByte();code!=0;code=input.ReadByte()){
   var p=ReadText(input);
   if(code>2||!scope.Contains(p)||p!=Files.Normalize(p)||code==1&&!scope.Trees.Contains(p))throw new InvalidDataException("返回范围与本次选择不符。");
   (code==1?result.Done.Trees:result.Done.Exact).Add(p);
  }
  return Tuple.Create(result,status);
 }
 static NamedPipeServerStream ReviewServer(string name){
  var acl=new PipeSecurity();
  acl.SetAccessRuleProtection(true,false);
  acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
  acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
  acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),PipeAccessRights.ReadWrite|PipeAccessRights.Synchronize,AccessControlType.Allow));
  return new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,65536,65536,acl);
 }
 static string ReviewName(Guid token)=>"Qingyan.Review."+token.ToString("N");
 static NamedPipeClientStream ReviewClient(string name)=>new NamedPipeClientStream(".",name,
  PipeAccessRights.ReadWrite|PipeAccessRights.Synchronize,PipeOptions.None,TokenImpersonationLevel.Identification,HandleInheritability.None);
 static bool CheckServer(NamedPipeClientStream link,int owner){
  if(!GetNamedPipeServerProcessId(link.SafePipeHandle,out var actual)||owner!=actual)return false;
  using(var parent=Process.GetProcessById(owner))
  using(var self=Process.GetCurrentProcess())
   return !parent.HasExited&&parent.SessionId==self.SessionId&&C.Eq(parent.MainModule.FileName,self.MainModule.FileName);
 }
 static Tuple<DeleteBatch,string> AskWindows(DeleteRequest request,Work job){
  Guid token=Guid.NewGuid();
  using(var host=ReviewServer(ReviewName(token)))
  using(var currentProcess=Process.GetCurrentProcess()){
   job.Info="等待 Windows 授权…";
   try{
    using(var elevated=Process.Start(Access.AdminStart("--admin-review "+token.ToString("N")+" "+currentProcess.Id))){
     return ExchangeReview(host,elevated,request,job);
    }
   }catch(Win32Exception ex)when(ex.NativeErrorCode==1223){
    return Tuple.Create((DeleteBatch)null,"已取消 Windows 授权，列表和勾选保持不变。");
   }catch(EndOfStreamException){throw new IOException("管理员窗口连接中断，结果未确认，请刷新目标后重试。");}
  }
 }
 static Tuple<DeleteBatch,string> ExchangeReview(NamedPipeServerStream host,Process elevated,DeleteRequest request,Work job){
     if(elevated==null)throw new IOException("未能启动管理员复核窗口。");
     var connection=host.BeginWaitForConnection(null,null);
     using(var ready=connection.AsyncWaitHandle){
      var time=Stopwatch.StartNew();
      while(!ready.WaitOne(100)){
       if(elevated.HasExited||time.Elapsed.TotalSeconds>30)throw new IOException("管理员窗口未连接。请确认 Windows 已授权并重试。");
      }
      host.EndWaitForConnection(connection);
     }
     if(!GetNamedPipeClientProcessId(host.SafePipeHandle,out var client)||client!=elevated.Id||elevated.HasExited)
      throw new IOException("管理员窗口身份不符，未发送删除清单。");
     job.Info="等待管理员窗口复核与确认…";
     using(var stream=new BufferedStream(host,65536)){
      WriteReview(new BinaryWriter(stream,wireText,true),request);
      return ReadResult(new BinaryReader(stream,wireText,true),request);
     }
 }
 internal static int AdminReview(string[] args){
  if(args.Length!=3||!C.Admin||!Guid.TryParseExact(args[1],"N",out var token)||!int.TryParse(args[2],out int owner)||owner<=0)return 2;
  try{
   using(var link=ReviewClient(ReviewName(token))){
    link.Connect(10000);
    if(!CheckServer(link,owner))return 3;
    using(var stream=new BufferedStream(link,65536)){
     var output=new BinaryWriter(stream,wireText,true);
     try{
      var request=ReadReview(new BinaryReader(stream,wireText,true));
      var app=new System.Windows.Application{ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
      var result=request.Service==null?ShowAdminReview(request):ReviewService(request.Service);
      SendResult(output,result.Item1,result.Item2);
      app.Shutdown();
     }catch(Exception e){SendResult(output,null,"管理员复核未完成。"+C.Limit(Access.Describe(e),450));return 4;}
    }
   }
   return 0;
  }catch(Exception e){C.Log("管理员复核",C.Limit(e.Message,240));return 5;}
 }
}
