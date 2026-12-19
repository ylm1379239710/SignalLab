using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

static class SignalLabStyle {
 public static readonly Color Navy=Color.FromArgb(21,40,65), Ink=Color.FromArgb(26,48,74),
  Grey=Color.FromArgb(85,106,128),Tint=Color.FromArgb(236,242,248), Blue=Color.FromArgb(24,97,192),
  Mint=Color.FromArgb(93,226,198),Teal=Color.FromArgb(0,116,108),Wash=Color.FromArgb(229,240,254);
 public static Bitmap Glyph(string shape,Color color){
  var b=new Bitmap(48,48);
  using(var g=Graphics.FromImage(b))
  using(var p=new Pen(color,1.8f)){
   g.ScaleTransform(2,2);g.SmoothingMode=SmoothingMode.AntiAlias;p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
   switch(shape){
    case "search":g.DrawEllipse(p,4,4,12,12);g.DrawLine(p,15,15,20,20);break;
    case "open":
     g.DrawLines(p,new[]{new Point(3,17),new Point(3,5),new Point(9,5),new Point(11,8),new Point(20,8)});
     g.DrawPolygon(p,new[]{new Point(3,19),new Point(6,11),new Point(22,11),new Point(19,19)});break;
    case "export":g.DrawLine(p,12,14,12,3);g.DrawLine(p,12,3,7,8);g.DrawLine(p,12,3,17,8);
     g.DrawLines(p,new[]{new Point(4,14),new Point(4,20),new Point(20,20),new Point(20,14)});break;
    case "wave":
     p.Width=2.2f;g.DrawLines(p,new[]{new Point(1,13),new Point(5,13),new Point(9,3),new Point(13,21),new Point(17,9),new Point(20,13),new Point(23,13)});break;
   }
  }
  return b;
 }
 public static void StyleButton(Button b,bool primary=false){
  b.FlatStyle=FlatStyle.Flat;b.Cursor=Cursors.Hand;b.UseVisualStyleBackColor=false;
  b.ForeColor=primary?Color.White:Ink;
  b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(20,79,165):Wash;
  b.FlatAppearance.MouseDownBackColor=primary?Color.FromArgb(17,66,138):Color.FromArgb(213,231,254);
  Action update=()=>{
   b.BackColor=!b.Enabled?Tint:primary?Blue:Color.White;
   b.FlatAppearance.BorderColor=primary&&b.Enabled?Blue:Color.FromArgb(207,219,231);
  };
  update();b.EnabledChanged+=(o,e)=>update();
 }
 public static Button Button(string label,Action run,bool primary=false){
  var b=new Button{Text=label,Height=36,Width=103};
  StyleButton(b,primary);b.Click+=(o,e)=>run();return b;
 }
 public static void Table(DataGridView grid){
  grid.EnableHeadersVisualStyles=false;grid.BackgroundColor=Color.White;grid.BorderStyle=BorderStyle.None;
  grid.RowHeadersVisible=false;grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
  grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;grid.GridColor=Tint;
  grid.RowTemplate.Height=33;grid.ColumnHeadersHeight=38;
  grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(228,237,248);
  grid.ColumnHeadersDefaultCellStyle.ForeColor=Ink;grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=grid.ColumnHeadersDefaultCellStyle.BackColor;
  grid.DefaultCellStyle.Padding=new Padding(4,0,4,0);
  grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(248,250,253);
  grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(218,235,255);grid.DefaultCellStyle.SelectionForeColor=Blue;
 }
}

// The start panel is a real drop target. Its illustration is drawn at the current window size.
sealed class StartPanel:Panel {
 readonly Button open,demo;
 readonly Label title,detail,tip;
 readonly Font heading=new Font("Microsoft YaHei UI",21,FontStyle.Bold);
 public StartPanel(Action choose,Action sample,Action find){
  Dock=DockStyle.Fill;AllowDrop=true;DoubleBuffered=true;ResizeRedraw=true;BackColor=SignalLabStyle.Tint;
  title=new Label{Text="打开数据或工程",Font=heading,ForeColor=SignalLabStyle.Ink,AutoSize=true};
  detail=new Label{Text="可拖入 TXT、CSV、TSV 或工程，也可按 Ctrl+V 粘贴表格。",AutoSize=true,ForeColor=SignalLabStyle.Grey};
  open=SignalLabStyle.Button("打开文件",choose,true);demo=SignalLabStyle.Button("试用示例",sample);
  tip=new Label{Text="Ctrl + K    查找功能和快捷键",ForeColor=SignalLabStyle.Blue,Cursor=Cursors.Hand,AutoSize=true};
  tip.Click+=(o,e)=>find();
  foreach(Control c in new Control[]{title,detail,open,demo,tip}){
   if(c is Label)c.BackColor=Color.White;
   Controls.Add(c);
  }
  Resize+=(o,e)=>PositionItems();FontChanged+=(o,e)=>PositionItems();
 }
 int U(int n){return (int)Math.Round(n*SignalLabForm.DpiOf(this)/96.0);}
 Rectangle Card{get{int w=Math.Min(U(920),Math.Max(U(400),Width-U(80))),h=Math.Min(U(420),Math.Max(U(280),Height-U(48)));
  return new Rectangle((Width-w)/2,(Height-h)/2,w,h);}}
 internal void PositionItems(){
  var r=Card;int x=r.Left+U(51),y=r.Top+r.Height/2;
  title.Location=new Point(x,y-U(91));detail.Location=new Point(x+U(3),y-U(30));
  open.SetBounds(x+U(4),y+U(24),U(135),U(43));demo.SetBounds(x+U(151),y+U(24),U(120),U(43));tip.Location=new Point(x+U(2),y+U(94));
  Invalidate();
 }
 protected override void Dispose(bool disposing){if(disposing)heading.Dispose();base.Dispose(disposing);}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;var r=Card;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  g.FillRectangle(Brushes.White,r);g.DrawRectangle(Pens.Gainsboro,r);
  if(r.Width<U(780))return;
  int w=(int)(r.Width*.42),x=r.Right-w;
  var side=new Rectangle(x,r.Top,w,r.Height);
  using(var bg=new LinearGradientBrush(side,SignalLabStyle.Navy,Color.FromArgb(29,66,101),50))g.FillRectangle(bg,side);
  using(var grid=new Pen(Color.FromArgb(21,Color.White))){
   for(int j=1;j<10;j++)g.DrawLine(grid,x+j*w/10,r.Top,x+j*w/10,r.Bottom);
   for(int j=1;j<12;j++)g.DrawLine(grid,x,r.Top+j*r.Height/12,r.Right,r.Top+j*r.Height/12);
  }
  g.SetClip(side);
  for(int line=0;line<2;line++){
   var pts=new PointF[w];
   for(int i=0;i<w;i++){
    double t=(double)i/w;
    double step=t<.19?0:t<.68?1:0;
    double u=t<.68?t-.19:t-.68;
    double curve=u<0?0:step+(step==1?-1:1)*Math.Exp(-15*u)*Math.Cos(43*u);
    pts[i]=new PointF(x+i,r.Top+(float)((.71-.35*(line==0?step:curve))*r.Height));
   }
   using(var pen=new Pen(line==0?Color.FromArgb(130,190,255):SignalLabStyle.Mint,line==0?1.7f:2.7f)){
    if(line==0)pen.DashStyle=DashStyle.Dash;
    g.DrawLines(pen,pts);
   }
  }
  g.ResetClip();
 }
}
