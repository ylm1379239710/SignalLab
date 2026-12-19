using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Collections.Generic;

partial class TimeView {
 public Data Data;
 public Span Span;
 public double Left,Right;
 public int Index;
 public bool Locked;
 public event Action Changed,Tracked;
 public void Set(Data data,Span span){
  if(data==Data&&span==Span)return;
  bool replaced=Data!=data;
  Data=data;Span=span;Locked=false;Index=span.Start;Reset();
  if(replaced)ClearPins(true);else NotifyPins();
 }
 public void Reset(){Range(Data.T[Span.Start],Data.T[Span.End]);}
 public void Range(double l,double r){
  double a=Data.T[Span.Start],b=Data.T[Span.End];
  if(a==b){Left=a-.5;Right=b+.5;}
  else{
   double width=Math.Min(r-l,b-a);
   if(width<=0)return;
   Left=Math.Max(a,Math.Min(l,b-width));Right=Math.Min(b,Left+width);
   if(Right<=Left){Left=a;Right=b;}
  }
  if(Changed!=null)Changed();
 }
 public int Nearest(double t){
  int j=Array.BinarySearch(Data.T,Span.Start,Span.End-Span.Start+1,t);
  if(j>=0)return j;
  j=~j;
  if(j<=Span.Start)return Span.Start;
  if(j>Span.End)return Span.End;
  return t-Data.T[j-1]<=Data.T[j]-t?j-1:j;
 }
 public void Track(int j){
  Index=Math.Min(Span.End,Math.Max(Span.Start,j));
  if(Tracked!=null)Tracked();
 }
}

partial class Scope:Control {
 public TimeView Clock;
 public PanelSpec Chart;
 public Action<string> AddSignal;
 public Action ActivateView;

 Bitmap layer;
 Rectangle box;
 double x0,x1,y0,y1;
 bool manualY,manualX;
 double fromX,toX,fromY,toY;
 Point down,last;
 MouseButtons drag;
 string[] visible;
 Dictionary<Rectangle,string> legend=new Dictionary<Rectangle,string>();
 static readonly Color Ink=Color.FromArgb(31,53,79);
 static readonly Color Muted=Color.FromArgb(87,108,130);
 bool XY{get{return !string.IsNullOrEmpty(Chart.X);}}
 Data D{get{return Clock.Data;}}
 double[] X{get{return XY?D.Get(Chart.X):D.T;}}
 public Scope(TimeView clock,PanelSpec spec){
  Clock=clock;Chart=spec;Dock=DockStyle.Fill;BackColor=Color.White;
  DoubleBuffered=true;ResizeRedraw=true;AllowDrop=true;TabStop=true;
  SetStyle(ControlStyles.Selectable,true);
  Clock.Changed+=RefreshLayer;Clock.Tracked+=Invalidate;Clock.PinsChanged+=PinsUpdated;
  DragEnter+=(o,e)=>{if(e.Data.GetDataPresent(SignalLabInfo.SignalFormat))e.Effect=DragDropEffects.Copy;};
  DragDrop+=(o,e)=>{if(e.Data.GetDataPresent(SignalLabInfo.SignalFormat)&&AddSignal!=null)AddSignal((string)e.Data.GetData(SignalLabInfo.SignalFormat));};
 }
 protected override void Dispose(bool disposing){
  if(disposing){
   Clock.Changed-=RefreshLayer;Clock.Tracked-=Invalidate;Clock.PinsChanged-=PinsUpdated;
   ClearFaces();
   if(noteMenu!=null)noteMenu.Dispose();
   if(readTip!=null)readTip.Dispose();
   if(layer!=null)layer.Dispose();
  }
  base.Dispose(disposing);
 }
 public void RefreshLayer(){if(layer!=null){layer.Dispose();layer=null;}Invalidate();}
 protected override void OnResize(EventArgs e){base.OnResize(e);RefreshLayer();}
 public void Reset(){manualX=manualY=false;RefreshLayer();}
 static void Limits(ref double lo,ref double hi){
  if(!Data.Ok(lo)||!Data.Ok(hi)){lo=-1;hi=1;return;}
  double pad=lo==hi?Math.Max(.5,Math.Abs(lo)*.04):(hi-lo)*.07;
  lo-=pad;hi+=pad;
 }
 float PX(double v){return box.Left+(float)Math.Max(-50000,Math.Min(50000,(v-x0)/(x1-x0)*box.Width));}
 float PY(double v){return box.Bottom-(float)Math.Max(-50000,Math.Min(50000,(v-y0)/(y1-y0)*box.Height));}
 double ValueX(int px){return x0+(px-box.Left)*(x1-x0)/box.Width;}
 double ValueY(int py){return y0+(box.Bottom-py)*(y1-y0)/box.Height;}
 Color Hue(string field){return Plot.Hue(Chart,field);}
 void Label(Graphics g,string text,Color color,Rectangle rect,TextFormatFlags align,Font font=null){
  using(var brush=new SolidBrush(color))
  using(var format=new StringFormat{FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter,LineAlignment=StringAlignment.Center}){
   format.Alignment=align==TextFormatFlags.Right?StringAlignment.Far:align==TextFormatFlags.HorizontalCenter?StringAlignment.Center:StringAlignment.Near;
   g.DrawString(text,font??Font,brush,rect,format);
  }
 }
 void Build(){
  layer=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
  int dpi=SignalLabForm.DpiOf(this);layer.SetResolution(dpi,dpi);
  using(var g=Graphics.FromImage(layer)){
   ClearFaces();screenDpi=g.DpiY;
   g.Clear(Color.White);legend.Clear();
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   visible=Chart.Columns.Where(s=>!Chart.Hidden.Contains(s)).ToArray();
   int h=Height<150?Font.Height:Font.Height+8;
   int plotTop=PrepareLegend(g,PrepareReadings(),h);
   reservedPinSpace=Clock.Pins.Count>0;
   int tagHeight=reservedPinSpace&&!XY&&Height>185?TagHeight:0;
   int first=Clock.Nearest(Clock.Left),end=Clock.Nearest(Clock.Right);
   if(D.T[first]>Clock.Left&&first>Clock.Span.Start)first--;
   if(D.T[end]<Clock.Right&&end<Clock.Span.End)end++;
   double[] x=X;
   if(!XY){x0=Clock.Left;x1=Clock.Right;}
   else if(!manualX){
    x0=double.PositiveInfinity;x1=double.NegativeInfinity;
    for(int i=first;i<=end;i++)if(Data.Ok(x[i])){x0=Math.Min(x0,x[i]);x1=Math.Max(x1,x[i]);}
    Limits(ref x0,ref x1);
   }
   if(!manualY){
    y0=double.PositiveInfinity;y1=double.NegativeInfinity;
    foreach(string key in visible){
     var a=D.Get(key);
     for(int i=first;i<=end;i++)if(Data.Ok(a[i])&&Data.Ok(x[i])&&(!XY||x[i]>=x0&&x[i]<=x1)){
      y0=Math.Min(y0,a[i]);y1=Math.Max(y1,a[i]);
     }
    }
    Limits(ref y0,ref y1);
   }
   DisplayAxes(g,plotTop+tagHeight);
   if(box.IsEmpty)return;
   if(Chart.Legend.Inside)PrepareInsideLegend(g);
   g.SetClip(Rectangle.Inflate(box,3,3));g.SmoothingMode=SmoothingMode.AntiAlias;
   foreach(string key in visible)PaintCurve(g,x,key,first,end);
   g.ResetClip();
   if(visible.Length==0)Label(g,"信号已隐藏，点击图例恢复",Muted,box,TextFormatFlags.HorizontalCenter);
  }
 }
 void PaintCurve(Graphics g,double[] x,string key,int a,int b){
  var y=D.Get(key);var color=Hue(key);
  var style=Chart.Curve(key);
  float weight=style.Pixels(g.DpiX),r=weight*1.1f;
  using(var pen=Plot.SeriesPen(color,weight,style.Pattern))
  using(var brush=new SolidBrush(color)){
   var points=new List<PointF>();
   Action<bool> flush=keep=>{
    if(points.Count>1)g.DrawLines(pen,points.ToArray());
    if(points.Count==1)g.FillEllipse(brush,points[0].X-2,points[0].Y-2,4,4);
    if(points.Count==0)return;
    var lastPoint=points[points.Count-1];points.Clear();if(keep)points.Add(lastPoint);
   };
   Action<int> point=i=>{
    var p=new PointF(PX(x[i]),PY(y[i]));
    if(Chart.Dots)g.FillEllipse(brush,p.X-r,p.Y-r,2*r,2*r);
    else points.Add(p);
    if(points.Count>=4096)flush(true);
   };
   bool reduce=!XY&&b-a>box.Width*3;
   for(int i=a;i<=b;){
    if(!Data.Ok(y[i])||!Data.Ok(x[i])){flush(false);i++;continue;}
    int start=i,low=i,high=i;int pixel=(int)PX(x[i]);i++;
    if(reduce)while(i<=b&&Data.Ok(y[i])&&(int)PX(x[i])==pixel){
     if(y[i]<y[low])low=i;if(y[i]>y[high])high=i;i++;
    }
    point(start);
    int j=Math.Min(low,high),k=Math.Max(low,high);
    if(j>start&&j<i-1)point(j);
    if(k>j&&k<i-1)point(k);
    if(i-1>start)point(i-1);
   }
   flush(false);
  }
 }
 protected override void OnPaint(PaintEventArgs e){
  if(Width<140||Height<70)return;
  if(layer!=null&&Math.Abs(screenDpi-SignalLabForm.DpiOf(this))>.5f)RefreshLayer();
  if(layer==null)Build();
  Graphics g=e.Graphics;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;g.DrawImageUnscaled(layer,0,0);
  if(box.IsEmpty)return;
  if(ReadingEnabled&&Clock.Pins.Count==0){
   var hint=new Rectangle(box.Left,box.Top,box.Width,ReadFace.Height+6);
   using(var bg=new SolidBrush(Color.FromArgb(228,247,250,255)))g.FillRectangle(bg,hint);
   Label(g,"Shift + 单击添加游标",Muted,hint,TextFormatFlags.HorizontalCenter,ReadFace);
  }
  legend.Clear();DrawReadings(g);
  PaintPins(g);
  PaintNotes(g);
  PaintTracker(g);DrawLegend(g);
 }
 void PaintTracker(Graphics g){
  if(drag==MouseButtons.Left&&Math.Abs(last.X-down.X)>4){
   using(var shade=new SolidBrush(Color.FromArgb(42,25,110,205)))
    g.FillRectangle(shade,Math.Min(last.X,down.X),box.Top,Math.Abs(last.X-down.X),box.Height);
   return;
  }
  int i=Clock.Index;double x=X[i];
  if(!Data.Ok(x)||x<x0||x>x1||D.T[i]<Clock.Left||D.T[i]>Clock.Right||Clock.Pins.Any(pin=>pin.Index==i))return;
  float px=PX(x);
  if(!XY)using(var p=new Pen(Color.FromArgb(128,70,91,112)){DashStyle=DashStyle.Dash})g.DrawLine(p,px,box.Top,px,box.Bottom);
  foreach(var key in visible){
   var v=D.Get(key)[i];if(!Data.Ok(v)||v<y0||v>y1)continue;
   using(var b=new SolidBrush(Hue(key)))g.FillEllipse(b,px-4,PY(v)-4,8,8);
   g.DrawEllipse(Pens.White,px-4,PY(v)-4,8,8);
  }
 }
 int Find(Point p){
  if(!XY)return Clock.Nearest(ValueX(p.X));
  double best=double.MaxValue;int found=-1;var x=X;
  foreach(var key in visible){
   var y=D.Get(key);
   int end=Clock.Nearest(Clock.Right);
   for(int i=Clock.Nearest(Clock.Left);i<=end;i++){
    if(!Data.Ok(x[i])||!Data.Ok(y[i])||x[i]<x0||x[i]>x1||y[i]<y0||y[i]>y1||D.T[i]<Clock.Left||D.T[i]>Clock.Right)continue;
    double dx=PX(x[i])-p.X,dy=PY(y[i])-p.Y,dist=dx*dx+dy*dy;
    if(dist<best){best=dist;found=i;}
   }
  }
  return found;
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(ActivateView!=null)ActivateView();
  Focus();if(layer==null&&Width>=140&&Height>=70)Build();if(layer==null)return;
  if(OnYAxis(e.Location)&&e.Button==MouseButtons.Left&&e.Clicks==2){FormatAxis();return;}
  if(ClickReadings(e)||BeginLegend(e))return;
  if(HandleNote(e))return;
  if(HandlePin(e,(ModifierKeys&Keys.Shift)!=0))return;
  if(!box.Contains(e.Location))return;
  if(e.Clicks==2){Reset();Clock.Reset();Clock.Locked=false;Clock.Track(Clock.Span.Start);return;}
  down=last=e.Location;drag=e.Button;panned=false;Capture=true;
  fromX=x0;toX=x1;fromY=y0;toY=y1;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(box.IsEmpty||visible==null)return;
  last=new Point(Math.Max(box.Left,Math.Min(box.Right,e.X)),e.Y);
  if(legendPressed){DragLegend(e.Location);return;}
  if(movingNote!=null){MoveNote(e.Location);return;}
  if(movingLabel!=null){MoveLabel(e.Location);return;}
  if(held!=null){Clock.MovePin(held,Find(last));return;}
  if(drag==MouseButtons.Left){Invalidate();return;}
  if(drag==MouseButtons.Right||drag==MouseButtons.Middle){
   if(!panned&&NearStart(e.Location))return;
   panned=true;
   double shift=(down.X-e.X)*(toX-fromX)/box.Width;
   if(XY){manualX=true;x0=fromX+shift;x1=toX+shift;}
   if(manualY||Math.Abs(down.Y-e.Y)>5){
    manualY=true;y0=fromY+(e.Y-down.Y)*(toY-fromY)/box.Height;y1=y0+toY-fromY;
   }
   if(!XY)Clock.Range(fromX+shift,toX+shift);else RefreshLayer();
   return;
  }
  if(OnYAxis(e.Location)){
   Cursor=Cursors.Hand;SetReadTip(Chart.YCaption+"    双击设置名称、单位和出图样式");return;
  }
  if(legendBox.Contains(e.Location)){
   Cursor=Cursors.SizeAll;SetReadTip("拖动图例，单击切换显隐，右键改名和样式");return;
  }
  if(HitNote(e.Location)!=null){Cursor=Cursors.SizeAll;SetReadTip("拖动文字，双击编辑，右键删除");return;}
  var pin=HitPin(e.Location);
  bool tag=pin!=null&&OnTag(pin,e.Location);
  if(pin!=null)SetReadTip(pin.TagText+(tag?"    拖动标注，双击编辑样式":"    拖动改变采样时间，双击编辑样式"));
  else if(HoverReadings(e.Location))return;
  Cursor=pin!=null?(XY||tag?Cursors.SizeAll:Cursors.SizeWE):box.Contains(e.Location)?Cursors.Cross:Cursors.Default;
  if(box.Contains(e.Location)&&!Clock.Locked){int index=Find(e.Location);if(index>=0&&index!=Clock.Index)Clock.Track(index);}
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(legendPressed){FinishLegend(e.Location);return;}
  if(movingLabel!=null||movingNote!=null||held!=null){movingLabel=null;movingNote=null;held=null;Capture=false;return;}
  var button=drag;drag=MouseButtons.None;Capture=false;
  if(button==MouseButtons.Right&&!panned&&NearStart(e.Location)&&ActivateView!=null&&box.Contains(down)){
   ShowNoteMenu(down,null);return;
  }
  if(button!=MouseButtons.Left||box.IsEmpty)return;
  if(Math.Abs(last.X-down.X)>4){
   double l=ValueX(Math.Min(last.X,down.X)),r=ValueX(Math.Max(last.X,down.X));
   if(XY){manualX=true;x0=l;x1=r;RefreshLayer();}else Clock.Range(l,r);
  }else{
   int index=Find(e.Location);
   if(index>=0){Clock.Locked=!Clock.Locked;Clock.Track(index);}
  }
  Invalidate();
 }
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture){legendPressed=false;drag=MouseButtons.None;held=null;movingLabel=null;movingNote=null;}base.OnMouseCaptureChanged(e);}
 protected override void OnMouseWheel(MouseEventArgs e){
  if(layer==null&&Width>=140&&Height>=70)Build();
  if(WheelReadings(e)||box.IsEmpty||!box.Contains(e.Location))return;
  Zoom(e.Location,e.Delta>0?.75:1.333333333333,(ModifierKeys&Keys.Shift)!=0);
 }
 void Zoom(Point p,double factor,bool vertical){
  if(vertical){
   double anchor=ValueY(p.Y),l=anchor+(y0-anchor)*factor,r=anchor+(y1-anchor)*factor;
   if(r>l&&Data.Ok(r-l)){manualY=true;y0=l;y1=r;RefreshLayer();}
  }else{
   double anchor=ValueX(p.X),l=anchor+(x0-anchor)*factor,r=anchor+(x1-anchor)*factor;
   if(r<=l||!Data.Ok(r-l))return;
   if(XY){manualX=true;x0=l;x1=r;RefreshLayer();}else Clock.Range(l,r);
  }
 }
 internal void TestGestures(){
  if(layer==null)Build();
  int x=box.Left+box.Width/2,y=box.Top+box.Height/2;
  double width=Clock.Right-Clock.Left;
  OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,x,y,120));
  if(Clock.Right-Clock.Left>=width)throw new Exception("滚轮缩放失败");
  Refresh();double left=Clock.Left;
  OnMouseDown(new MouseEventArgs(MouseButtons.Right,1,x,y,0));
  OnMouseMove(new MouseEventArgs(MouseButtons.Right,0,x+15,y,0));
  OnMouseUp(new MouseEventArgs(MouseButtons.Right,1,x+15,y,0));
  if(Clock.Left>=left)throw new Exception("平移失败");
  Refresh();var r=legend.Keys.First();
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,r.X+1,r.Y+1,0));
  OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,r.X+1,r.Y+1,0));
  if(Chart.Hidden.Count!=1)throw new Exception("隐藏失败");
  Refresh();OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,r.X+1,r.Y+1,0));
  OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,r.X+1,r.Y+1,0));
  Clock.Reset();
 }
}

