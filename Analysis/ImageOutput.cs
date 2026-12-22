using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.IO;

// Dimensions are in the user's selected unit. A height of zero requests an adaptive height.
public class ImageSettings {
 public string Format="png";
 public int Dpi=300,Quality=95,Theme;
 public bool Pixels,ScaleWithWidth,WithPng;
 public double Width=152.4,Height;
 internal static readonly string[] Formats={"png","jpg","tif","svg","emf"};
 internal static bool IsVector(string format){return format=="svg"||format=="emf";}
 internal bool NeedsRaster{get{return !Vector||Format=="emf"&&WithPng;}}
 internal bool Vector{get{return IsVector(Format);}}
 internal double Mm(double n){return Pixels?n*25.4/Dpi:n;}
 internal int Px(double n){return (int)Math.Round(Pixels?n:n*Dpi/25.4);}
 internal void Validate(){
  if(!Formats.Contains(Format))throw new Exception("请选择图片格式。");
  if(Dpi<72||Dpi>2400)throw new Exception("请输入 72 到 2400 之间的 DPI。");
  if(!Data.Ok(Width)||!Data.Ok(Height)||Width<=0||Height<0||Width>100000||Height>100000)
   throw new Exception("请输入有效的宽度和高度。");
  if(NeedsRaster)CheckPixels(Px(Width),Height==0?1:Px(Height));
 }
 internal static void CheckPixels(int width,int height){
  if(width<=0||height<=0)throw new Exception("输出尺寸不能小于 1 像素。");
  if(width>32767||height>32767||(long)width*height>80000000)
   throw new Exception("图片过大，请降低 DPI 或尺寸。位图单边最多 32767 像素，总计最多 8000 万像素。");
 }
}
internal sealed class OutputSize {
 internal double WidthMm,HeightMm;
 internal int WidthPx,HeightPx;
 internal bool Reduced;
}

partial class Plot {
 internal static Bitmap OutputPreview(Data data,PanelSpec chart,Span span,IEnumerable<CursorStamp> pins,
  ImageSettings settings,out OutputSize size){
  var paper=new PaperChart(data,chart,span,pins,settings);
  size=paper.Output;
  return paper.Thumbnail();
 }
 internal static string SaveFigure(string file,Data data,PanelSpec chart,Span span,IEnumerable<CursorStamp> pins,ImageSettings settings){
  settings=settings??new ImageSettings();
  var paper=new PaperChart(data,chart,span,pins,settings);
  // Render beside the destination. A failed encoder must leave a previous export intact.
  string temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)),Path.GetRandomFileName());
  try{
   WriteFigure(temp,paper,settings);
   if(File.Exists(file))File.Replace(temp,file,null);
   else File.Move(temp,file);
   if(settings.Format!="emf"||!settings.WithPng)return null;
   // Never replace an unrelated PNG next to an EMF.
   var png=Path.ChangeExtension(file,".png");
   for(int n=2;File.Exists(png);n++)png=Path.ChangeExtension(file,null)+" ("+n+").png";
   using(var bitmap=paper.Png())bitmap.Save(temp,ImageFormat.Png);
   File.Move(temp,png);
   return png;
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static void WriteFigure(string file,PaperChart paper,ImageSettings settings){
  if(settings.Format=="emf"){
   paper.Emf(file);
   using(var image=new Metafile(file)){
    if(image.GetMetafileHeader().Type!=MetafileType.Emf||image.Width<1||image.Height<1)
     throw new InvalidDataException("无法验证 EMF 图形，请尝试导出 SVG 或 PNG。");
   }
   return;
  }
  if(settings.Format=="svg"){paper.Svg(file);return;}
  using(var image=paper.Png()){
   if(settings.Format=="jpg"){
    var encoder=ImageCodecInfo.GetImageEncoders().Single(c=>c.FormatID==ImageFormat.Jpeg.Guid);
    using(var args=new EncoderParameters(1)){
     args.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,(long)settings.Quality);
     image.Save(file,encoder,args);
    }
   }else image.Save(file,settings.Format=="tif"?ImageFormat.Tiff:ImageFormat.Png);
  }
 }
 sealed partial class PaperChart {
  readonly ImageSettings settings;
  internal readonly OutputSize Output=new OutputSize();
  // EMF frames use 0.01 mm. Some viewers rasterize once at the reference size.
  // Use finer coordinates without forcing a huge preview for large paper sizes.
  const int ReferenceMm=1270;
  static int ReferencePixels(float length,int dpi){
   double mm=length/100.0;
   double lastPixel=Math.Max(1,Math.Round(mm*dpi/25.4)-1);
   return (int)Math.Round(lastPixel*ReferenceMm/mm);
  }
  static void SetEmfDevice(Stream stream,Size device){
   stream.Position=0;
   using(var reader=new BinaryReader(stream,System.Text.Encoding.UTF8,true)){
    if(reader.ReadInt32()!=1||reader.ReadInt32()<108)throw new InvalidDataException("无法写入 EMF 文件头。");
    stream.Position=40;
    if(reader.ReadInt32()!=0x464d4520||reader.ReadInt32()!=0x10000||reader.ReadInt32()!=stream.Length)
     throw new InvalidDataException("EMF 文件不完整。");
   }
   using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true)){
    // ENHMETAHEADER.szlDevice, szlMillimeters and szlMicrometers must agree.
    stream.Position=72;
    writer.Write(device.Width);writer.Write(device.Height);
    writer.Write(ReferenceMm);writer.Write(ReferenceMm);
    stream.Position=100;
    writer.Write(ReferenceMm*1000);writer.Write(ReferenceMm*1000);
   }
  }
  public void Emf(string file){
   var frame=new RectangleF(0,0,(float)Math.Round(Output.WidthMm*100),(float)Math.Round(Output.HeightMm*100));
   if(frame.Width<1||frame.Height<1)throw new Exception("EMF 的宽高不能小于 0.01 mm。");
   int dpi=Math.Max(1,Math.Min(600,(int)(4096.0*2540/Math.Max(frame.Width,frame.Height))));
   var device=new Size(ReferencePixels(frame.Width,dpi),ReferencePixels(frame.Height,dpi));
   using(var dot=new Bitmap(1,1))
   using(var reference=Graphics.FromImage(dot)){
    var dc=reference.GetHdc();
    try{
     using(var stream=File.Create(file)){
      using(var emf=new Metafile(stream,dc,frame,MetafileFrameUnit.GdiCompatible,EmfType.EmfOnly))
      using(g=Graphics.FromImage(emf)){
       g.PageUnit=GraphicsUnit.Pixel;
       g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
       g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
       g.ScaleTransform(frame.Width*device.Width/(100.0f*ReferenceMm*W),frame.Height*device.Height/(100.0f*ReferenceMm*height));
       g.FillRectangle(Brushes.White,0,0,W,height);
       Paint();
      }
      SetEmfDevice(stream,device);
     }
    }finally{reference.ReleaseHdc(dc);}
   }
  }
  public Bitmap Thumbnail(){
   double scale=Math.Min(1,Math.Min(1400.0/W,960.0/height));
   return Raster(Math.Max(1,(int)Math.Round(W*scale)),Math.Max(1,(int)Math.Round(height*scale)),96);
  }
  public Bitmap Png(){return Raster(Output.WidthPx,Output.HeightPx,settings.Dpi);}
 }
}
