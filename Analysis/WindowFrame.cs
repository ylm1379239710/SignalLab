using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class SignalLabForm {
 const int DialogBarHeight=46;
 public bool FixedSize {get;set;}
 public SignalLabForm(){
  FormBorderStyle=FormBorderStyle.None;
  ForeColor=SignalLabStyle.Ink;BackColor=Color.White;
  SetStyle(ControlStyles.ResizeRedraw|ControlStyles.OptimizedDoubleBuffer,true);
 }
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref uint value,int size);
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  // Windows 11 can remove the system accent outline independently of the shadow.
  uint none=0xFFFFFFFE;
  try{DwmSetWindowAttribute(Handle,34,ref none,4);}
  catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
 }

 protected const int HitTest=0x84,GetMinMax=0x24,CalculateClient=0x83;
 protected const int DragCaption=2,LeftEdge=10,RightEdge=11,TopEdge=12,TopLeft=13,TopRight=14,
  BottomEdge=15,BottomLeft=16,BottomRight=17;
 protected Panel windowBar,windowButtons;
 protected ToolStrip mainStrip;
 protected ToolStripLabel brandLabel;
 protected Button maximizeButton;

 readonly ToolTip windowTips=new ToolTip();
 protected override CreateParams CreateParams{
  get{
   var cp=base.CreateParams;
   // Keep native resizing, system menu, taskbar and snap behavior.
   cp.Style|=0x00080000; // WS_SYSMENU
   if(!FixedSize&&MaximizeBox)cp.Style|=0x00010000;
   if(MinimizeBox)cp.Style|=0x00020000;
   // WM_NCCALCSIZE removes the frame insets. Add WS_THICKFRAME to the HWND at
   // creation only, so WinForms won't add them again when restoring client bounds.
   if(!FixedSize&&!IsHandleCreated)cp.Style|=0x00040000;
   return cp;
  }
 }
 static Point ClientPoint(Control target,IntPtr coordinate){
  long pos=coordinate.ToInt64();
  return target.PointToClient(new Point(unchecked((short)pos),unchecked((short)(pos>>16))));
 }
 // Let Windows process title dragging and double-clicks, without intercepting tools.
 protected sealed class HeaderPanel:Panel {
  protected override void WndProc(ref Message m){
   if(m.Msg==HitTest){
    var child=GetChildAtPoint(ClientPoint(this,m.LParam));
    if(child==null){m.Result=new IntPtr(-1);return;}
    var strip=child as HeaderStrip;
    if(strip!=null&&strip.DragArea(ClientPoint(strip,m.LParam))){m.Result=new IntPtr(-1);return;}
   }
   base.WndProc(ref m);
  }
 }
 protected sealed class HeaderStrip:ToolStrip {
  public bool DragArea(Point p){
   if(!ClientRectangle.Contains(p)||OverflowButton.Visible&&OverflowButton.Bounds.Contains(p))return false;
   var item=GetItemAt(p);
   return item==null||item is ToolStripLabel;
  }
  protected override void WndProc(ref Message m){
   if(m.Msg==HitTest&&DragArea(ClientPoint(this,m.LParam))){m.Result=new IntPtr(-1);return;}
   base.WndProc(ref m);
  }
 }
 [StructLayout(LayoutKind.Sequential)]
 struct LimitsInfo {public Point Reserved,Maximum,MaxPosition,MinTrack,MaxTrack;}
 protected int HitAt(Point pt){
  if(!FixedSize&&WindowState==FormWindowState.Normal){
   int edge=Px(4),corner=Math.Max(edge,Px(10));
   bool left=pt.X<edge,right=pt.X>=ClientSize.Width-edge;
   bool top=pt.Y<edge,bottom=pt.Y>=ClientSize.Height-edge;
   if(left||right||top||bottom){
    if(pt.Y<corner&&pt.X<corner)return TopLeft;
    if(pt.Y<corner&&pt.X>=ClientSize.Width-corner)return TopRight;
    if(pt.Y>=ClientSize.Height-corner&&pt.X<corner)return BottomLeft;
    if(pt.Y>=ClientSize.Height-corner&&pt.X>=ClientSize.Width-corner)return BottomRight;
    return left?LeftEdge:right?RightEdge:top?TopEdge:BottomEdge;
   }
  }
  if(windowBar!=null&&windowBar.Bounds.Contains(pt)){
   Point local=windowBar.PointToClient(PointToScreen(pt));
   if(windowButtons!=null&&windowButtons.Bounds.Contains(local))return 1;
   if(mainStrip==null||((HeaderStrip)mainStrip).DragArea(mainStrip.PointToClient(PointToScreen(pt))))return DragCaption;
  }
  return 1;
 }
 protected override void WndProc(ref Message m){
  // WinForms updates its native style on text and layout changes. Keep the
  // resize style on the window, while the managed client inset remains zero.
  if(!FixedSize&&m.Msg==0x007c&&m.WParam.ToInt32()==-16&&m.LParam!=IntPtr.Zero){
   Marshal.WriteInt32(m.LParam,4,Marshal.ReadInt32(m.LParam,4)|0x40000);
  }
  // Block default non-client painting on activation, resizing and theme changes.
  // WS_THICKFRAME still provides Windows' native edge drag and snap behavior.
  if(m.Msg==CalculateClient||m.Msg==0x85||m.Msg==0xAE||m.Msg==0xAF){m.Result=IntPtr.Zero;return;}
  if(m.Msg==0x86)m.LParam=new IntPtr(-1); // WM_NCACTIVATE without repainting a classic frame
  if(ProcessDpi(ref m))return;
  if(m.Msg==HitTest){m.Result=new IntPtr(HitAt(ClientPoint(this,m.LParam)));return;}
  base.WndProc(ref m);
  if(m.Msg==GetMinMax&&m.LParam!=IntPtr.Zero&&IsHandleCreated){
   // A borderless maximized window must still leave the taskbar accessible.
   var screen=Screen.FromHandle(Handle);
   var area=screen.WorkingArea;
   var info=(LimitsInfo)Marshal.PtrToStructure(m.LParam,typeof(LimitsInfo));
   info.MaxPosition=new Point(area.Left-screen.Bounds.Left,area.Top-screen.Bounds.Top);
   info.Maximum=new Point(area.Width,area.Height);
   Marshal.StructureToPtr(info,m.LParam,false);
  }
 }
 protected void RestoreOrMaximize(){
  if(!FixedSize&&MaximizeBox)WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;
 }
 Button WindowButton(int slot,string title,Action run){
  var b=new Button{FlatStyle=FlatStyle.Flat,BackColor=SignalLabStyle.Navy,ForeColor=Color.White,TabStop=false,
   AccessibleName=title,UseVisualStyleBackColor=false};
  b.FlatAppearance.BorderSize=0;
  b.FlatAppearance.MouseOverBackColor=slot==2?Color.FromArgb(207,49,62):Color.FromArgb(47,72,102);
  b.FlatAppearance.MouseDownBackColor=slot==2?Color.Firebrick:Color.FromArgb(64,90,124);
  b.Click+=(o,e)=>run();
  b.Paint+=(o,e)=>{
   int r=Px(5),x=b.Width/2-r,y=b.Height/2-r,w=2*r;
   var g=e.Graphics;
   using(var p=new Pen(Color.White,Math.Max(1,Px(1)))){
    if(slot==0)g.DrawLine(p,x,y+r,x+w,y+r);
    else if(slot==1){
     if(WindowState==FormWindowState.Maximized){
      int d=Px(3);
      g.DrawRectangle(p,x,y+d,w-d,w-d);
      g.DrawLines(p,new[]{new Point(x+d,y+d),new Point(x+d,y),new Point(x+w,y),new Point(x+w,y+w-d),new Point(x+w-d,y+w-d)});
     }else g.DrawRectangle(p,x,y,w,w);
    }else{
     g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
     g.DrawLine(p,x,y,x+w,y+w);g.DrawLine(p,x+w,y,x,y+w);
    }
   }
  };
  windowTips.SetToolTip(b,title);
  windowButtons.Controls.Add(b);return b;
 }
 void InstallDialogBar(){
  // Keep each dialog's original content area and tab order.
  SuspendLayout();
  try{
   int edge=FixedSize?0:4;
   ClientSize=new Size(ClientSize.Width,ClientSize.Height+DialogBarHeight);
   if(!MinimumSize.IsEmpty)MinimumSize=new Size(MinimumSize.Width,MinimumSize.Height+DialogBarHeight);
   Padding=new Padding(Math.Max(edge,Padding.Left),Padding.Top+DialogBarHeight,
    Math.Max(edge,Padding.Right),Math.Max(edge,Padding.Bottom));
   foreach(Control c in Controls)if(c.Dock==DockStyle.None)c.Top+=DialogBarHeight;
   var bar=new HeaderPanel{BackColor=SignalLabStyle.Navy,Height=DialogBarHeight,Width=ClientSize.Width,TabStop=false};
   var icon=SignalLabStyle.Glyph("wave",SignalLabStyle.Mint);
   var heading=new Font(Font.FontFamily,11,FontStyle.Bold);
   bar.Disposed+=(o,e)=>{heading.Dispose();icon.Dispose();};
   bar.Paint+=(o,e)=>{
    int size=Px(19),x=Px(43);
    e.Graphics.DrawImage(icon,Px(16),(bar.Height-size)/2,size,size);
    var area=new Rectangle(x,0,Math.Max(0,windowButtons.Left-x-Px(8)),bar.Height);
    TextRenderer.DrawText(e.Graphics,Text,heading,area,Color.White,TextFormatFlags.VerticalCenter|
     TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
   };
   TextChanged+=(o,e)=>bar.Invalidate();
   InstallWindowBar(bar,null,null);
   Controls.Add(bar);bar.BringToFront();
  }finally{ResumeLayout(true);}
 }
 protected void InstallWindowBar(Panel head,ToolStrip strip,ToolStripLabel brand){
  mainStrip=strip;brandLabel=brand;windowBar=head;
  windowButtons=new Panel{Dock=DockStyle.Right,BackColor=SignalLabStyle.Navy};
  if(MinimizeBox)WindowButton(0,"最小化",()=>WindowState=FormWindowState.Minimized);
  if(MaximizeBox&&!FixedSize)maximizeButton=WindowButton(1,"最大化",RestoreOrMaximize);
  WindowButton(2,"关闭",Close);
  windowButtons.Width=windowButtons.Controls.Count*Px(44);
  head.Controls.Add(windowButtons);
  windowButtons.Resize+=(o,e)=>PositionButtons();
  Resize+=(o,e)=>UpdateFrame();
  Disposed+=(o,e)=>windowTips.Dispose();
  UpdateFrame();PositionButtons();
 }
 void PositionButtons(){
  int width=windowButtons.Width/windowButtons.Controls.Count;
  for(int i=0;i<windowButtons.Controls.Count;i++)windowButtons.Controls[i].SetBounds(i*width,0,width,windowButtons.Height);
 }
 void UpdateFrame(){
  if(WindowState==FormWindowState.Minimized||windowButtons==null)return;
  bool full=WindowState==FormWindowState.Maximized;
  if(mainStrip!=null){
   var pad=new Padding(full?0:Px(4));
   if(Padding!=pad)Padding=pad;
  }else{
   windowBar.SetBounds(0,0,ClientSize.Width,Px(DialogBarHeight));
   windowBar.Invalidate();
  }
  if(maximizeButton==null)return;
  string title=full?"还原":"最大化";
  if(maximizeButton.AccessibleName!=title){
   maximizeButton.AccessibleName=title;windowTips.SetToolTip(maximizeButton,title);
   maximizeButton.Invalidate();
  }
 }
 protected virtual void LayoutAtDpi(){
  UpdateFrame();
  windowButtons.Width=windowButtons.Controls.Count*Px(44);PositionButtons();
 }
}

partial class MainForm {
 Action layoutNavigation;
 protected override void OnPaintBackground(PaintEventArgs e){
  base.OnPaintBackground(e);
  if(windowBar==null||Padding.Top==0)return;
  // The resize targets visually continue the adjacent surfaces.
  using(var brush=new SolidBrush(SignalLabStyle.Navy))e.Graphics.FillRectangle(brush,0,0,Width,windowBar.Bottom);
  if(signalPane!=null&&signalPane.Visible)e.Graphics.FillRectangle(Brushes.White,0,windowBar.Bottom,Padding.Left,signalPane.Height);
  e.Graphics.FillRectangle(Brushes.White,0,Height-Padding.Bottom-Px(33),Width,Padding.Bottom+Px(33));
 }
 protected override void LayoutAtDpi(){
  base.LayoutAtDpi();
  layoutNavigation();
  startPanel.PositionItems();
  for(int i=0;i<3;i++)pinList.Columns[i].Width=Px(new[]{70,90,94}[i]);
  FitColumns();UpdateSelection();
  foreach(var card in cards.Values){
   card.UpdateTitleFont();
   if(card.Plot!=null)card.Plot.RefreshLayer();
  }
  Arrange();
 }
}
