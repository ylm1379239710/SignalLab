using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class LoadingWindow:Form {
 readonly Timer pulse=new Timer{Interval=30};
 readonly Bitmap wave=SignalLabStyle.Glyph("wave",SignalLabStyle.Mint);
 readonly Font title=new Font("Microsoft YaHei UI",15,FontStyle.Bold);
 readonly string message,detail;
 Func<int> rows;
 bool busy;

 public LoadingWindow(string message,string file=null){
  this.message=message;
  detail=string.IsNullOrEmpty(file)?"":Path.GetFileName(file);
  Text=AccessibleName=SignalLabInfo.Name+" · "+message;
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  BackColor=SignalLabStyle.Navy;ForeColor=Color.White;
  Font=new Font("Microsoft YaHei UI",10);DoubleBuffered=true;
  StartPosition=FormStartPosition.CenterScreen;
  AutoScaleMode=AutoScaleMode.None;
  pulse.Tick+=(o,e)=>Invalidate();
 }
 protected override void OnLoad(EventArgs e){
  float scale;
  using(var g=CreateGraphics())scale=g.DpiX/96f;
  ClientSize=new Size((int)(380*scale),(int)(146*scale));
  var bounds=Owner==null?Screen.FromHandle(Handle).WorkingArea:Owner.Bounds;
  Location=new Point(bounds.Left+(bounds.Width-Width)/2,bounds.Top+(bounds.Height-Height)/2);
  pulse.Start();
  base.OnLoad(e);
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;
  float k=ClientSize.Width/380f;
  int margin=(int)(26*k),width=ClientSize.Width-2*margin;
  var flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding;
  g.DrawImage(wave,new Rectangle(margin,(int)(22*k),(int)(30*k),(int)(30*k)));
  TextRenderer.DrawText(g,SignalLabInfo.Name,title,new Rectangle((int)(64*k),(int)(18*k),width/2,(int)(38*k)),ForeColor,flags);
  var line=new Rectangle(margin,(int)(61*k),width,(int)(26*k));
  TextRenderer.DrawText(g,message,Font,line,ForeColor,flags);
  int count=rows==null?0:rows();
  if(count>0)TextRenderer.DrawText(g,"已读取 "+count.ToString("N0")+" 行",Font,line,SignalLabStyle.Mint,flags|TextFormatFlags.Right);
  TextRenderer.DrawText(g,detail,Font,new Rectangle(margin,(int)(87*k),width,(int)(23*k)),Color.FromArgb(176,201,226),flags|TextFormatFlags.PathEllipsis);
  int y=(int)(120*k),h=Math.Max(3,(int)(4*k)),bar=width/4;
  int left=(int)((width-bar)*(.5-.5*Math.Cos(Environment.TickCount*.004)));
  using(var track=new SolidBrush(Color.FromArgb(51,78,108)))g.FillRectangle(track,margin,y,width,h);
  using(var ink=new SolidBrush(SignalLabStyle.Mint))g.FillRectangle(ink,margin+left,y,bar,h);
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(busy&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;
  base.OnFormClosing(e);
 }
 protected override void Dispose(bool disposing){
  if(disposing){pulse.Dispose();wave.Dispose();title.Dispose();}
  base.Dispose(disposing);
 }
 public static T Run<T>(Form owner,string message,string file,Func<T> read){
  return Run(owner,message,file,_=>read());
 }
 public static T Run<T>(Form owner,string message,string file,Func<Action<int>,T> read){
  int count=0;
  var task=Task.Run(()=>read(n=>System.Threading.Volatile.Write(ref count,n)));
  // Let short operations finish without flashing a dialog. The modal loop keeps painting on slow reads.
  if(!task.IsCompleted&&!((IAsyncResult)task).AsyncWaitHandle.WaitOne(80)){
   using(var window=new LoadingWindow(message,file)){
    window.rows=()=>System.Threading.Volatile.Read(ref count);
    window.busy=true;
    window.Shown+=async (o,e)=>{
     await Task.WhenAny(task);
     window.busy=false;
     window.DialogResult=DialogResult.OK;
    };
    window.ShowDialog(owner);
   }
  }
  return task.GetAwaiter().GetResult();
 }
}