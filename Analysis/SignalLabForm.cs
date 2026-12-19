using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// These forms and their controls are constructed in code, in 96-DPI layout units.
// Scale geometry only. Fonts expressed in points already target the native display.
partial class SignalLabForm:Form {
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
 protected int uiDpi=96;
 bool loaded;
 internal int LayoutDpi{get{return uiDpi;}}
 protected int Px(int units){return (int)Math.Round(units*uiDpi/96.0);}
 internal static int DpiOf(Control control){
  var window=control.FindForm() as SignalLabForm;
  return window!=null?window.LayoutDpi:Math.Max(96,control.DeviceDpi);
 }
 protected static void ScaleContents(Control root, float factor){
  if(factor==1)return;
  root.Scale(new SizeF(factor,factor));
  ScaleDetails(root,factor);
 }
 static void ScaleDetails(Control root,float factor){
  var table=root as DataGridView;
  if(table!=null){
   int h=(int)Math.Round(table.RowTemplate.Height*factor);
   table.RowTemplate.Height=h;table.ColumnHeadersHeight=(int)Math.Round(table.ColumnHeadersHeight*factor);
   if(table.Rows.Count<500)foreach(DataGridViewRow row in table.Rows)row.Height=h;
   if(table.AutoSizeColumnsMode==DataGridViewAutoSizeColumnsMode.None)
    foreach(DataGridViewColumn c in table.Columns)c.Width=(int)Math.Round(c.Width*factor);
   return;
  }
  var combo=root as ComboBox;
  if(combo!=null&&combo.DropDownWidth>combo.Width)combo.DropDownWidth=(int)Math.Round(combo.DropDownWidth*factor);
  var list=root as ListBox;
  if(list!=null&&list.DrawMode==DrawMode.OwnerDrawFixed)list.ItemHeight=Math.Max(1,(int)Math.Round(list.ItemHeight*factor));
  foreach(Control c in root.Controls)ScaleDetails(c,factor);
 }
 void ResizeForDpi(int dpi,Rectangle area,Rectangle proposed){
  float factor=(float)dpi/uiDpi;
  uiDpi=dpi;
  var min=MinimumSize;
  var desired=ClientSize;
  MinimumSize=Size.Empty;
  SuspendLayout();
  try{
   ScaleContents(this,factor);
   MinimumSize=new Size(Math.Min(area.Width,(int)Math.Round(min.Width*factor)),
    Math.Min(area.Height,(int)Math.Round(min.Height*factor)));
   if(WindowState==FormWindowState.Normal){
    if(proposed.IsEmpty){
     ClientSize=new Size((int)Math.Round(desired.Width*factor),(int)Math.Round(desired.Height*factor));
     var owner=Owner==null?area:Owner.Bounds;
     proposed=new Rectangle(owner.Left+(owner.Width-Width)/2,owner.Top+(owner.Height-Height)/2,Width,Height);
    }
    int w=Math.Min(area.Width,proposed.Width),h=Math.Min(area.Height,proposed.Height);
    Bounds=new Rectangle(Math.Max(area.Left,Math.Min(proposed.X,area.Right-w)),
     Math.Max(area.Top,Math.Min(proposed.Y,area.Bottom-h)),w,h);
   }
   LayoutAtDpi();
  }finally{ResumeLayout(true);}
  Invalidate(true);
 }
 protected override void OnLoad(EventArgs e){
  if(!loaded){
   AutoScaleMode=AutoScaleMode.None;
   if(windowBar==null)InstallDialogBar();
   int dpi;
   try{dpi=(int)GetDpiForWindow(Handle);}
   catch(EntryPointNotFoundException){using(var g=CreateGraphics())dpi=(int)g.DpiX;}
   ResizeForDpi(Math.Max(96,dpi),Screen.FromHandle(Handle).WorkingArea,Rectangle.Empty);
   loaded=true;
  }
  base.OnLoad(e);
 }
 [StructLayout(LayoutKind.Sequential)]
 struct Rect {public int Left,Top,Right,Bottom;}
 bool ProcessDpi(ref Message m){
  if(m.Msg==0x02E0&&loaded&&m.LParam!=IntPtr.Zero){ // WM_DPICHANGED
   int dpi=(int)(m.WParam.ToInt64()&65535);
   if(dpi>=96&&dpi!=uiDpi){
    var r=(Rect)Marshal.PtrToStructure(m.LParam,typeof(Rect));
    var bounds=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
    ResizeForDpi(dpi,Screen.FromRectangle(bounds).WorkingArea,bounds);
    return true;
   }
  }
  return false;
 }
}
