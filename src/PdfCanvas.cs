using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;

// A dedicated CPU-backed D3D device keeps document drawing independent of the display adapter.
// All resources are local to one page. The WPF image owns the pixels after Unmap.
internal static class PdfCanvas {
 [StructLayout(LayoutKind.Sequential)]struct Texture {public uint width,height,levels,array,format,samples,quality,usage,bind,cpu,misc;}
 [StructLayout(LayoutKind.Sequential)]struct Box {public float x,y,right,bottom;public uint width,height;public float r,g,b,a;public byte ignoreContrast;}
 [StructLayout(LayoutKind.Sequential)]struct Origin {public int x,y;}
 [StructLayout(LayoutKind.Sequential)]struct Pixels {public IntPtr data;public uint stride,depth;}
 [DllImport("d3d11.dll",ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern int D3D11CreateDevice(IntPtr adapter,uint type,IntPtr software,uint flags,IntPtr levels,uint levelCount,uint version,out IntPtr device,out int level,out IntPtr context);
 [DllImport("Windows.Data.Pdf.dll",ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern int PdfCreateRenderer(IntPtr dxgi,out IntPtr renderer);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int CreateTexture(IntPtr dev,ref Texture desc,IntPtr initial,out IntPtr tex);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int Render(IntPtr renderer,IntPtr page,IntPtr surface,Origin origin,ref Box box);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate void Copy(IntPtr ctx,IntPtr dest,IntPtr src);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int Map(IntPtr ctx,IntPtr tex,uint sub,uint mode,uint flags,out Pixels pixels);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate void Unmap(IntPtr ctx,IntPtr tex,uint sub);
 // Vtable indices follow the Windows SDK headers d3d11.h and windows.data.pdf.interop.h.
 static T Method<T>(IntPtr obj,int slot)where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size));
 static void Verify(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
 static void Release(IntPtr p){if(p!=IntPtr.Zero)Marshal.Release(p);}
 internal static BitmapSource Draw(PdfPage page){
  var sz=page.Size;
  if(!(sz.Width>0&&sz.Height>0&&sz.Height/sz.Width<10))throw new IOException("页面尺寸超出预览范围");
  uint width=1280,height=(uint)Math.Max(1,Math.Round(width*sz.Height/sz.Width));
  IntPtr dev=IntPtr.Zero,context=IntPtr.Zero,dxgi=IntPtr.Zero,renderer=IntPtr.Zero,src=IntPtr.Zero,dest=IntPtr.Zero,surface=IntPtr.Zero,sourcePage=IntPtr.Zero;
  try{
   const uint warp=5,bgraSupport=0x20,version=7,bgra8=87;
   Verify(D3D11CreateDevice(IntPtr.Zero,warp,IntPtr.Zero,bgraSupport,IntPtr.Zero,0,version,out dev,out _,out context));
   var dxDevice=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");Verify(Marshal.QueryInterface(dev,ref dxDevice,out dxgi));
   Verify(PdfCreateRenderer(dxgi,out renderer));
   var desc=new Texture{width=width,height=height,levels=1,array=1,format=bgra8,samples=1,bind=0x28};
   var make=Method<CreateTexture>(dev,5);Verify(make(dev,ref desc,IntPtr.Zero,out src));
   var surfaceId=new Guid("cafcb56c-6ac3-4889-bf47-9e23bbd260ec");Verify(Marshal.QueryInterface(src,ref surfaceId,out surface));
   sourcePage=Marshal.GetIUnknownForObject(page);
   var box=new Box{width=width,height=height,r=1,g=1,b=1,a=1,ignoreContrast=1};
   Verify(Method<Render>(renderer,3)(renderer,sourcePage,surface,new Origin(),ref box));
   desc.usage=3;desc.cpu=0x20000;desc.bind=0;Verify(make(dev,ref desc,IntPtr.Zero,out dest));
   Method<Copy>(context,47)(context,dest,src);
   Verify(Method<Map>(context,14)(context,dest,0,1,0,out var data));
   try{
    var image=BitmapSource.Create((int)width,(int)height,96,96,PixelFormats.Bgra32,null,data.data,checked((int)(data.stride*height)),(int)data.stride);
    image.Freeze();return image;
   }finally{Method<Unmap>(context,15)(context,dest,0);}
  }finally{Release(sourcePage);Release(renderer);Release(surface);Release(dest);Release(src);Release(context);Release(dxgi);Release(dev);}
 }
}
