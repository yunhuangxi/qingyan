using System;
using System.IO;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public static partial class Vault {
 // Separate from ordinary file recovery. Only the current Windows user can decrypt these records.
 internal static string Isolation=>C.Data("isolation");
 const int Chunk=1024*1024;
 static void WriteBlock(BinaryWriter b,byte[] plain,string tag){
  byte[] cipher=ProtectedData.Protect(plain,Encoding.UTF8.GetBytes(tag),DataProtectionScope.CurrentUser);
  b.Write(cipher.Length);b.Write(cipher);
 }
 static byte[] ReadBlock(BinaryReader b,string tag){
  int n=b.ReadInt32();if(n<=0||n>Chunk+65536)throw new InvalidDataException("隔离区块长度异常");
  var cipher=b.ReadBytes(n);if(cipher.Length!=n)throw new EndOfStreamException();
  return ProtectedData.Unprotect(cipher,Encoding.UTF8.GetBytes(tag),DataProtectionScope.CurrentUser);
 }
 static Receipt Header(BinaryReader b,string key){
  var r=C.Parse<Receipt>(EngineHost.Utf8.GetString(ReadBlock(b,key)));
  if(r==null||r.ID!=key||!C.Local(r.Source)||r.Bytes<0||string.IsNullOrEmpty(r.Hash))throw new InvalidDataException("隔离记录不完整");
  return r;
 }
 static void CheckBlocks(BinaryReader b,Receipt r,Stream output,Work w){
  using(var hash=new SHA256Cng()){
   long n=0;
   while(n<r.Bytes){
    w.Check();byte[] plain=ReadBlock(b,r.ID+"-"+n);
    if(plain.Length==0||plain.Length>r.Bytes-n)throw new InvalidDataException("隔离区块异常");
    hash.TransformBlock(plain,0,plain.Length,null,0);output?.Write(plain,0,plain.Length);n+=plain.Length;
   }
   hash.TransformFinalBlock(new byte[0],0,0);
   if(b.BaseStream.Position!=b.BaseStream.Length||BitConverter.ToString(hash.Hash).Replace("-","").ToLowerInvariant()!=r.Hash)
    throw new InvalidDataException("隔离文件核验失败");
  }
 }
 internal static List<Row> Isolated(){
  var rows=new List<Row>();if(!Directory.Exists(Isolation))return rows;
  Files.Guard(Isolation);
  foreach(string path in Directory.EnumerateFiles(Isolation,"*.qvi")){
   string key=Path.GetFileNameWithoutExtension(path);
   if(!Guid.TryParseExact(key,"N",out _))continue;
   try{
    Files.Guard(path);
    using(var b=new BinaryReader(File.OpenRead(path))){
     var r=Header(b,key);
     rows.Add(new Row(Path.GetFileName(r.Source),r.Reason,C.Fmt(r.Bytes),"加密隔离",r.Source,r.When+"  ·  "+r.Hash){Key=key,When=r.When});
    }
   }catch{rows.Add(new Row("无法解密的隔离记录","需复核","","请确认 Windows 账户",path));}
  }
  return rows.OrderByDescending(x=>x.When).ToList();
 }
 internal static void HandleThreat(ThreatHit hit,bool purge,Work w){
  if(C.Admin){DesktopSession.Ordinary(()=>HandleThreat(hit,purge,w));return;}
  var item=hit.File;var opt=C.Opt;
  if(C.SettingsWarning||Files.Normalize(hit.Path)!=hit.Path||C.Under(hit.Path,Path.GetDirectoryName(C.Bin)))throw new IOException("配置或目标路径异常");
  string reason=Files.Protect(item,opt);if(reason!="")throw new IOException(reason);
  using(var fs=Files.Open(item,out var id,true,true)){
   if(id!=hit.Id||LocalScan.FileHash(fs,w)!=hit.Hash)throw new IOException("文件已变化，请重新扫描");
   w.Check();
   if(!purge){
    Files.Guard(Isolation,false);Directory.CreateDirectory(Isolation);Files.Guard(Isolation);
    string key=Guid.NewGuid().ToString("N"),path=Path.Combine(Isolation,key+".qvi");
    var r=new Receipt{ID=key,Source=hit.Path,Hash=hit.Hash,When=C.Now,Reason=hit.Engine,Bytes=fs.Length,Stamp=hit.Stamp};
    bool created=false;
    try{
     using(var data=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
      created=true;
      using(var b=new BinaryWriter(data,Encoding.UTF8,true)){
       WriteBlock(b,EngineHost.Utf8.GetBytes(C.Js(r)),key);
       fs.Position=0;
       var buffer=new byte[Chunk];int n;
       while((n=fs.Read(buffer,0,buffer.Length))>0){
        w.Check();WriteBlock(b,n==Chunk?buffer:buffer.Take(n).ToArray(),key+"-"+(fs.Position-n));
       }
       b.Flush();data.Flush(true);
      }
      data.Position=0;
      using(var reader=new BinaryReader(data,Encoding.UTF8,true)){var saved=Header(reader,key);CheckBlocks(reader,saved,null,w);}
      w.Check();Drop(fs);
     }
    }catch{if(created)Cleanup(path);throw;}
   }else Drop(fs);
  }
  C.Log("本地查杀",purge?"已永久删除":"已加密隔离",hit.Path);
 }
 internal static void FromIsolation(Row row,bool purge,Work w){
  if(C.Admin){DesktopSession.Ordinary(()=>FromIsolation(row,purge,w));return;}
  if(!Guid.TryParseExact(row.Key,"N",out _))throw new IOException("无法核对隔离记录");
  string path=Path.Combine(Isolation,row.Key+".qvi");Files.Guard(path);
  var info=new FileInfo(path);
  using(var fs=Files.Open(new Item{P=path,S=info.Length,Stamp=info.LastWriteTimeUtc.ToFileTimeUtc()},out _,true,true))
  using(var b=new BinaryReader(fs)){
   var r=Header(b,row.Key);if(r.Source!=row.Path)throw new IOException("隔离记录已变化");
   if(!purge){
    string p=Files.Normalize(r.Source);var opt=C.Opt;
    if(C.SettingsWarning||p!=r.Source||C.Under(p,Path.GetDirectoryName(C.Bin))||Files.Protect(new Item{P=p,Cat=6},opt)!="")throw new IOException("恢复位置受保护");
    if(File.Exists(p)||Directory.Exists(p))throw new IOException("原位置已有同名文件");
    long start=fs.Position;CheckBlocks(b,r,null,w);fs.Position=start;
    RestoreParent(p);bool created=false;
    try{
     using(var to=new FileStream(p,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      created=true;CheckBlocks(b,r,to,w);to.Flush(true);
     }
    }catch{if(created)Cleanup(p);throw;}
    File.SetLastWriteTimeUtc(p,DateTime.FromFileTimeUtc(r.Stamp));
   }
   Drop(fs);
  }
  C.Log("本地隔离",purge?"清除隔离副本":"已按确认恢复",row.Path);
 }
}
