using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;

// Offsets scale with the plot area. A negative Y keeps the label above the plot.
public class PinLabelPosition {
 public double DX,Y;
 internal float Center(float x,float width){return x+(float)(DX*width);}
}

class MeasurePin {
 static readonly Color[] Swatches={Color.FromArgb(172,53,137),Color.FromArgb(0,126,117),Color.FromArgb(110,80,204),
  Color.FromArgb(178,85,8),Color.FromArgb(45,112,178),Color.FromArgb(166,51,51),Color.FromArgb(85,125,20)};
 public readonly int Id;
 public int Index;
 public string Caption="";
 public bool HideTime,HideName;
 public StrokeStyle Style=new StrokeStyle();
 public PinLabelPosition Placement(PanelSpec chart){
  PinLabelPosition pos;
  if(!chart.PinLabels.TryGetValue(Name,out pos)||pos==null||!Data.Ok(pos.DX)||!Data.Ok(pos.Y))return null;
  return pos;
 }
 public string TagText{get{return string.IsNullOrEmpty(Caption)?Name:Name+"  "+Caption;}}
 // Use the same exact sample match for template replay and batch figures.
 public static IEnumerable<MeasurePin> Resolve(Data d,IEnumerable<CursorStamp> stamps,Action<MeasurePin,CursorStamp> restored=null){
  if(stamps==null)yield break;
  var ids=new HashSet<int>();var samples=new HashSet<int>();
  foreach(var stamp in stamps){
   if(stamp==null||stamp.Id<0||stamp.Id==int.MaxValue||!Data.Ok(stamp.Time))continue;
   int i=Array.BinarySearch(d.T,stamp.Time);
   if(i<0||ids.Contains(stamp.Id)||!samples.Add(i))continue;
   ids.Add(stamp.Id);
   var pin=new MeasurePin(stamp.Id,i){Caption=stamp.Caption??"",HideTime=stamp.HideTime,
    HideName=stamp.HideName,Style=stamp.Style==null?new StrokeStyle():stamp.Style.Copy()};
   if(restored!=null)restored(pin,stamp);
   yield return pin;
  }
 }
 public string Name {
  get{
   string result="";
   for(int n=Id+1;n>0;n=(n-1)/26)result=(char)('A'+(n-1)%26)+result;
   return result;
  }
 }
 public Color Color {get{return Style.Ink.HasValue?Color.FromArgb(255,Color.FromArgb(Style.Ink.Value)):Swatches[Id%Swatches.Length];}}
 public bool Light{get{var c=Color;return c.R*299+c.G*587+c.B*114>153000;}}
 public Color ReadableInk{get{return Light?Plot.AxisInk:Color;}}
 public MeasurePin(int id,int index){Id=id;Index=index;}
}

partial class TimeView {
 public readonly List<MeasurePin> Pins=new List<MeasurePin>();
 public MeasurePin ActivePin,Reference;
 public bool Placing,Marking;
 public event Action PinsChanged;
 public Action<Control,Point,MeasurePin> ShowPinMenu;
 public Action<MeasurePin> EditPin,PinRemoved,InitializePin;
 public Action StopForNote;
 public void NotifyPins(){if(PinsChanged!=null)PinsChanged();}
 public MeasurePin AddPin(int index){
  if(Data==null||index<0||index>=Data.T.Length)return null;
  var pin=Pins.FirstOrDefault(p=>p.Index==index);
  if(pin==null){
   int id=0;
   var used=new HashSet<int>(Pins.Select(p=>p.Id));
   while(used.Contains(id))id++;
   pin=new MeasurePin(id,index);if(InitializePin!=null)InitializePin(pin);Pins.Add(pin);
  }
  ActivePin=pin;if(Reference==null)Reference=pin;
  NotifyPins();return pin;
 }
 public void MovePin(MeasurePin pin,int index){
  if(index==pin.Index||!Pins.Contains(pin)||index<Span.Start||index>Span.End||Pins.Any(p=>p!=pin&&p.Index==index))return;
  pin.Index=index;ActivePin=pin;NotifyPins();
 }
 public void SelectPin(MeasurePin pin){
  if(!Pins.Contains(pin))return;
  ActivePin=pin;NotifyPins();
 }
 public void SetReference(MeasurePin pin){
  if(!Pins.Contains(pin))return;
  Reference=pin;
  if(ActivePin==pin)ActivePin=Pins.LastOrDefault(p=>p!=pin)??pin;
  NotifyPins();
 }
 public void RemovePin(MeasurePin pin){
  if(!Pins.Remove(pin))return;
  if(PinRemoved!=null)PinRemoved(pin);
  if(Reference==pin)Reference=Pins.FirstOrDefault();
  if(ActivePin==pin||ActivePin==Reference)ActivePin=Pins.LastOrDefault(p=>p!=Reference)??Reference;
  NotifyPins();
 }
 public void ClearPins(bool replacingData=false){
  if(!replacingData&&PinRemoved!=null)foreach(var pin in Pins)PinRemoved(pin);
  Pins.Clear();ActivePin=Reference=null;Placing=Marking=false;NotifyPins();
 }
 public double Delta(double[] series){
  if(Reference==null||ActivePin==null)return double.NaN;
  return series[ActivePin.Index]-series[Reference.Index];
 }
}

partial class Scope {
 MeasurePin held;
 MeasurePin movingLabel;
 Point grabLabel;
 bool reservedPinSpace;
 void PinsUpdated(){
  cellWidth=0;
  if(reservedPinSpace!=(Clock.Pins.Count!=0))RefreshLayer();
  else Invalidate();
 }
 readonly Dictionary<MeasurePin,Rectangle> tags=new Dictionary<MeasurePin,Rectangle>();
 bool PinVisible(MeasurePin pin){
  int i=pin.Index;
  return i>=Clock.Span.Start&&i<=Clock.Span.End&&D.T[i]>=Clock.Left&&D.T[i]<=Clock.Right;
 }
 void PaintPins(Graphics g){
  tags.Clear();
  if(Clock.Pins.Count==0)return;
  var axis=X;
  var tops=new Dictionary<MeasurePin,int>();
  foreach(var pin in Clock.Pins){
   if(!PinVisible(pin))continue;
   int i=pin.Index;double x=axis[i];
   if(!Data.Ok(x)||x<x0||x>x1)continue;
   int px=(int)Math.Round(PX(x));
   if(!XY){
    using(var line=Plot.SeriesPen(pin.Color,pin.Style.Pixels(g.DpiX),pin.Style.Pattern))
     g.DrawLine(line,px,box.Top,px,box.Bottom);
   }
   int top=box.Bottom+1;
   using(var ring=new Pen(pin.Color,pin==Clock.ActivePin?2:1.4f)){
    foreach(string key in visible){
     double y=D.Get(key)[i];if(!Data.Ok(y)||y<y0||y>y1)continue;
     int py=(int)Math.Round(PY(y));top=Math.Min(top,py);
     g.FillEllipse(Brushes.White,px-4,py-4,8,8);
     g.DrawEllipse(ring,px-4,py-4,8,8);
    }
   }
   if(!XY||top<=box.Bottom)tops[pin]=top;
  }
  var placed=new List<RectangleF>();
  // Reserve manual positions first. Automatic labels avoid them if space permits.
  foreach(var pin in tops.Keys.OrderBy(p=>p.Placement(Chart)==null)){
   var pos=pin.Placement(Chart);
   var face=ScreenFace(Chart.Fonts.ForPin(pin.Name));
   int h=face.Height+1,w=Math.Min(box.Width,Math.Max(22,(int)Math.Ceiling(Chart.Fonts.ForPin(pin.Name).Measure(g,pin.TagText,face.Size))+8));
   float x=PX(axis[pin.Index]);
   int cx=(int)Math.Round(pos==null?x:pos.Center(x,box.Width));
   int ty=Height>185?box.Top-h:box.Top;
   if(pos!=null&&pos.Y>=0)ty=Math.Max(box.Top,Math.Min(box.Bottom-h,box.Top+(int)Math.Round(pos.Y*box.Height)-h/2));
   else if(XY&&pos==null)ty=Math.Max(box.Top,tops[pin]-h-6);
   var tag=new Rectangle(Math.Max(box.Left,Math.Min(box.Right-w,cx-w/2)),ty,w,h);
   if(pos==null)while(tag.Bottom+h+2<=box.Bottom&&tags.Values.Any(other=>other.IntersectsWith(tag)))tag.Y+=h+2;
   if(pos!=null&&pos.Y>=0&&pin!=movingLabel)tag=Rectangle.Round(Plot.FitLabel(tag,box,placed,2));
   placed.Add(tag);tags[pin]=tag;
  }
  foreach(var pair in tags.Reverse()){
   var pin=pair.Key;var tag=pair.Value;
   using(var brush=new SolidBrush(pin.Color))g.FillRectangle(brush,tag);
   if(pin.Light)g.DrawRectangle(Pens.SlateGray,tag);
   Label(g,pin.TagText,pin.Light?Plot.AxisInk:Color.White,tag,TextFormatFlags.HorizontalCenter,Chart.Fonts.ForPin(pin.Name));
  }
 }
 bool OnTag(MeasurePin pin,Point p){
  Rectangle tag;
  return tags.TryGetValue(pin,out tag)&&tag.Contains(p);
 }
 void MoveLabel(Point mouse){
  if(NearStart(mouse)&&!panned)return;
  panned=true;
  double x=mouse.X-grabLabel.X,y=mouse.Y-grabLabel.Y;
  double dx=(Math.Max(box.Left,Math.Min(box.Right,x))-PX(X[movingLabel.Index]))/box.Width;
  Chart.PinLabels[movingLabel.Name]=new PinLabelPosition{DX=dx,Y=y<box.Top?-1:Math.Min(1,(y-box.Top)/box.Height)};
  Invalidate();
 }
 MeasurePin HitPin(Point p){
  if(Clock.Pins.Count==0||box.IsEmpty)return null;
  foreach(var hit in tags)if(hit.Value.Contains(p)&&Clock.Pins.Contains(hit.Key)&&PinVisible(hit.Key))return hit.Key;
  MeasurePin closest=null;double best=6;
  foreach(var pin in Clock.Pins){
   if(!PinVisible(pin))continue;
   if(p.X<box.Left||p.X>box.Right||p.Y<box.Top||p.Y>box.Bottom)continue;
   double x=X[pin.Index];
   if(!Data.Ok(x)||x<x0||x>x1)continue;
   double dx=Math.Abs(PX(x)-p.X);
   if(dx>=best)continue;
   if(XY&&!visible.Any(k=>{double y=D.Get(k)[pin.Index];return Data.Ok(y)&&y>=y0&&y<=y1&&Math.Abs(PY(y)-p.Y)<7;}))continue;
   best=dx;closest=pin;
  }
  return closest;
 }
 bool HandlePin(MouseEventArgs e,bool shift){
  if(ActivateView==null||box.IsEmpty)return false;
  var pin=HitPin(e.Location);
  if(pin!=null&&e.Button==MouseButtons.Right){
   Clock.SelectPin(pin);
   if(Clock.ShowPinMenu!=null)Clock.ShowPinMenu(this,e.Location,pin);
   return true;
  }
  if(e.Button!=MouseButtons.Left)return false;
  if(pin!=null&&!shift){
   Clock.SelectPin(pin);
   if(e.Clicks==2&&Clock.EditPin!=null){Clock.EditPin(pin);return true;}
   Rectangle tag;
   if(tags.TryGetValue(pin,out tag)&&tag.Contains(e.Location)){
    movingLabel=pin;down=e.Location;panned=false;
    grabLabel=new Point(e.X-tag.Left-tag.Width/2,e.Y-tag.Top-tag.Height/2);
   }else held=pin;
   Capture=true;return true;
  }
  if((shift||Clock.Placing)&&e.X>=box.Left&&e.X<=box.Right&&e.Y>=box.Top&&e.Y<=box.Bottom){
   int index=Find(e.Location);
   if(index>=0)Clock.AddPin(index);
   return true;
  }
  return false;
 }
}
