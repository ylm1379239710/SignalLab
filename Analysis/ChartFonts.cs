using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;

public class ChartFont {
 public string Family="Microsoft YaHei UI";
 public double Points=8;
 public bool Bold,Italic;
 internal void Use(ChartFont source){
  Family=string.IsNullOrWhiteSpace(source.Family)?"Microsoft YaHei UI":source.Family;
  Points=Data.Ok(source.Points)?Math.Max(6,Math.Min(28,source.Points)):8;
  Bold=source.Bold;Italic=source.Italic;
 }
 internal ChartFont CloneFont(){var copy=new ChartFont();copy.Use(this);return copy;}
 internal float Pixels(float dpi){return (float)Points*dpi/72f;}
 internal FontStyle Style{get{return (Bold?FontStyle.Bold:FontStyle.Regular)|(Italic?FontStyle.Italic:FontStyle.Regular);}}
 internal Font Face(float pixels){
  try{return new Font(Family,pixels,Style,GraphicsUnit.Pixel);}
  catch(ArgumentException){return new Font("Microsoft YaHei UI",pixels,Style,GraphicsUnit.Pixel);}
 }
 internal float Measure(Graphics g,string text,float pixels){
  using(var f=Face(pixels))return g.MeasureString(text,f).Width;
 }
}

public class ChartFonts {
 public ChartFont Title=new ChartFont{Points=9,Bold=true};
 public ChartFont XTitle=new ChartFont{Points=8.5},YTitle=new ChartFont{Points=8.5};
 public ChartFont XTicks=new ChartFont{Points=7},YTicks=new ChartFont{Points=7};
 public ChartFont Cursors=new ChartFont{Points=7.5},Readings=new ChartFont{Points=9},Notes=new ChartFont{Points=9};
 public Dictionary<string,ChartFont> PinFonts=new Dictionary<string,ChartFont>();
 internal ChartFont ForPin(string key){
  ChartFont result;
  return PinFonts.TryGetValue(key,out result)?result:Cursors;
 }
 internal IEnumerable<ChartFont> Parts(){
  return new[]{Title,XTitle,YTitle,XTicks,YTicks,Cursors,Readings,Notes}.Concat(PinFonts.Values);
 }
 internal ChartFonts Copy(){
  var target=new ChartFonts();
  var src=new[]{Title,XTitle,YTitle,XTicks,YTicks,Cursors,Readings,Notes};
  int i=0;
  foreach(var f in target.Parts()){if(src[i]!=null)f.Use(src[i]);i++;}
  if(PinFonts!=null)foreach(var item in PinFonts)if(item.Value!=null)target.PinFonts[item.Key]=item.Value.CloneFont();
  return target;
 }
}

public partial class PanelSpec {
 public ChartFonts Fonts=new ChartFonts();
}

partial class Scope {
 readonly Dictionary<ChartFont,Font> uiFonts=new Dictionary<ChartFont,Font>();
 float screenDpi=96;
 void ClearFaces(){
  foreach(var face in uiFonts.Values)face.Dispose();
  uiFonts.Clear();
 }
 Font ScreenFace(ChartFont style){
  Font face;
  if(!uiFonts.TryGetValue(style,out face)){
   face=style.Face(Math.Min(style.Pixels(screenDpi),Math.Max(11,Height*.115f)));
   uiFonts.Add(style,face);
  }
  return face;
 }
 Font ReadFace{get{return ScreenFace(Chart.Fonts.Readings);}}
 int TagHeight{
  get{
   int h=ScreenFace(Chart.Fonts.Cursors).Height;
   foreach(var f in Chart.Fonts.PinFonts.Values)h=Math.Max(h,ScreenFace(f).Height);
   return h+2;
  }
 }
}
partial class ViewCard {
 Font titleFace;
 internal void UpdateTitleFont(){
  var previous=titleFace;
  var header=Spec.Fonts.Title;
  int dpi=SignalLabForm.DpiOf(this);
  var next=header.Face(header.Pixels(dpi));
  // WinForms retains the original Font when assigned an equal font. Keep it alive
  // across repeated layout passes (notably phase and zoom restoration on startup).
  if(previous!=null&&previous.Equals(next)){next.Dispose();return;}
  titleFace=next;
  caption.Font=titleFace;bar.Height=Math.Max(31*dpi/96,titleFace.Height+8*dpi/96);
  foreach(var button in new[]{legendHome,readingsButton,zoomInButton,zoomOutButton,resetButton,sizeButton,deleteButton})
   button.Width=(button==legendHome?74:button==readingsButton?77:27)*dpi/96;
  if(previous!=null)previous.Dispose();
 }
}
