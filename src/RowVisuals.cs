using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Globalization;

public partial class Shell{
 // Pull the small native resource only for realized rows. Never execute a registered command.
 public sealed class SmallIcon:Image{
  static readonly Dictionary<string,ImageSource> cache=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
  static readonly Dictionary<string,Task<ImageSource>> loading=new Dictionary<string,Task<ImageSource>>(StringComparer.OrdinalIgnoreCase);
  static readonly SemaphoreSlim slots=new SemaphoreSlim(2);
  [DllImport("shell32.dll",CharSet=CharSet.Unicode,EntryPoint="ExtractIconExW",ExactSpelling=true)]
  static extern uint Extract(string file,int index,IntPtr large,out IntPtr small,uint count);
  [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
  static ImageSource Read(string file){
   IntPtr handle=IntPtr.Zero;
   try{
    if(!C.Local(file)||new DriveInfo(Path.GetPathRoot(file)).DriveType!=DriveType.Fixed)return null;
    if((File.GetAttributes(file)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)return null;
    Files.Guard(file);
    if(Extract(file,0,IntPtr.Zero,out handle,1)!=1||handle==IntPtr.Zero)return null;
    var bitmap=Imaging.CreateBitmapSourceFromHIcon(handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());bitmap.Freeze();return bitmap;
   }catch{return null;}finally{if(handle!=IntPtr.Zero)DestroyIcon(handle);}
  }
  public SmallIcon(){
   RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
   DataContextChanged+=(s,e)=>RenderIcon();Loaded+=(s,e)=>RenderIcon();
  }
  static readonly ImageSource fallback=(ImageSource)new Symbol().Convert(new Row{Path="app.exe"},null,null,null);
  async void RenderIcon(){
   Source=fallback;
   if(!IsLoaded||!(DataContext is Row row))return;
   if(row is AppFolder){Source=(ImageSource)new Symbol().Convert(new BrowserRow{Folder=true},null,null,null);return;}
   var path=string.IsNullOrEmpty(row.DisplayExe)?row.Path:row.DisplayExe;
   if(string.IsNullOrWhiteSpace(path)||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||!C.Local(path))return;
   if(cache.TryGetValue(path,out var image)){Source=image??fallback;return;}
   if(!loading.TryGetValue(path,out var pending)){
    if(loading.Count>=48)return;
    pending=Fetch(path);loading[path]=pending;
   }
   try{
    image=await pending;
    if(IsLoaded&&DataContext==row)Source=image??fallback;
   }finally{loading.Remove(path);}
  }
  static async Task<ImageSource> Fetch(string path){
   await slots.WaitAsync();
   try{
    var image=await Task.Run(()=>Read(path));
    if(cache.Count>=384)cache.Remove(cache.Keys.First());
    cache[path]=image;return image;
   }finally{slots.Release();}
  }
 }
 sealed class InstalledDate:IValueConverter{
  public object Convert(object value,Type t,object p,CultureInfo culture){
   var s=value as string;
   return string.IsNullOrWhiteSpace(s)?"—":DateTime.TryParseExact(s,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)?date.ToString("yyyy-MM-dd"):s;
  }
  public object ConvertBack(object v,Type type,object p,CultureInfo c)=>Binding.DoNothing;
 }
 long largestWorkingSet=1;
 public sealed class LoadBar:FrameworkElement{
  public LoadBar(){DataContextChanged+=(s,e)=>InvalidateVisual();}
  protected override void OnRender(DrawingContext context){
   if(!(DataContext is Row r)||ActualWidth<1)return;
   bool memory=(string)Tag=="When";
   var shell=Window.GetWindow(this) as Shell;
   double fraction=memory?r.Size/(double)Math.Max(1L,shell?.largestWorkingSet??1L):r.Cpu/100;
   if(fraction<=0)return;
   double width=Math.Max(2,ActualWidth*Math.Min(1,fraction));
   context.DrawRoundedRectangle((Brush)FindResource(memory?"accentSoft":"teal"),null,new Rect(0,ActualHeight-3,width,2),1,1);
  }
 }
 DataGridColumn Meter(string title,string key,double width,Style style){
  var grid=new FrameworkElementFactory(typeof(Grid));
  var track=new FrameworkElementFactory(typeof(LoadBar));track.SetValue(FrameworkElement.HeightProperty,31d);track.SetValue(FrameworkElement.TagProperty,key);grid.AppendChild(track);
  var name=new FrameworkElementFactory(typeof(TextBlock));name.SetValue(FrameworkElement.StyleProperty,style);name.SetBinding(TextBlock.TextProperty,new Binding(key));name.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);grid.AppendChild(name);
  return new DataGridTemplateColumn{Header=title,CellTemplate=new DataTemplate{VisualTree=grid},SortMemberPath=key,CanUserSort=true,Width=new DataGridLength(width,DataGridLengthUnitType.Star)};
 }
}

