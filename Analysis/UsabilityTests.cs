using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
 static void CaptureDialog(Form f,string folder,string title){
  Application.DoEvents();
  using(var image=new Bitmap(f.Width,f.Height)){
   f.DrawToBitmap(image,new Rectangle(0,0,f.Width,f.Height));image.Save(Path.Combine(folder,title+".png"),ImageFormat.Png);
  }
 }
 void TestWorkflow(string folder){
  Action<bool,string> check=(ok,title)=>{if(!ok)throw new Exception("工作区 "+title);};
  Demo();Application.DoEvents();
  Size=new Size(1330,870);Apply(Plot.Read(Path.Combine(Root,"游标标注示例.json")));
  check(Processing.Operations().Count>=106,"工具清单");
  var op=Actions();
  using(var dlg=new FindDialog(op)){
   dlg.Show(this);dlg.input.Text="低通";Application.DoEvents();
   check(((Shortcut)dlg.list.SelectedItem).Title=="低通滤波","查找滤波");
   dlg.input.Text="switch";check(((Shortcut)dlg.list.SelectedItem).Title.StartsWith("SWITCH"),"查找 Excel");
   dlg.input.Text="导出";CaptureDialog(dlg,folder,"find");dlg.Close();
  }
  var numeric=new SignalSummary(new[]{0d,1,3,4,7},new[]{1d,3,5,double.NaN,9},new Span{End=4});
  check(numeric.Count==4&&numeric.Missing==1&&numeric.Area==10&&numeric.MinAt==0&&numeric.MaxAt==4&&
   numeric.Mean==4.5&&Math.Abs(numeric.Rms-Math.Sqrt(29))<1e-9&&numeric.Delta==8,"不均匀采样与缺测");
  using(var dialog=new ReportWindow(this,true)){dialog.Show(this);Application.DoEvents();dialog.CheckReport(folder);dialog.Close();}
  SetSignalMode(2);check(columns.Items.Count>0&&columns.Items.Count==plan.Steps.Count,"计算列");
  SetSignalMode(0);search.Text="加 速度";check(columns.Items.Count==2,"多词");
  Check(true);search.Clear();SetSignalMode(1);check(columns.Items.Count==2&&overlayTool.Visible,"勾选筛选");
  overlayTool.PerformClick();check(Current().Columns.Contains("加速度X"),"叠加");
  Check(false);check(signalMode==0&&marked.Count==0,"清空");
  ToggleFocus();check(!signalPane.Visible&&!playerPane.Visible,"专注模式");ToggleFocus();
  phase.SelectedIndex=1;clock.Range(9,11);var old=plan;var original=data;
  string file=Path.Combine(folder,"mismatch.csv");File.WriteAllText(file,"t,a\n0,2\n1,3\n");
  bool failed=false;try{Reuse(file);}catch{failed=true;}
  check(failed&&plan==old&&data==original&&clock.Left==9,"切换失败保留工作区");
  var zoomed=Current();
  cards[zoomed].Plot.LoadLimits(new ViewLimits{Y=true,Low=-2,High=16});
  speed.SelectedIndex=4;ToggleView(zoomed);ToggleFocus();
  Reuse(Path.Combine(Root,"demo.csv"));
  speed.SelectedIndex=0;
  check(plan!=old&&plan.Charts[0]!=old.Charts[0]&&clock.Pins.Count==2&&data.Phases.Count==3,"复用分析");
  SwitchBack();check(plan==old&&phase.SelectedIndex==1&&clock.Left==9&&clock.Right==11&&clock.Pins.Count==2,"返回分析");
  var limits=cards[zoomed].Plot.SaveLimits();
  check(focusMode&&enlarged==zoomed&&speed.SelectedIndex==4&&limits!=null&&limits.Low==-2&&limits.High==16,"返回数据文件保留专注、放大、倍率和纵轴");
  SwitchBack();check(phase.SelectedIndex==0&&!focusMode&&speed.SelectedIndex==0,"二次切换");
  File.WriteAllText(Path.Combine(folder,"workflow.txt"),"PASS");
 }
}