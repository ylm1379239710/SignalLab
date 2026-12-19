using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;

partial class Scope {
 internal bool NativeLayer(int dpi){
  Refresh();
  return layer!=null&&layer.Size==ClientSize&&Math.Abs(layer.HorizontalResolution-dpi)<.1;
 }
}

partial class MainForm {
 [DllImport("user32.dll")] static extern bool IsProcessDPIAware();
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam);
 internal static void ScreenTests(string dir){
  using(var f=new MainForm()){
   var file=Path.Combine(dir,"screen.txt");
   Action<bool,string> check=(ok,what)=>{
    if(!ok)throw new Exception("窗口显示检查失败  "+what);
    File.AppendAllText(file,"PASS "+what+Environment.NewLine);
   };
   f.Show();Application.DoEvents();
   var work=Screen.FromControl(f).WorkingArea;
   File.WriteAllText(file,"DPI "+f.uiDpi+"   "+work+Environment.NewLine);
   check(IsProcessDPIAware()&&f.uiDpi>=96,"native DPI");
   check(f.FormBorderStyle==FormBorderStyle.None&&f.Size==f.ClientSize,"single header");
   check(f.Text.Contains(SignalLabInfo.Name)&&f.brandLabel.Text==SignalLabInfo.Name,"SignalLab branding");
   f.ScreenImage(dir,"home");
   f.Demo();Application.DoEvents();
   f.ScreenImage(dir,"analysis");
   check(f.cards.Values.All(c=>c.Plot.NativeLayer(f.uiDpi)),"native pixel charts");
   check(f.windowBar.Height==f.Px(56)&&f.signalPane.Width==f.Px(298),"control scale");
   var initial=f.Bounds;
   var pt=f.mainStrip.PointToScreen(new Point(f.Px(18),f.Px(17)));
   var coordinate=new IntPtr((pt.X&0xffff)|(pt.Y<<16));
   check(SendMessage(f.mainStrip.Handle,HitTest,IntPtr.Zero,coordinate).ToInt32()==-1&&
    SendMessage(f.windowBar.Handle,HitTest,IntPtr.Zero,coordinate).ToInt32()==-1&&
    SendMessage(f.Handle,HitTest,IntPtr.Zero,coordinate).ToInt32()==DragCaption,"drag region");
   check(f.HitAt(f.PointToClient(f.maximizeButton.PointToScreen(new Point(10,10))))==1&&
    f.HitAt(f.PointToClient(f.mainStrip.PointToScreen(f.processTool.Bounds.Location+new Size(10,10))))==1,"buttons clickable");
   check((GetWindowLong(f.Handle,-16)&0x40000)!=0&&f.HitAt(new Point(1,1))==TopLeft&&
    f.HitAt(new Point(f.Width-1,f.Height/2))==RightEdge,"resize edges "+GetWindowLong(f.Handle,-16).ToString("X")+" "+f.Padding);
   f.maximizeButton.PerformClick();Application.DoEvents();
   check(f.WindowState==FormWindowState.Maximized&&f.Bounds==work,"maximize to work area");
   f.ScreenImage(dir,"max");
   f.maximizeButton.PerformClick();Application.DoEvents();
   check(f.Bounds==initial,"restore");
   SendMessage(f.Handle,0xA3,new IntPtr(DragCaption),coordinate);
   Application.DoEvents();
   check(f.WindowState==FormWindowState.Maximized,"double-click");
   f.RestoreOrMaximize();
   ((Button)f.windowButtons.Controls[0]).PerformClick();Application.DoEvents();
   check(f.WindowState==FormWindowState.Minimized,"minimize");
   f.WindowState=FormWindowState.Normal;Application.DoEvents();
   check(f.Bounds==initial,"restore after minimize");
   f.Size=f.MinimumSize;Application.DoEvents();
   f.ScreenImage(dir,"compact");
   check(f.windowButtons.Right==f.windowBar.Width&&f.mainStrip.Right<=f.windowButtons.Left&&
    f.exportTool.Placement==ToolStripItemPlacement.Main,"compact navigation");
   using(var dlg=new TimeImport(Path.Combine(Root,"时间分列示例.csv"))){
    dlg.Show(f);Application.DoEvents();CaptureDialog(dlg,dir,"dialog");dlg.Close();
   }
   using(var dlg=new Processing(f.data,f.Signals(),f.ViewRange(),false,"SWITCH")){
    dlg.Show(f);Application.DoEvents();CaptureDialog(dlg,dir,"compute");dlg.Close();
   }
   ((Button)f.windowButtons.Controls[2]).PerformClick();Application.DoEvents();
   check(f.IsDisposed,"standard close");
  }
 }
}
