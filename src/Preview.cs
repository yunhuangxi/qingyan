using System;
using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Collections.Generic;
using Windows.Data.Pdf;
using Windows.Storage.Streams;

public static class Inspector{
 static bool Is(string ext,string values)=>values.Contains("|"+ext+"|");
 public static bool Picture(string ext)=>Is(ext,"|.png|.jpeg|.jpg|.bmp|.gif|.tiff|.tif|.ico|.webp|");
 public static bool Media(string ext)=>Is(ext,"|.mp3|.wav|.mp4|.wmv|.wma|.mov|.m4a|.avi|");
 public static BitmapSource Bitmap(Stream stream){
  var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=1500;
  b.StreamSource=stream;b.EndInit();b.Freeze();return b;
 }
 public static Task<Tuple<BitmapSource,int>> Pdf(string file,int number)=>Task.Run(()=>RenderPage(file,number));
 static async Task<Tuple<BitmapSource,int>> RenderPage(string file,int number){
  Files.Guard(file);
  {
   var local=await Windows.Storage.StorageFile.GetFileFromPathAsync(file);
   var doc=await PdfDocument.LoadFromFileAsync(local);try{
   using(var page=doc.GetPage((uint)number))return Tuple.Create(PdfCanvas.Draw(page),(int)doc.PageCount);
   }finally{if(System.Runtime.InteropServices.Marshal.IsComObject(doc))System.Runtime.InteropServices.Marshal.FinalReleaseComObject(doc);}
  }
 }
 public static string Read(string p){
  Files.Guard(p);
  if(Directory.Exists(p)){var rows=Files.Browse(p,new Work());
   return "包含 "+rows.Count.ToString("N0")+" 个直属项目\n\n"+string.Join("\n",rows.Take(500).Select(z=>(z.Folder?"▸   ":z.Value+"    ")+z.Name))+(rows.Count>500?"\n… 仅预览前 500 项":"");}
  string ext=Files.Ext(p);
  using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   if(Is(ext,"|.zip|.docx|.xlsx|.pptx|.jar|.apk|.odt|.epub|")){
    using(var a=new ZipArchive(f,ZipArchiveMode.Read)){
     if(Is(ext,"|.docx|.pptx|.xlsx|.odt|")){
      var b=new StringBuilder();long remaining=8L<<20;
      foreach(var x in a.Entries.Where(z=>z.FullName=="word/document.xml"||z.FullName=="xl/sharedStrings.xml"||z.FullName.StartsWith("xl/worksheets/sheet")||z.FullName.StartsWith("ppt/slides/slide")||z.FullName=="content.xml").Take(30)){
       if(x.Length>remaining||b.Length>128000)break;remaining-=x.Length;
       using(var input=x.Open())using(var reader=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8388608})){
        while(reader.Read()&&b.Length<128000){
         if(reader.NodeType==XmlNodeType.Text)b.Append(reader.Value);
         if(reader.NodeType==XmlNodeType.EndElement){var tag=reader.LocalName;if(tag=="p"||tag=="row"||tag=="si")b.AppendLine();if(tag=="c"||tag=="tc")b.Append("    ");}
        }}b.AppendLine();
      }
      if(b.Length>0)return "文档内容摘录    ·    忽略样式、公式排版及图片\n\n"+b;
     }
     return "压缩包    ·    "+a.Entries.Count.ToString("N0")+" 项\n\n"+string.Join("\n",a.Entries.Take(700).Select(x=>C.Fmt(x.Length)+"    "+x.FullName));
    }
   }
   var bytes=new byte[(int)Math.Min(262144,f.Length)];int size=f.Read(bytes,0,bytes.Length);
   if(size==0)return "空文件";
   bool wide=size>=2&&(bytes[0]==255&&bytes[1]==254||bytes[0]==254&&bytes[1]==255);
   if(!wide&&(bytes.Take(2048).Any(x=>x==0)||Is(ext,"|.exe|.dll|.dat|.bin|.rar|.7z|"))){
    return "二进制文件    ·    前 512 字节\n\n"+string.Join("\n",Enumerable.Range(0,Math.Min(32,(size+15)/16)).Select(i=>(i*16).ToString("X8")+"   "+BitConverter.ToString(bytes,i*16,Math.Min(size-i*16,16)).Replace("-"," ")));
   }
   string data;try{using(var r=new StreamReader(new MemoryStream(bytes),new UTF8Encoding(false,true),true))data=r.ReadToEnd();}
   catch(DecoderFallbackException){data=Encoding.GetEncoding(936).GetString(bytes);}
   return data+(f.Length>size?"\n\n… 已截取前 256 KiB":"");
  }
 }
}
public partial class Shell{
 void OpenSelected(){
  var z=Selected();if(z is ReviewRow rr&&rr.Branch.Targets.Count!=1||z is AI.Area area&&area.TopFiles){Details();return;}
  if(!C.Local(z.Path))throw new IOException("没有可打开的路径。");
  if(Directory.Exists(z.Path)){Visit(z.Path);return;}
  OpenLocal(z.Path);
 }
 void OpenLocal(string p){
  Files.Guard(p);if(!File.Exists(p))throw new IOException("文件已移动或已被删除。");
  if("|.exe|.msi|.bat|.cmd|.ps1|.com|.js|.vbs|.lnk|.url|.reg|.hta|.scr|.wsf|.msc|.cpl|".Contains("|"+Files.Ext(p)+"|")&&!Dialog("打开可执行内容",p+"\n\n此操作可能运行程序或修改设置。请确认来源可信。","继续打开"))return;
  if(C.Admin)C.Launch(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),C.Quote(p));
  else C.Launch(p);
 }
 void PreviewSelected(){
  var row=Selected();if(!C.Local(row.Path)){Details();return;}
  if(row is BrowserRow b&&b.Folder&&row.Path.Length<=3){Visit(row.Path);return;}
  var p=row.Path;Files.Guard(p);
  var win=Floating("快速预览",Math.Min(960,Math.Max(640,ActualWidth-130)));
  win.SizeToContent=SizeToContent.Manual;win.Height=Math.Min(730,Math.Max(430,ActualHeight-84));
  var frame=new DockPanel();var head=new DockPanel{Margin=M(0,0,0,12),Background=Brushes.Transparent};DragDialog(head,win);
  Place(head,Btn("关闭   Esc",()=>win.Close(),2),Dock.Right);
  Place(head,Btn("打开",()=>{win.Close();Safe(OpenSelected);},1),Dock.Right);
  head.Children.Add(T(row.Name,18,"ink"));Place(frame,head,Dock.Top);
  var path=T(p,12,"sub",false,true);path.ToolTip=p;path.Margin=M(0,13);Place(frame,path,Dock.Bottom);
  var box=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
  box.Content=T("读取预览…",14,"sub");string ext=Files.Ext(p);int number=0;bool rendering=false;
  var pg=T("1");var prevBtn=Btn("上一页",()=>{},2);var nextBtn=Btn("下一页",()=>{},2);
  if(ext==".pdf")Place(frame,H(prevBtn,pg,nextBtn),Dock.Bottom);
  frame.Children.Add(box);win.Content=Box(frame,20);MediaElement media=null;
  void show(string text){box.Content=new TextBox{Text=text,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalContentAlignment=VerticalAlignment.Top,FontFamily=mono,FontSize=14,Padding=M(8,7,8,7)};}
  async Task render(){
   if(rendering)return;rendering=true;
   try{
    if(Directory.Exists(p)){show(await Task.Run(()=>Inspector.Read(p)));return;}
    if(Inspector.Picture(ext)||ext==".pdf"){
     BitmapSource bitmap;
     if(ext==".pdf"){var result=await Inspector.Pdf(p,number);bitmap=result.Item1;prevBtn.IsEnabled=number>0;nextBtn.IsEnabled=number+1<result.Item2;pg.Text=(number+1)+" / "+result.Item2;}
     else bitmap=await Task.Run(()=>{using(var f=File.OpenRead(p)){var d=BitmapDecoder.Create(f,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);var first=d.Frames[0];
      if((long)first.PixelWidth*first.PixelHeight>100000000||first.PixelHeight>first.PixelWidth*14)throw new IOException("图片尺寸超出预览范围");f.Position=0;return Inspector.Bitmap(f);}});
     var pic=new Image{Source=bitmap,Stretch=Stretch.Uniform,Cursor=Cursors.Hand,ToolTip="单击放大或缩小"};
     var scroll=new ScrollViewer{Content=pic,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
     pic.MaxWidth=win.Width-58;pic.MaxHeight=win.Height-185;
     pic.MouseLeftButtonDown+=(s,e)=>{bool fit=pic.MaxWidth<win.Width;pic.MaxHeight=fit?double.PositiveInfinity:win.Height-185;pic.MaxWidth=fit?double.PositiveInfinity:win.Width-58;};
     box.Content=scroll;
    }else if(Inspector.Media(ext)){
     media=new MediaElement{Source=new Uri(p),LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,Stretch=Stretch.Uniform};
     var player=new DockPanel();Place(player,H(Btn("播放",()=>media.Play(),3),Btn("暂停",()=>media.Pause()),Btn("重播",()=>{media.Position=TimeSpan.Zero;media.Play();})),Dock.Bottom);player.Children.Add(media);
     media.MediaFailed+=(s,e)=>show("系统无法解码此媒体。可以用默认应用打开。");box.Content=player;media.Play();
    }else show(await Task.Run(()=>Inspector.Read(p)));
   }catch(Exception ex){show("此内容无法在当前窗口预览。\n\n"+C.Human(ex));}finally{rendering=false;}
  }
  prevBtn.Click+=async(s,e)=>{if(!rendering&&number>0){number--;await render();}};nextBtn.Click+=async(s,e)=>{if(!rendering&&pg.Text!="1"){number++;await render();}};
  win.Loaded+=async(s,e)=>await render();win.Closed+=(s,e)=>{if(media!=null)media.Close();};
  win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Space)win.Close();};win.ShowDialog();
 }
 void DragDialog(FrameworkElement el,Window w){el.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)C.Safe(()=>{w.DragMove();return true;});};}
}
