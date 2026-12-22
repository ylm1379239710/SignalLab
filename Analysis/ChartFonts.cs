using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

public class ChartFont {
 // A saved Family without ChineseFamily is a legacy single-font selection.
 string western,chinese;
 bool choseChinese;
 public string Family{get{return western??"Times New Roman";}set{western=value;}}
 public string ChineseFamily{get{return !choseChinese&&western==null?"宋体":chinese;}set{choseChinese=true;chinese=value;}}
 public double Points=9;
 public bool Bold,Italic;
 internal void Use(ChartFont source){
  ChineseFamily=source.ChineseFamily;
  Family=string.IsNullOrWhiteSpace(source.Family)?"Times New Roman":source.Family;
  Points=Data.Ok(source.Points)?Math.Max(6,Math.Min(28,source.Points)):8;
  Bold=source.Bold;Italic=source.Italic;
 }
 internal ChartFont CloneFont(){var copy=new ChartFont();copy.Use(this);return copy;}
 internal float Pixels(float dpi){return (float)Points*dpi/72f;}
 internal FontStyle Style{get{return (Bold?FontStyle.Bold:FontStyle.Regular)|(Italic?FontStyle.Italic:FontStyle.Regular);}}
 internal Font Face(float pixels,string family=null){
  try{return new Font(family??Family,pixels,Style,GraphicsUnit.Pixel);}
  catch(ArgumentException){return new Font("Microsoft YaHei UI",pixels,Style,GraphicsUnit.Pixel);}
 }
 internal struct Run {
  internal string Text,Family;
  internal Run(string text,string family){Text=text;Family=family;}
 }
 static bool IsChinese(int code){
  return code>=0x2e80&&code<=0x303f||code>=0x3100&&code<=0x31ef||
   code>=0x3400&&code<=0x9fff||code>=0xf900&&code<=0xfaff||
   code>=0xfe30&&code<=0xfe4f||code>=0xff01&&code<=0xff60||
   code>=0x20000&&code<=0x323af||code>=0x2018&&code<=0x201d;
 }
 internal IEnumerable<Run> Runs(string value){
  if(string.IsNullOrEmpty(value))yield break;
  string han=ChineseFamily;
  if(string.IsNullOrWhiteSpace(han)||han==Family){yield return new Run(value,Family);yield break;}
  int start=0;
  string current=null;
  while(start<value.Length&&value[start]<128)start++;
  if(start==value.Length){yield return new Run(value,Family);yield break;}
  start=0;
  var it=System.Globalization.StringInfo.GetTextElementEnumerator(value);
  while(it.MoveNext()){
   int i=it.ElementIndex;
   int code=char.IsSurrogatePair(value,i)?char.ConvertToUtf32(value,i):value[i];
   string next=IsChinese(code)?han:Family;
   if(i>0&&current!=next){yield return new Run(value.Substring(start,i-start),current);start=i;}
   current=next;
  }
  yield return new Run(value.Substring(start),current);
 }
 static StringFormat Format(){
  var fmt=StringFormat.GenericTypographic;
  fmt.FormatFlags|=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces;
  return fmt;
 }
 internal float Measure(Graphics g,string text,float pixels){
  float width=0;
  using(var fmt=Format())
   foreach(var run in Runs(text))using(var face=Face(pixels,run.Family))
    width+=g.MeasureString(run.Text,face,PointF.Empty,fmt).Width;
  return width;
 }
 // Keep a single baseline and the same advances for screen, bitmap and EMF.
 internal void DrawAt(Graphics g,string text,Brush ink,float pixels,float x,float y,int align=0){
  if(align>=0)x-=Measure(g,text,pixels)*(align==0?.5f:1);
  int remaining=text.Length;
  using(var fmt=Format())
   foreach(var run in Runs(text))using(var face=Face(pixels,run.Family)){
    using(var family=face.FontFamily){
     float ascent=pixels*family.GetCellAscent(face.Style)/family.GetEmHeight(face.Style);
     g.DrawString(run.Text,face,ink,x,y+pixels*.34f-ascent,fmt);
    }
    remaining-=run.Text.Length;
    if(remaining>0)x+=g.MeasureString(run.Text,face,PointF.Empty,fmt).Width;
   }
 }
 internal void DrawIn(Graphics g,string text,Color color,float pixels,Rectangle rect,TextFormatFlags align){
  if(rect.Width<=0||rect.Height<=0||string.IsNullOrEmpty(text))return;
  float width=Measure(g,text,pixels);
  if(width>rect.Width){
   int[] starts=System.Globalization.StringInfo.ParseCombiningCharacters(text);
   int lo=0,hi=starts.Length;
   while(hi-lo>1){
    int mid=(lo+hi)/2;
    if(Measure(g,text.Substring(0,starts[mid])+"…",pixels)<=rect.Width)lo=mid;else hi=mid;
   }
   text=text.Substring(0,starts[lo])+"…";width=Measure(g,text,pixels);
   if(width>rect.Width)return;
  }
  float x=rect.Left+(rect.Width-width)*(align==TextFormatFlags.Right?1:align==TextFormatFlags.HorizontalCenter?.5f:0);
  using(var brush=new SolidBrush(color))DrawAt(g,text,brush,pixels,x,rect.Top+rect.Height*.5f,-1);
 }
 internal bool Matches(ChartFont other){
  return Family==other.Family&&ChineseFamily==other.ChineseFamily&&Points==other.Points&&Style==other.Style;
 }
}

public class ChartFonts {
 public ChartFont Title=new ChartFont{Points=9,Bold=true};
 public ChartFont XTitle=new ChartFont{Points=10.5},YTitle=new ChartFont{Points=10.5};
 public ChartFont XTicks=new ChartFont{Points=9},YTicks=new ChartFont{Points=9};
 public ChartFont Cursors=new ChartFont{Points=8},Readings=new ChartFont{Points=9},Notes=new ChartFont{Points=9};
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
 internal void ApplyFontPreset(int index){
  Fonts=new ChartFonts();
  Legend.Use(new ChartFont());
  if(index==1){
   Fonts.XTitle.Points=Fonts.YTitle.Points=10;
   Fonts.Title.Points=10;
  }else if(index==2){
   foreach(var f in Fonts.Parts().Concat(new ChartFont[]{Legend})){
    f.Family="Arial";f.ChineseFamily="微软雅黑";f.Points=7;
   }
   Fonts.Title.Points=Fonts.XTitle.Points=Fonts.YTitle.Points=8;
  }
  foreach(var note in Notes)note.ResetFont(Fonts.Notes);
 }
 internal int FontPreset(){
  var model=new PanelSpec();
  for(int i=0;i<3;i++){
   model.ApplyFontPreset(i);
   if(!Legend.Matches(model.Legend)||!Fonts.Parts().Zip(model.Fonts.Parts(),(a,b)=>a.Matches(b)).All(ok=>ok))continue;
   if(Fonts.PinFonts.Values.Any(f=>!f.Matches(Fonts.Cursors)))continue;
   var mark=new PlotNote{Mark=new SampleMark()};mark.ResetFont(Fonts.Notes);
   if(Notes.All(n=>n.Matches(n.Mark==null?Fonts.Notes:mark)))return i;
  }
  return 3;
 }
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
 sealed class ChartCaption:Label {
  internal ChartFont Lettering;
  protected override void OnPaint(PaintEventArgs e){
   if(Lettering==null){base.OnPaint(e);return;}
   Lettering.DrawIn(e.Graphics,Text,ForeColor,Font.Size,ClientRectangle,TextFormatFlags.Left);
  }
 }
 Font titleFace;
 internal void UpdateTitleFont(){
  var previous=titleFace;
  var header=Spec.Fonts.Title;
  caption.Lettering=header;caption.Invalidate();
  int dpi=SignalLabForm.DpiOf(this);
  var next=header.Face(header.Pixels(dpi));
  // WinForms retains the original Font when assigned an equal font. Keep it alive
  // across repeated layout passes (notably phase and zoom restoration on startup).
  if(previous!=null&&previous.Equals(next)){next.Dispose();return;}
  titleFace=next;
  caption.Font=titleFace;bar.Height=Math.Max(31*dpi/96,titleFace.Height+8*dpi/96);
  if(previous!=null)previous.Dispose();
 }
}
