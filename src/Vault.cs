using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Threading;
public class Receipt{
 public string ID,Source,Hash,Destination,When,Reason;public long Bytes,Stamp;
}
public static partial class Vault{
 public static string Folder=>C.Data("vault");
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetFileInformationByHandle(SafeFileHandle h,int type,ref int info,uint len);
 static void Drop(FileStream fs){int b=1;if(!SetFileInformationByHandle(fs.SafeFileHandle,4,ref b,4))throw new Win32Exception(Marshal.GetLastWin32Error());}
 public static List<Row> List(){
 var res=new List<Row>();if(!Directory.Exists(Folder))return res;
 foreach(string p in Directory.GetFiles(Folder,"*.json")){var r=C.Safe(()=>C.Parse<Receipt>(File.ReadAllText(p)));
 if(r==null||r.ID!=Path.GetFileNameWithoutExtension(p)||!Guid.TryParseExact(r.ID,"N",out _)||!C.Local(r.Source)||
 C.Safe(()=>string.IsNullOrEmpty(Path.GetFileName(r.Source)),true)||r.Bytes<0)continue;
 string data=Path.ChangeExtension(p,".qyb");if(!File.Exists(data))continue;
 res.Add(new Row(Path.GetFileName(r.Source),"恢复区",C.Fmt(r.Bytes),r.Reason,r.Source,"已保留于本地恢复区。恢复不会覆盖同名文件。"){Key=r.ID,Size=r.Bytes,When=r.When});}
 return res.OrderByDescending(r=>r.When).ToList();}
 static string Copy(Stream from,string dest,Work w,long stamp){
 string hash=Files.Digest(from,w);from.Position=0;bool created=false;
 try{
 using(var to=new FileStream(dest,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,131072)){
 created=true;byte[] b=new byte[131072];int n;while((n=from.Read(b,0,b.Length))>0){w.Check();to.Write(b,0,n);}to.Flush(true);to.Position=0;
 if(Files.Digest(to,w)!=hash)throw new Exception("复制校验未通过，原文件保留");}
 File.SetLastWriteTimeUtc(dest,DateTime.FromFileTimeUtc(stamp));return hash;}
 catch{if(created)Cleanup(dest);throw;}}
 static void Cleanup(string tmp){try{File.Delete(tmp);}catch(Exception ex){C.Log("临时副本",C.Human(ex),tmp);}}
 static void WriteCopy(Stream from,string path,Work w,long stamp){
 string tmp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".qycopy");
 Copy(from,tmp,w,stamp);try{w.Check();Files.Guard(path,false);File.Move(tmp,path);}catch{Cleanup(tmp);throw;}}
 static void RestoreParent(string path){
 var missing=new Stack<string>();var dir=Path.GetDirectoryName(path);
 while(!Directory.Exists(dir)){
 if(string.IsNullOrEmpty(dir)||dir.Length<=3||File.Exists(dir))throw new IOException("原目录不可用");
 missing.Push(dir);dir=Path.GetDirectoryName(dir);}
 Files.Guard(dir);
 while(missing.Count>0){var next=missing.Pop();Files.Guard(next,false);Directory.CreateDirectory(next);Files.Guard(next);}
 Files.Guard(path,false);}

 public static void Restore(Row z,bool purge,Work w){
 if(C.Admin){DesktopSession.Ordinary(()=>Restore(z,purge,w));return;}
 if(!Guid.TryParseExact(z.Key,"N",out var g))throw new Exception("无效的记录");
 string meta=Path.Combine(Folder,z.Key+".json"),data=Path.ChangeExtension(meta,".qyb");
 Files.Guard(meta);Files.Guard(data);
 var r=C.Parse<Receipt>(File.ReadAllText(meta));if(r.Source!=z.Path||r.ID!=z.Key||!C.Local(r.Source))throw new Exception("记录已变更");
 var inf=new FileInfo(data);var f=new Item{P=data,S=inf.Length,Stamp=inf.LastWriteTimeUtc.ToFileTimeUtc()};
 using(var from=Files.Open(f,out _,true)){
 if(!purge){
 var p=Files.Normalize(r.Source);if(p!=r.Source||C.Core(p)||C.Under(p,C.Root)||C.Under(p,AppDomain.CurrentDomain.BaseDirectory))throw new Exception("原路径受保护");
 if(File.Exists(p)||Directory.Exists(p))throw new Exception("原位置已有文件，请先移开同名文件");
 if(Files.Digest(from,w)!=r.Hash)throw new Exception("恢复区内容校验不符，未写入");from.Position=0;
 w.Check();RestoreParent(p);WriteCopy(from,p,w,r.Stamp);}
 Drop(from);}
 File.Delete(meta);C.Log("恢复区",purge?"永久清除":"已恢复",r.Source);}
 public static void Operate(FileRow row,string mode,string target,Files scan,HashSet<string> selected,Work w){
 Item f=row.File;Options o=C.Opt;var reason=Files.Protect(f,o);if(reason!=""||!row.Allowed)throw new Exception("受保护 · "+reason);
 if(f.SourcePath!=null){Files.Guard(f.SourcePath);if(!File.Exists(f.SourcePath))throw new Exception("关联源文件已变化，保留字节码");}
 if(mode=="回收站")Files.Guard(f.P);if(mode!="永久删除"&&f.P.Length>=248)throw new Exception("长路径仅列出，请在资源管理器确认");
 bool recycle=mode=="回收站";
 if(mode!="恢复区"&&mode!="迁移"&&!recycle&&mode!="永久删除")throw new Exception("操作类型无效");
 if(C.Admin&&(mode=="恢复区"||mode=="迁移")){DesktopSession.Ordinary(()=>Operate(row,mode,target,scan,selected,w));return;}
 using(var input=Files.Open(f,out string id,!recycle,true)){
 if(row.Identity!=null&&id!=row.Identity)throw new Exception("文件身份发生变化");
 if(f.KeepPath!=null){if(selected.Contains(f.KeepPath)||!AI.ConfirmCopy(f,input,w))throw new Exception("保留副本发生变化，已跳过");input.Position=0;}
 if(f.Group!=0){
 if(scan==null||!scan.DedupDone)throw new Exception("请先完成查重");var kept=scan.Dup[f.Group].FirstOrDefault(x=>!selected.Contains(x.P)&&File.Exists(x.P));
 if(kept==null)throw new Exception("每组至少保留一份");using(var back=Files.Open(kept,out _,false,true)){
 if(Files.Digest(back,w)!=scan.Hashes[f.Group]||Files.Digest(input,w)!=scan.Hashes[f.Group])throw new Exception("重复组内容已变化");}input.Position=0;}
 if(mode=="恢复区"){
 Directory.CreateDirectory(Folder);Files.Guard(Folder);
 string key=Guid.NewGuid().ToString("N"),meta=Path.Combine(Folder,key+".json"),data=Path.ChangeExtension(meta,".qyb");
 if(new DriveInfo(Path.GetPathRoot(data)).AvailableFreeSpace<f.S+104857600)throw new Exception("恢复区空间不足");
 var hash=Copy(input,data,w,f.Stamp);try{w.Check();C.Write(meta,C.Js(new Receipt{ID=key,Source=f.P,Reason=row.Kind,Hash=hash,When=C.Now,Bytes=f.S,Stamp=f.Stamp}));}catch{Cleanup(data);throw;}Drop(input);}
 else if(mode=="迁移"){string folder=Files.Normalize(target);Files.Guard(folder);string dest=Path.Combine(folder,f.Name);
 if(C.Core(dest)||C.Under(dest,C.Root)||C.Under(dest,AppDomain.CurrentDomain.BaseDirectory)||File.Exists(dest))throw new Exception("目标受保护或已存在同名文件");
 WriteCopy(input,dest,w,f.Stamp);Drop(input);}
 else if(!recycle)Drop(input);}
 if(recycle){if(!C.Local(f.P)||new DriveInfo(Path.GetPathRoot(f.P)).DriveType!=DriveType.Fixed)throw new Exception("回收站仅支持本地固定磁盘");
 Exception err=null;var th=new Thread(()=>{try{Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f.P,Microsoft.VisualBasic.FileIO.UIOption.AllDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);}catch(Exception ex){err=ex;}});th.SetApartmentState(ApartmentState.STA);th.Start();th.Join();if(err!=null)throw err;}
 if(f.Policy!=1||mode!="永久删除")C.Log("文件操作",mode+" · "+C.Fmt(f.S),f.P+(mode=="迁移"?"  →  "+target:""));
 }
 public static string Batch(List<FileRow> rows,string mode,string dest,Files scan,Work w,Func<bool> planValid=null,Action<string> removed=null){
 HashSet<string> active=null;DateTime checkedAt=DateTime.MinValue;
 var byKind=new Dictionary<string,long>();
 var selected=new HashSet<string>(rows.Select(x=>x.Path),StringComparer.OrdinalIgnoreCase);
 int ok=0,bad=0;long total=0;string error="";
 foreach(var z in rows){if(w.Stop)break;w.Info=$"{mode}  {ok+bad+1} / {rows.Count}    {z.File.Name}";
 try{
 w.Check();
 if(planValid!=null&&!planValid()){error="计划已改变，停止剩余操作";break;}
 if(z.File.Tool!=null&&(DateTime.UtcNow-checkedAt).TotalSeconds>2){
 active=AI.BusyTools();checkedAt=DateTime.UtcNow;}
 if(z.File.Tool!=null&&active!=null&&active.Contains(z.File.Tool))throw new Exception("程序正在运行，已停止清理该工具的缓存");
 Operate(z,mode,dest,scan,selected,w);removed?.Invoke(z.Path);ok++;total+=z.Size;
 if(z.File.Policy==1&&mode=="永久删除"){long old;byKind.TryGetValue(z.Kind,out old);byKind[z.Kind]=old+z.Size;}
 }
 catch(OperationCanceledException){break;}catch(Exception ex){bad++;error=Access.Describe(ex);C.Log("跳过文件",error,z.Path);}}
 if(byKind.Count>0)C.Log("AI 专清","永久清理明细",string.Join("   ·   ",byKind.Select(x=>x.Key+" "+C.Fmt(x.Value))));
 int left=rows.Count-ok-bad;
 var result=(ok==0?"未处理文件":$"完成 {ok} 项（{C.Fmt(total)}）")+(bad>0?$"  失败 {bad} 项":"")+(left>0?$"  未执行 {left} 项":"")+(error!=""?"  "+error:"");C.Log("空间变化",mode,result);return result;}
}
