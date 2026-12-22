using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;

// Draw the chart's legend and the cursor values together, outside the waveforms.
// Values use the exact stored sample index, even on XY and downsampled plots.
partial class Scope {
 Rectangle readArea;
 int readTop,readLeft,rowHeight,rowCount,colCount,nameWidth,readRight,cellWidth;
 string[] rowKeys;
 MeasurePin lastReadPin;
 ToolTip readTip;
 string lastTip;
 readonly Dictionary<Rectangle,Point> readArrows=new Dictionary<Rectangle,Point>();
 bool ReadingEnabled{get{return ActivateView!=null&&Chart.ShowReadings;}}
 int PrepareReadings(){
  readArea=Rectangle.Empty;readArrows.Clear();cellWidth=0;
  if(!ReadingEnabled||Clock.Pins.Count==0){lastReadPin=null;return 0;}
  rowKeys=XY&&!Chart.Columns.Contains(Chart.X)?new[]{Chart.X}.Concat(Chart.Columns).ToArray():Chart.Columns;
  rowHeight=ReadFace.Height+4;
  rowCount=Math.Min(rowKeys.Length,Math.Max(1,(int)(Height*.48)/rowHeight-1));
  readTop=Math.Min(readTop,rowKeys.Length-rowCount);
  readArea=new Rectangle(6,3,Width-12,(rowCount+1)*rowHeight);
  readRight=readArea.Right-(rowCount<rowKeys.Length?22:0);
  nameWidth=Math.Min(185,Math.Max(94,(readRight-readArea.Left)/4));
  return readArea.Bottom+8;
 }
 int ColumnEdge(int col){
  int start=readArea.Left+nameWidth;
  return start+(readRight-start)*col/colCount;
 }
 int ColumnAt(Point mouse){
  if(!readArea.Contains(mouse)||mouse.X>=readRight||mouse.X<readArea.Left+nameWidth)return -1;
  for(int j=0;j<colCount;j++)if(mouse.X<ColumnEdge(j+1))return readLeft+j;
  return -1;
 }
 void Arrow(Graphics g,Rectangle rect,int dx,int dy,bool enabled){
  int x=rect.Left+rect.Width/2,y=rect.Top+rect.Height/2;
  if(enabled)readArrows[rect]=new Point(dx,dy);
  using(var pen=new Pen(enabled?Color.FromArgb(31,99,169):Color.LightSteelBlue,1.8f)){
   int a=Math.Sign(dx),b=Math.Sign(dy);
   g.DrawLines(pen,new[]{new Point(x-2*a-4*b,y-2*b-4*a),new Point(x+2*a,y+2*b),new Point(x-2*a+4*b,y-2*b+4*a)});
  }
 }
 bool IsAbscissa(string key){return XY&&key==Chart.X&&!Chart.Columns.Contains(key);}
 double DisplayValue(MeasurePin pin,string key){
  return D.Get(key)[pin.Index]*(IsAbscissa(key)?1:Chart.YFactor);
 }
 string ReadValue(MeasurePin pin,string key){
  double value=DisplayValue(pin,key);
  return Data.Ok(value)?value.ToString("G7"):"—";
 }
 string ReadTime(MeasurePin pin){
  return D.ClockLabels?D.AxisMoment(D.T[pin.Index]):Data.Num(D.T[pin.Index]);
 }
 void DrawReadings(Graphics g){
  if(readArea.IsEmpty||Clock.Pins.Count==0)return;
  var pins=Clock.Pins;
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
  if(cellWidth==0){
   cellWidth=Math.Max(82,ReadFace.Height*5-3);
   foreach(var pin in pins){
    string text=pin.Name+"   "+ReadTime(pin)+" *";
    cellWidth=Math.Max(cellWidth,(int)Math.Ceiling(Chart.Fonts.Readings.Measure(g,text,ReadFace.Size))+2);
   }
  }
  colCount=Math.Min(pins.Count,Math.Max(1,(readRight-readArea.Left-nameWidth)/cellWidth));
  if(lastReadPin!=Clock.ActivePin){
   int j=pins.IndexOf(Clock.ActivePin);
   if(j>=0&&(j<readLeft||j>=readLeft+colCount))readLeft=j/colCount*colCount;
   lastReadPin=Clock.ActivePin;
  }
  readLeft=Math.Max(0,Math.Min(readLeft,pins.Count-colCount));
  readArrows.Clear();legend.Clear();
  int x=readArea.Left,top=readArea.Top,step=rowHeight;
  var center=TextFormatFlags.HorizontalCenter;
  using(var header=new SolidBrush(Color.FromArgb(239,244,250)))
  using(var active=new SolidBrush(Color.FromArgb(245,249,254)))
  using(var rule=new Pen(Color.FromArgb(220,230,241))){
   g.FillRectangle(header,x,top,readArea.Width,step);
   string unit=D.ByRow?"序号":"时间 (秒)";
   if(colCount<pins.Count){
    unit=D.ByRow?"序号":"秒";
    Arrow(g,new Rectangle(x,top,23,step),-colCount,0,readLeft>0);
    Arrow(g,new Rectangle(x+nameWidth-23,top,23,step),colCount,0,readLeft+colCount<pins.Count);
   }
   Label(g,unit,Muted,new Rectangle(x,top,nameWidth,step),center,Chart.Fonts.Readings);
   for(int r=0;r<rowCount;r++){
    string key=rowKeys[readTop+r];
    int y=top+(r+1)*step;
    bool axis=IsAbscissa(key);
    Color color=axis?Muted:Chart.Hidden.Contains(key)?Color.Silver:Hue(key);
    if(!axis)legend[new Rectangle(x,y,nameWidth,step)]=key;
    var stroke=axis?null:Chart.Curve(key);
    using(var pen=axis?new Pen(color,2):Plot.SeriesPen(color,stroke.Pixels(g.DpiX),Chart.Dots?0:stroke.Pattern))
     g.DrawLine(pen,x+6,y+step/2,x+18,y+step/2);
    Label(g,axis?"X · "+key:Chart.Legend.Caption(key),color,new Rectangle(x+21,y,nameWidth-23,step),TextFormatFlags.Left,Chart.Fonts.Readings);
   }
   for(int j=0;j<colCount;j++){
    var pin=pins[readLeft+j];
    int start=ColumnEdge(j),w=ColumnEdge(j+1)-start;
    if(pin==Clock.ActivePin)g.FillRectangle(active,start,top+step,w,step*rowCount);
    g.DrawLine(rule,start,top,start,readArea.Bottom);
    string stamp=pin.Name+"   "+ReadTime(pin)+(PinVisible(pin)?"":" *");
    Label(g,stamp,pin.ReadableInk,new Rectangle(start,top,w,step),center,Chart.Fonts.Readings);
    for(int r=0;r<rowCount;r++){
     string key=rowKeys[readTop+r];
     Color color=Chart.Hidden.Contains(key)?Color.Silver:Ink;
     string number=ReadValue(pin,key);
     for(int digits=6;digits>=3&&number.Length>=8&&Chart.Fonts.Readings.Measure(g,number,ReadFace.Size)>w;digits--)
      number=DisplayValue(pin,key).ToString("G"+digits);
     Label(g,number,color,new Rectangle(start,top+(r+1)*step,w,step),center,Chart.Fonts.Readings);
    }
   }
   if(rowCount<rowKeys.Length){
    int h=readArea.Height/2;
    Arrow(g,new Rectangle(readRight,top,22,h),0,-rowCount,readTop>0);
    Arrow(g,new Rectangle(readRight,top+h,22,readArea.Height-h),0,rowCount,readTop+rowCount<rowKeys.Length);
   }
   g.DrawLine(rule,x,readArea.Bottom,readArea.Right,readArea.Bottom);
  }
 }
 void ScrollReadings(int dx,int dy){
  readLeft=Math.Max(0,Math.Min(Clock.Pins.Count-colCount,readLeft+dx));
  readTop=Math.Max(0,Math.Min(rowKeys.Length-rowCount,readTop+dy));
  SetReadTip("");Invalidate(readArea);
 }
 bool ClickReadings(MouseEventArgs e){
  if(!readArea.Contains(e.Location))return false;
  foreach(var arrow in readArrows)if(arrow.Key.Contains(e.Location)){
   if(e.Button==MouseButtons.Left)ScrollReadings(arrow.Value.X,arrow.Value.Y);
   return true;
  }
  int j=ColumnAt(e.Location);
  if(j<0||j>=Clock.Pins.Count)return false;
  var pin=Clock.Pins[j];
  Clock.SelectPin(pin);
  if(e.Button==MouseButtons.Right&&Clock.ShowPinMenu!=null)Clock.ShowPinMenu(this,e.Location,pin);
  return true;
 }
 bool WheelReadings(MouseEventArgs e){
  if(!readArea.Contains(e.Location))return false;
  int direction=e.Delta>0?-1:1;
  if(rowCount<rowKeys.Length&&((ModifierKeys&Keys.Shift)==0||colCount>=Clock.Pins.Count))
   ScrollReadings(0,direction);
  else ScrollReadings(direction,0);
  return true;
 }
 void SetReadTip(string text){
  if(lastTip==text||(readTip==null&&text==""))return;
  if(readTip==null)readTip=new ToolTip{InitialDelay=280,ReshowDelay=100};
  readTip.SetToolTip(this,text);lastTip=text;
 }
 bool HoverReadings(Point p){
  if(!readArea.Contains(p)){SetReadTip("");return false;}
  Cursor=Cursors.Hand;
  int j=ColumnAt(p),r=(p.Y-readArea.Top)/rowHeight-1;
  string key=r>=0&&r<rowCount?rowKeys[readTop+r]:null;
  if(j>=0&&j<Clock.Pins.Count){
   var pin=Clock.Pins[j];string label=pin.TagText+"   "+(D.ByRow?"序号 ":"时间 ")+Data.Num(D.T[pin.Index])+(D.ByRow?"":" 秒");
   if(key!=null)label+="\r\n"+key+"   "+(Data.Ok(DisplayValue(pin,key))?Data.Num(DisplayValue(pin,key)):"—")+(IsAbscissa(key)?"":" "+Chart.YUnit);
   if(!PinVisible(pin))label+="\r\n* 当前时间范围外";
   SetReadTip(label);
  }else if(key!=null&&p.X<readArea.Left+nameWidth)SetReadTip(key+(IsAbscissa(key)?"":"   单击切换显隐，右键设置样式或从此视图移除"));
  else SetReadTip("滚轮浏览曲线，Shift + 滚轮切换游标");
  return true;
 }
}
