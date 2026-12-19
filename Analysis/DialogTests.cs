using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
partial class StageDialog {
 internal void ExerciseModes(Action<bool,string> check,Action<string> capture){
  var original=Bounds;
  check(FormBorderStyle==FormBorderStyle.None&&Size==ClientSize&&windowBar.Top==0&&
   windowBar.Height==Px(46)&&windowButtons.Right==ClientSize.Width&&
   HitAt(new Point(Px(70),Px(22)))==DragCaption&&HitAt(new Point(1,Height-1))==BottomLeft,"弹窗标题和缩放区");
  maximizeButton.PerformClick();Application.DoEvents();
  check(Bounds==Screen.FromControl(this).WorkingArea&&windowBar.Width==Width,"最大化弹窗");
  maximizeButton.PerformClick();Application.DoEvents();
  check(Bounds==original&&title.PointToScreen(Point.Empty).Y>=PointToScreen(windowBar.Bounds.Location).Y+windowBar.Height,"还原弹窗");
  var parent=count.Parent;
  var location=modes[0].PointToScreen(Point.Empty);
  Action<int> select=index=>{
   modes[index].PerformClick();Application.DoEvents();
   check(selectedMode==index&&modes[index].Checked&&modes.Count(t=>t.Checked)==1&&
     start.Visible==(index==0)&&end.Visible==(index==0)&&minimum.Visible==(index!=0)&&
     count.Visible==(index==1)&&custom.Visible==(index==2)&&count.Parent==parent&&
     modes[0].PointToScreen(Point.Empty)==location,"切换到"+modes[index].Text);
   Preview();
  };
  start.Text="2";end.Text="6";
  select(1);
  tests[0][0].SelectedItem="目标速度";tests[0][1].SelectedItem=">=";tests[0][2].Text="11";
  minimum.Text="3";Preview();
  check(intervals.Rows.Count==2&&Build().Expr=="[目标速度]>=11","按条件预览");
  capture("stage-conditions");
  select(0);
  check(intervals.Rows.Count==1&&Build().Expr==Timed("阶段",2,6).Expr,"按时间预览");
  capture("stage-time");
  select(1);
  count.SelectedIndex=9;Application.DoEvents();
  fields.ScrollControlIntoView(ruleFields[9]);Application.DoEvents();
  check(ruleFields.All(c=>c.Visible)&&fields.VerticalScroll.Visible&&!fields.HorizontalScroll.Visible,"十条条件滚动");
  select(2);custom.Text="[速度]>5";Preview();
  check(intervals.Rows.Count>0&&Build().Expr==custom.Text,"自定义预览");
  capture("stage-custom");
  select(1);
  check(count.SelectedIndex==9&&fields.AutoScrollPosition.Y==0&&tests[0][2].Text=="11","条件回填");
  count.SelectedIndex=1;tests[1][0].SelectedItem="速度";tests[1][2].Text="10";Preview();
  check(intervals.Rows.Count==2&&Build().Expr.Contains("[速度]>10"),"多条件预览");
  select(2);check(custom.Text=="[速度]>5","保留自定义条件");
  custom.Text="[";minimum.Text="无效";Preview();
  check(intervals.Rows.Count==0,"无效规则清空预览");
  select(0);select(1);select(0);
  Recipe saved=null;SaveRule=r=>saved=r;
  Submit();
  check(saved!=null&&saved.Kind=="时间分段"&&saved.Expr==Timed("阶段",2,6).Expr&&intervals.Rows.Count==1,"仅保存当前模式");
 }
}
partial class MainForm {
 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
 [DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr hwnd);
 [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
 [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
 void FrameImage(string dir,string name,Action<bool,string> check){
  int middle=Height/2,split=signalPane.Right;
  var samples=new[]{new Point(2,1),new Point(Width/2,2),new Point(2,middle),
   new Point(Width-3,middle),new Point(Width/2,Height-2),new Point(split-1,middle),new Point(split+1,middle)};
  var expected=new[]{SignalLabStyle.Navy,SignalLabStyle.Navy,Color.White,SignalLabStyle.Tint,Color.White,Color.White,SignalLabStyle.Tint};
  IntPtr live=GetWindowDC(Handle);
  try{
   var rgb=samples.Select(pt=>GetPixel(live,pt.X,pt.Y)).ToArray();
   File.AppendAllText(Path.Combine(dir,"edges.txt"),name+" "+string.Join(" ",rgb.Select(c=>c.ToString("X6")))+Environment.NewLine);
  }finally{ReleaseDC(Handle,live);}
  using(var image=new Bitmap(Width,Height)){
   using(var g=Graphics.FromImage(image)){
    var dc=g.GetHdc();
    try{if(!PrintWindow(Handle,dc,2))throw new Exception("PrintWindow");}
    finally{g.ReleaseHdc(dc);}
   }
   image.Save(Path.Combine(dir,name+".png"),ImageFormat.Png);
   check(samples.Select((pt,i)=>image.GetPixel(pt.X,pt.Y).ToArgb()==expected[i].ToArgb()).All(ok=>ok),name+" 窗口边缘与信号栏");

  }
 }
 internal static void DialogTests(string dir){
  var file=Path.Combine(dir,"dialogs.txt");
  File.WriteAllText(file,"");
  Action<bool,string> check=(ok,item)=>{
   if(!ok)throw new Exception("窗口测试失败 "+item);
   File.AppendAllText(file,"PASS "+item+Environment.NewLine);
  };
  using(var f=new MainForm()){
   f.Show();Application.DoEvents();
   f.LoadFile(Path.Combine(Root,"demo.csv"));Application.DoEvents();
   f.FrameImage(dir,"frame-current",check);
   using(var dialog=new StageDialog(f.data,f.Signals(),f.data.Phases[0],true,null,false,new string[0])){
    Exception failure=null;
    dialog.Shown+=(o,e)=>dialog.BeginInvoke(new Action(()=>{
     try{
      f.FrameImage(dir,"frame-inactive",check);
      dialog.ExerciseModes(check,name=>CaptureDialog(dialog,dir,name));
     }catch(Exception ex){failure=ex;dialog.Close();}
    }));
    var result=dialog.ShowDialog(f);
    if(failure!=null)throw failure;
    check(result==DialogResult.OK,"分段弹窗确认关闭");
   }
   Application.DoEvents();f.UpdateTitle(true);Application.DoEvents();
   f.FrameImage(dir,"frame-restored",check);
   f.Close();
  }
 }
}
