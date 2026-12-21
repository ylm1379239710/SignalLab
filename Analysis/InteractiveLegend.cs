using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Scope {
 public Action LegendChanged;
 public Action<string> RemoveSignal;
 public void RestoreLegend(){
  Chart.Legend.RestorePosition();RefreshLayer();
  if(LegendChanged!=null)LegendChanged();
 }
 LegendLayout headerLegend,insideLegend;
 RectangleF headerBox,legendBox,legendArea;
 bool legendPressed,legendDragging;
 string pressedKey;
 PointF legendGrab;
 int PrepareLegend(Graphics g,int readHeight,int titleHeight){
  headerLegend=insideLegend=null;legendBox=headerBox=RectangleF.Empty;
  if(readHeight>0)return readHeight;
  int heading=ActivateView==null?Math.Min(Width/3,210):0;
  if(heading>0)Label(g,Chart.Title,Ink,new Rectangle(10,4,heading,titleHeight),TextFormatFlags.Left);
  if(Chart.Legend.Inside&&heading==0)return 10;
  headerLegend=new LegendLayout(g,Chart.Legend,Chart.Columns,g.DpiX,Width-heading-18,Math.Max(20,Height*.27f));
  headerBox=new RectangleF(heading+9,3,headerLegend.Size.Width,headerLegend.Size.Height);
  return Math.Max(titleHeight+10,(int)Math.Ceiling(headerBox.Bottom)+8);
 }
 void PrepareInsideLegend(Graphics g){
  legendArea=RectangleF.Inflate(box,-3,-3);
  insideLegend=new LegendLayout(g,Chart.Legend,Chart.Columns,g.DpiX,legendArea.Width,legendArea.Height);
 }
 void DrawLegend(Graphics g){
  var style=Chart.Legend;
  var layout=style.Inside?insideLegend:headerLegend;
  if(layout==null){legendBox=RectangleF.Empty;return;}
  legendBox=style.Inside?style.Place(legendArea,layout.Size):headerBox;
  if(style.Inside&&style.White)g.FillRectangle(Brushes.White,legendBox);
  using(var f=style.Face(layout.Pixels))
  using(var fmt=new StringFormat(StringFormat.GenericTypographic){LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
   foreach(var entry in layout.Entries){
    var r=entry.Rect;r.Offset(legendBox.Location);
    legend[Rectangle.Ceiling(r)]=entry.Key;
    bool hidden=Chart.Hidden.Contains(entry.Key);
    var stroke=Chart.Curve(entry.Key);
    Color color=hidden?Color.Silver:stroke.Color;
    float w=stroke.Pixels(g.DpiX),y=r.Top+r.Height/2;
    if(Chart.Dots){
     using(var brush=new SolidBrush(color))g.FillEllipse(brush,r.Left+layout.Swatch/2-w,y-w,2*w,2*w);
    }else using(var pen=Plot.SeriesPen(color,w,stroke.Pattern))g.DrawLine(pen,r.Left,y,r.Left+layout.Swatch,y);
    using(var ink=new SolidBrush(hidden?Color.Silver:Plot.AxisInk))
     g.DrawString(entry.Text,f,ink,r.Left+layout.Swatch+layout.Gap,y,fmt);
   }
  }
 }
 string LegendKey(Point p){
  foreach(var pair in legend)if(pair.Key.Contains(p))return pair.Value;
  return null;
 }
 bool BeginLegend(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return false;
  string key=LegendKey(e.Location);
  bool onBox=legendBox.Contains(e.Location);
  if(key==null&&!onBox)return false;
  if(e.Button==MouseButtons.Right){
   if(key!=null){
    if(Clock.StopForNote!=null)Clock.StopForNote();
    Action edit=()=>{if(StrokeEditor.EditCurve(FindForm(),Chart,key,Chart.Dots))RefreshLayer();};
    if(RemoveSignal==null)edit();
    else{
     if(noteMenu!=null)noteMenu.Dispose();
     noteMenu=new ContextMenuStrip{Font=Font};
     noteMenu.Items.Add("名称与样式…",null,(o,args)=>edit());
     noteMenu.Items.Add("从此视图移除信号",null,(o,args)=>RemoveSignal(key));
     noteMenu.Show(this,e.Location);
    }
   }else if(FormatAxis!=null)FormatAxis();
   return true;
  }
  pressedKey=key;down=e.Location;legendPressed=true;legendDragging=false;
  legendGrab=onBox?new PointF(e.X-legendBox.Left,e.Y-legendBox.Top):new PointF(12,10);
  Capture=true;return true;
 }
 void DragLegend(Point p){
  if(ActivateView==null||(!legendDragging&&NearStart(p)))return;
  legendDragging=true;
  if(!Chart.Legend.Inside){
   Chart.Legend.Inside=true;
   RefreshLayer();Build();
  }
  if(box.IsEmpty||insideLegend==null)return;
  Chart.Legend.Move(legendArea,insideLegend.Size,p.X-legendGrab.X,p.Y-legendGrab.Y);
  Cursor=Cursors.SizeAll;Invalidate();
 }
 void FinishLegend(Point p){
  legendPressed=false;Capture=false;
  if(legendDragging){
   if(p.Y<box.Top-5){Chart.Legend.Inside=false;RefreshLayer();}
   else Invalidate();
  }else if(pressedKey!=null&&NearStart(p)){
   if(!Chart.Hidden.Remove(pressedKey))Chart.Hidden.Add(pressedKey);
   RefreshLayer();
  }
  if(legendDragging&&LegendChanged!=null)LegendChanged();
  legendDragging=false;pressedKey=null;
 }
}
