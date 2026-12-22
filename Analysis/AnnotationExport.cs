using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

partial class Plot {
 // Keep the stored anchor. Displace only the rendered label if the chosen type size causes a collision.
 internal static RectangleF FitLabel(RectangleF wanted,RectangleF area,List<RectangleF> used,float gap){
  if(!used.Any(r=>r.IntersectsWith(wanted)))return wanted;
  RectangleF result=wanted;
  float best=float.PositiveInfinity;
  Action<float,float> tryAt=(x,y)=>{
   // Keep time associations legible even at large type sizes.
   if(Math.Abs(x-wanted.X)>area.Width*.12f)return;
   float cost=3*Math.Abs(x-wanted.X)+Math.Abs(y-wanted.Y);
   if(cost>=best)return;
   var candidate=new RectangleF(x,y,wanted.Width,wanted.Height);
   if(!area.Contains(candidate)||used.Any(r=>r.IntersectsWith(candidate)))return;
   best=cost;result=candidate;
  };
  foreach(var r in used){
   tryAt(r.Right+gap,wanted.Y);tryAt(r.Left-gap-wanted.Width,wanted.Y);
   tryAt(wanted.X,r.Bottom+gap);tryAt(wanted.X,r.Top-gap-wanted.Height);
  }
  return result;
 }
 sealed partial class PaperChart {
  sealed class PinLabel {
   public MeasurePin Pin;
   public ChartFont Font;
   public string Text;
   public float X,Center,Width,Y;
   public int Row;
  }
  readonly List<PinLabel> labels=new List<PinLabel>();
  int rowHeight=45;
  int LayoutPins(Graphics m,IEnumerable<CursorStamp> stamps){
   if(stamps==null||chart.OmitPins||!valid)return 0;
   bool xy=!string.IsNullOrEmpty(chart.X);
   foreach(var pin in MeasurePin.Resolve(data,stamps)){
    int i=pin.Index;
    if(i<range.Start||i>range.End||!Data.Ok(axis[i]))continue;
    if(xy&&!keys.Any(k=>Data.Ok(data.Get(k)[i])))continue;
    if(settings.Theme==1||settings.Theme!=2&&!pin.Style.Ink.HasValue)
     pin.Style.Ink=Color.FromArgb(83,99,116).ToArgb();
    float x=PX(axis[i]);
    string text=chart.CaptionOnly||pin.HideName?pin.Caption:pin.TagText;
    if(!chart.CaptionOnly&&!pin.HideTime){
     string value=(data.T[i]-offset).ToString("G10",CultureInfo.InvariantCulture);
     text+=(text.Length==0?"":"   ")+(data.ClockLabels?data.AxisMoment(data.T[i]):value+(data.ByRow?" 点":" s"));
    }
    var pos=pin.Placement(chart);
    float center=pos==null?x:pos.Center(x,right-left);
    var font=chart.Fonts.ForPin(pin.Name);
    float width=Math.Min(font.Measure(m,text,font.Pixels(300))+6,(right-left)*.72f);
    labels.Add(new PinLabel{Pin=pin,Font=font,X=x,Text=text,Width=width,Y=pos==null?-1:(float)pos.Y,
     Center=Math.Max(left+width/2+9,Math.Min(right-width/2-9,center))});
   }
   // Reserve header rows only for visible labels that have not been moved into the plot.
   var ends=new List<float>();
   foreach(var label in labels.Where(p=>p.Y<0&&p.Text.Length>0).OrderBy(p=>p.Center)){
    int row=ends.FindIndex(edge=>edge+24<=label.Center-label.Width/2);
    if(row<0){row=ends.Count;ends.Add(0);}
    ends[row]=label.Center+label.Width/2;
    label.Row=row;rowHeight=Math.Max(rowHeight,(int)Math.Ceiling(label.Font.Pixels(300)*1.55f));
   }
   return ends.Count*rowHeight;
  }
  void DrawPinLines(){
   if(labels.Count==0||!string.IsNullOrEmpty(chart.X))return;
   if(xml!=null){xml.WriteStartElement("g",ns);Attr("id","xlines");}
   foreach(var label in labels){
    var style=label.Pin.Style;
    Line(label.X,top,label.X,bottom,label.Pin.Color,style.Pixels(300),style.Pattern);
    if(!Journal&&label.Y<0&&label.Text.Length>0)Dot(new PointF(label.X,top),label.Pin.Color,5);
   }
   if(xml!=null)xml.WriteEndElement();
  }
  void WhiteBox(RectangleF r){
   if(xml==null)g.FillRectangle(Brushes.White,r);
   else{
    xml.WriteStartElement("rect",ns);Attr("x",Num(r.X));Attr("y",Num(r.Y));
    Attr("width",Num(r.Width));Attr("height",Num(r.Height));Attr("fill","white");xml.WriteEndElement();
   }
  }
  void DrawAnnotations(){
   var occupied=new List<RectangleF>();
   if(chart.Legend.Inside&&!LegendBox.IsEmpty)occupied.Add(LegendBox);
   var notes=new Dictionary<PlotNote,PlotNote.Layout>();
   var area=RectangleF.FromLTRB(left+4,top+4,right-4,bottom-4);
   bool timed=string.IsNullOrEmpty(chart.X);
   if(!chart.OmitNotes)foreach(var original in chart.Notes){
    var n=original.Resolve(data,chart,data.T[range.Start],data.T[range.End],offset);
    if(n==null||!n.Visible(chart.X,timed?data.T[range.Start]:x0,timed?data.T[range.End]:x1,y0/factor,y1/factor))continue;
    float size=n.Pixels(300);
    double y=n.PositionY(y0/factor,y1/factor);
    var layout=new PlotNote.Layout(n,area,PX(n.X),PY(y*factor),size,s=>n.Measure(g,s,size),occupied,
     rect=>timed&&labels.Any(p=>p.X>=rect.Left&&p.X<=rect.Right)||
      PlotNote.CurveHits(rect,data,keys,axis,range.Start,range.End,PX,v=>PY(v*factor),1)>0);
    notes[n]=layout;occupied.Add(layout.Bounds);
   }
   if(labels.Count>0){
    if(xml!=null){xml.WriteStartElement("g",ns);Attr("id","cursor-labels");}
    foreach(var label in labels){
     Color ink=label.Pin.Color;
     if(label.Text.Length>0){
      float size=label.Font.Pixels(300),pad=size*.72f;
      float cx=label.Center,cy=top-9-rowHeight/2-label.Row*rowHeight;
      if(label.Y>=0){
       cy=Math.Max(top+pad+5,Math.Min(bottom-pad-5,top+label.Y*PlotHeight));
       var rect=FitLabel(new RectangleF(cx-label.Width/2-4,cy-pad,label.Width+8,pad*2),area,occupied,6);
       cx=rect.Left+rect.Width/2;cy=rect.Top+rect.Height/2;
       occupied.Add(rect);WhiteBox(rect);
      }
      Text(label.Text,cx,cy,size,label.Width,0,false,label.Font.Bold,label.Pin.ReadableInk,label.Font);
     }
     if(!string.IsNullOrEmpty(chart.X)){
      foreach(var key in keys){
       double y=data.Get(key)[label.Pin.Index];
       if(!Data.Ok(y))continue;
       var point=new PointF(label.X,PY(y*factor));
       Dot(point,ink,10);Dot(point,Color.White,5);
      }
     }
    }
    if(xml!=null)xml.WriteEndElement();
   }
   if(chart.OmitNotes||chart.Notes.Count==0)return;
   if(xml!=null){xml.WriteStartElement("g",ns);Attr("id","notes");}
   foreach(var entry in notes){
    var n=entry.Key;var layout=entry.Value;
    var r=layout.Bounds;
    if(n.Mark!=null){
     var a=layout.Anchor;
     float stroke=Math.Max(.9f,layout.Size*.045f);
     if(layout.HasLeader)Line(a.X,a.Y,layout.Leader.X,layout.Leader.Y,SampleMark.Border,stroke);
     if(n.White){
      WhiteBox(r);
      Path(new[]{new PointF(r.Left,r.Top),new PointF(r.Right,r.Top),new PointF(r.Right,r.Bottom),
       new PointF(r.Left,r.Bottom),new PointF(r.Left,r.Top)},SampleMark.Border,stroke,0);
     }
     Dot(a,Color.White,layout.Size*.27f);Dot(a,SampleMark.PointInk,layout.Size*.205f);
     layout.TipText(Color.FromArgb(n.Ink),(text,x,y,ink)=>
      Text(text,x,y,layout.Size,r.Right-x,-1,false,n.Bold,ink,n));
     continue;
    }
    if(n.White)WhiteBox(r);
    float cy=r.Top+(r.Height-(layout.Lines.Length-1)*layout.Step)/2;
    foreach(string line in layout.Lines){
     Text(line,r.Left+r.Width/2,cy,layout.Size,r.Width,0,false,n.Bold,Color.FromArgb(n.Ink),n);
     cy+=layout.Step;
    }
   }
   if(xml!=null)xml.WriteEndElement();
  }
 }
}
