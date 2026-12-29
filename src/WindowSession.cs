using System;
using System.IO;
using System.Windows;

// One slot per open window. Never serialize paths, selections, commands or process IDs.
internal sealed class WindowSession:IDisposable{
 FileStream lease;
 string state;
 int saved=-1;
 internal int Open(int count){
  for(int i=0;i<32;i++){
   try{
    string key="window-"+i;
    lease=new FileStream(C.Data(key+".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    state=C.Data(key+".state");
    if(File.Exists(state)&&new FileInfo(state).Length<=4&&
       (File.GetAttributes(state)&FileAttributes.ReparsePoint)==0&&
       int.TryParse(File.ReadAllText(state),out var old)&&old>=0&&old<count)return old;
    return -1;
   }catch(IOException){if(lease!=null)return -1;}
   catch{return -1;}
  }
  return -1;
 }
 internal void Save(int page){
  if(state==null||saved==page)return;
  try{C.Write(state,page.ToString());saved=page;}catch{}
 }
 public void Dispose(){
  Save(-1);state=null;lease?.Dispose();lease=null;
 }
}
public partial class Shell{
 bool tracked,sessionEnding;
 int resumePage=-1;
 WindowSession session;
 internal void TrackSession(Application app){
  tracked=true;
  app.SessionEnding+=(s,e)=>sessionEnding=true;
  Loaded+=(s,e)=>{
   if(session!=null)return;
   session=new WindowSession();resumePage=session.Open(pages.Length);RememberPage();
   if(resumePage<0)return;
   string note="上次窗口未正常关闭  ·  "+pages[resumePage];
   C.Log("会话记录",note,"原因未知。没有自动重试任何操作。",true);
   Status(note+"，可在「恢复与记录」返回该页面。",true);
  };
  Closed+=(s,e)=>session?.Dispose();
 }
 void RememberPage()=>session?.Save(page);
 bool ConfirmClose()=>Dialog("关闭清晏界面？",
  (Resident.Running?"后台守护会继续运行。需要停止计划任务和监测时，可从托盘右键退出。":"当前没有检测到后台守护。")+
  "\n\n本次未保存的勾选将丢失。可在偏好设置关闭退出确认。","关闭界面");
 bool AllowTrayExit()=>!opt.ConfirmExit||!Resident.Running||
  Dialog("退出后台守护？","计划任务和弹窗监测将暂停。Windows 自身的安全设置保持不变。","退出后台");
}
