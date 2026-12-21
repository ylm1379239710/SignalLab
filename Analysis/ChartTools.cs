using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class ViewCard {
 bool compactTools;
 internal Button legendHome,readingsButton, zoomInButton, zoomOutButton, resetButton, sizeButton, deleteButton;
 public Action<bool> AllReadings;
 public void SetReadings(bool on){
  if(Spec.ShowReadings==on)return;
  Spec.ShowReadings=on;SyncChartTools();
  if(Plot!=null)Plot.RefreshLayer();
 }
 Button AddTool(string name,string hint,Action action,Action<Graphics,Button> paint,int width=27){
  var b=new Button{AccessibleName=name,Width=width,Dock=DockStyle.Right,FlatStyle=FlatStyle.Flat,
   TabStop=false,Cursor=Cursors.Hand,ForeColor=Color.FromArgb(53,83,115),BackColor=Color.Transparent};
  b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(203,225,250);
  b.FlatAppearance.MouseDownBackColor=Color.FromArgb(181,213,248);
  b.Paint+=(sender,e)=>{e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;paint(e.Graphics,b);};
  b.Click+=(sender,e)=>{SelectCard();action();};
  tips.SetToolTip(b,hint);bar.Controls.Add(b);return b;
 }
 void AddChartTools(){
  legendHome=AddTool("图例复位","只将图例移回上方，保留名称、字体和线条设置",()=>Plot.RestoreLegend(),
   (g,b)=>TextRenderer.DrawText(g,compactTools?"复位":"图例复位",Font,b.ClientRectangle,Color.FromArgb(19,89,155),
    TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine),74);
  readingsButton=AddTool("游标读数","显示游标时间与各曲线值。Shift + 单击同步所有图表",()=>{
   if((ModifierKeys&Keys.Shift)!=0)AllReadings(!Spec.ShowReadings);
   else SetReadings(!Spec.ShowReadings);
  },DrawSwitch,77);
  zoomInButton=AddTool("放大","放大横轴，时序图同步缩放",()=>Plot.ZoomAxis(.7),(g,b)=>DrawSymbol(g,b,'+'));
  zoomOutButton=AddTool("缩小","缩小横轴，时序图同步缩放",()=>Plot.ZoomAxis(1/.7),(g,b)=>DrawSymbol(g,b,'-'));
  resetButton=AddTool("复位","恢复坐标范围，保留游标",()=>Plot.RestoreRange(),(g,b)=>DrawSymbol(g,b,'R'));
  sizeButton=AddTool("放大视图","放大视图 / 还原大小",()=>ToggleSize(),(g,b)=>DrawSymbol(g,b,maximized?'D':'S'));
  deleteButton=AddTool("删除图表","删除这张图，保留数据。按 Ctrl+Z 恢复",()=>RemoveCard(),(g,b)=>DrawSymbol(g,b,'X'));
  deleteButton.FlatAppearance.MouseOverBackColor=Color.FromArgb(255,222,222);
 }
 internal void SyncChartTools(){
  bool hasCurves=Spec.Columns.Length>0;
  bool home=hasCurves&&Spec.Legend.Inside;
  int dpi=SignalLabForm.DpiOf(this);
  compactTools=Width<(home?344:270)*dpi/96;
  int width=(compactTools?22:27)*dpi/96;
  legendHome.Width=(compactTools?40:74)*dpi/96;
  readingsButton.Width=(compactTools?36:77)*dpi/96;
  zoomInButton.Width=zoomOutButton.Width=resetButton.Width=sizeButton.Width=deleteButton.Width=width;
  legendHome.Visible=home;
  readingsButton.Visible=zoomInButton.Visible=zoomOutButton.Visible=resetButton.Visible=hasCurves;
  readingsButton.AccessibleDescription=Spec.ShowReadings?"已开启":"已关闭";
  sizeButton.AccessibleName=maximized?"还原视图":"放大视图";
  readingsButton.Invalidate();sizeButton.Invalidate();
 }
 void DrawSwitch(Graphics g,Button b){
  bool on=Spec.ShowReadings;
  float scale=SignalLabForm.DpiOf(b)/96f;
  int y=b.Height/2,x=b.Width-(int)Math.Round(34*scale);
  var color=on?Color.FromArgb(16,107,192):Color.FromArgb(152,169,188);
  if(!compactTools)TextRenderer.DrawText(g,"读数",Font,new Rectangle(0,0,x,b.Height),on?color:b.ForeColor,
   TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
  var saved=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);x=y=0;
  using(var brush=new SolidBrush(color)){
   g.FillEllipse(brush,x,y-7,14,14);g.FillEllipse(brush,x+12,y-7,14,14);
   g.FillRectangle(brush,x+7,y-7,12,14);
  }
  g.FillEllipse(Brushes.White,x+(on?14:2),y-5,10,10);g.Restore(saved);
 }
 static void DrawSymbol(Graphics g,Button b,char icon){
  float scale=SignalLabForm.DpiOf(b)/96f;
  var saved=g.Save();g.TranslateTransform(b.Width/2,b.Height/2);g.ScaleTransform(scale,scale);
  const int x=0,y=0;
  using(var pen=new Pen(b.ForeColor,1.55f)){
   if(icon=='+'||icon=='-'){
    g.DrawLine(pen,x-6,y,x+6,y);
    if(icon=='+')g.DrawLine(pen,x,y-6,x,y+6);
   }else if(icon=='R'){
    g.DrawArc(pen,x-6,y-6,12,12,205,302);
    g.DrawLines(pen,new[]{new Point(x-6,y-7),new Point(x-6,y-2),new Point(x-1,y-2)});
   }else if(icon=='S'){
    g.DrawRectangle(pen,x-6,y-5,12,10);
   }else if(icon=='D'){
    g.DrawRectangle(pen,x-6,y-3,9,9);
    g.DrawLines(pen,new[]{new Point(x-3,y-4),new Point(x-3,y-6),new Point(x+6,y-6),new Point(x+6,y+3),new Point(x+4,y+3)});
   }else{
    g.DrawLine(pen,x-5,y-5,x+5,y+5);g.DrawLine(pen,x-5,y+5,x+5,y-5);
   }
  }
  g.Restore(saved);
 }
}

partial class Scope {
 public void ZoomAxis(double factor){
  if(layer==null&&Width>=140&&Height>=70)Build();
  if(layer==null||box.IsEmpty)return;
  Zoom(new Point(box.Left+box.Width/2,box.Top+box.Height/2),factor,false);
 }
 public void RestoreRange(){
  Reset();if(!XY)Clock.Reset();
 }
}
