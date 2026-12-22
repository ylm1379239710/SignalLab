using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Scope {
 public Action FormatAxis;
 bool OnYAxis(Point p){
  return FormatAxis!=null&&!box.IsEmpty&&p.X>=0&&p.X<box.Left&&p.Y>=box.Top-5&&p.Y<=box.Bottom+4;
 }
 void DisplayAxes(Graphics g,int top){
  double factor=Chart.YFactor;
  bool compact=Height<188;
  var xtFont=ScreenFace(Chart.Fonts.XTicks);var ytFont=ScreenFace(Chart.Fonts.YTicks);
  var xFont=ScreenFace(Chart.Fonts.XTitle);var yFont=ScreenFace(Chart.Fonts.YTitle);
  int bottom=Height-xtFont.Height-xFont.Height-(compact?7:14);
  top=Math.Max(top,ytFont.Height/2+1);
  int height=bottom-top;
  if(height<15){box=Rectangle.Empty;return;}
  double low=y0*factor,high=y1*factor;
  var yTicks=new AxisTicks(low,high,Math.Max(2,Math.Min(8,height/Math.Max(26,ytFont.Height*2))));
  int textWidth=(int)Math.Ceiling(yTicks.Labels.Select(t=>Chart.Fonts.YTicks.Measure(g,t,ytFont.Size)).DefaultIfEmpty(20).Max());
  int left=Math.Min(Width/3,Math.Max(54,yFont.Height+20+textWidth));
  double offset=!XY&&D.Mapping==null&&!D.ByRow&&Math.Abs(x0)>1e6?D.T[Clock.Span.Start]:0;
  int right=Width-26;
  AxisTicks xTicks=null;
  for(int n=Math.Max(2,Math.Min(8,(right-left)/63));n>=1;n--){
   xTicks=new AxisTicks(x0,x1,n,offset,XY?null:D);
   int widest=(int)Math.Ceiling(xTicks.Labels.Select(t=>Chart.Fonts.XTicks.Measure(g,t,xtFont.Size)).DefaultIfEmpty(20).Max());
   right=Width-Math.Max(23,widest/2+6);
   if(xTicks.Values.Count<2||xTicks.Step/(x1-x0)*(right-left)>widest+7)break;
  }
  box=Rectangle.FromLTRB(left,top,right,bottom);
  if(box.Width<30){box=Rectangle.Empty;return;}
  var ink=Plot.AxisInk;
  using(var axisPen=new Pen(ink,1.1f))
  using(var guide=Chart.ShowGrid?Plot.SeriesPen(Chart.GridStroke.Color,Chart.GridStroke.Pixels(g.DpiX),Chart.GridStroke.Pattern):new Pen(Plot.Guide,1)){
   if(Chart.ShowGrid){
    foreach(double tick in xTicks.Grid(x0,x1,Chart.GridDivisions))g.DrawLine(guide,PX(tick),top,PX(tick),bottom);
    foreach(double tick in yTicks.Grid(low,high,Chart.GridDivisions))g.DrawLine(guide,left,PY(tick/factor),right,PY(tick/factor));
   }
   else if(y0<0&&y1>0&&Math.Min(-y0,y1)>.12*(y1-y0))g.DrawLine(guide,left,PY(0),right,PY(0));
   g.DrawLine(axisPen,left,top,left,bottom);g.DrawLine(axisPen,left,bottom,right,bottom);
   for(int i=0;i<xTicks.Values.Count;i++){
    int px=(int)Math.Round(PX(xTicks.Values[i]));
    g.DrawLine(axisPen,px,bottom,px,bottom+4);
    int half=Math.Min(px,Width-px);
    Label(g,xTicks.Labels[i],ink,new Rectangle(px-half,bottom+4,half*2,xtFont.Height+2),TextFormatFlags.HorizontalCenter,Chart.Fonts.XTicks);
   }
   for(int i=0;i<yTicks.Values.Count;i++){
    int py=(int)Math.Round(PY(yTicks.Values[i]/factor));
    g.DrawLine(axisPen,left-4,py,left,py);
    Label(g,yTicks.Labels[i],ink,new Rectangle(yFont.Height+3,py-ytFont.Height/2-1,Math.Max(2,left-yFont.Height-10),ytFont.Height+2),TextFormatFlags.Right,Chart.Fonts.YTicks);
   }
  }
  string caption=Chart.YCaption+yTicks.Suffix;
  int room=height+8;
  if(Chart.Fonts.YTitle.Measure(g,caption,yFont.Size)>room&&!string.IsNullOrWhiteSpace(Chart.YUnit))caption=Chart.YUnit+yTicks.Suffix;
  var state=g.Save();g.TranslateTransform(yFont.Height/2+3,top+height/2);g.RotateTransform(-90);
  Label(g,caption,ink,new Rectangle(-room/2,-yFont.Height/2-1,room,yFont.Height+2),TextFormatFlags.HorizontalCenter,Chart.Fonts.YTitle);
  g.Restore(state);
  Label(g,Chart.XCaption(D,offset!=0)+xTicks.Suffix,ink,new Rectangle(left,bottom+xtFont.Height+(compact?5:8),box.Width,xFont.Height+2),TextFormatFlags.HorizontalCenter,Chart.Fonts.XTitle);
 }
}
