using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class MainForm {
 static void SessionCheck(bool ok,string name){
  if(!ok)throw new Exception("工作区恢复测试失败 "+name);
 }
 static MainForm OpenTestSession(string root,string initial=null){
  var app=new MainForm{Size=new Size(1330,870)};
  app.Shown+=(o,e)=>app.StartWorkspace(root,initial);
  app.Show();Application.DoEvents();app.saveTimer.Stop();
  return app;
 }
 static void CheckRestored(MainForm f){
  SessionCheck(f.data!=null&&f.data.T.Length==601&&f.plan.Steps.Count==6,"原始数据和步骤 "+f.status.Text);
  SessionCheck(f.data.Get("差值平方")[160]==Math.Pow(f.data.Get("跟踪误差")[160],2)&&
   f.data.Inputs["差值平方"].Contains("跟踪误差"),"计算结果和依赖");
  SessionCheck(f.data.Removed.ContainsKey("加速度X")&&f.signalHistory.Count==1,"已删除信号");
  SessionCheck(f.plan.Charts.Count==3&&f.plan.Charts[2].Parked&&f.cards.Count==2&&f.removedCharts.Count==1,"收起和删除视图");
  var chart=f.Current();
  SessionCheck(chart.Title=="恢复测试"&&chart.ShowGrid&&chart.Notes[0].Text=="第一次巡航"&&
   chart.Legend.Inside&&chart.GridDivisions==5&&chart.YUnit=="m/s"&&chart.ShowReadings,"图表样式和文字");
  SessionCheck(f.plan.Arrangement=="free"&&chart.Position!=null&&f.cards[chart].Plot.SaveLimits().Low==-3,"自由布局和纵轴");
  SessionCheck(f.clock.Pins.Count==3&&f.clock.ActivePin.Index==162&&f.clock.ActivePin.Caption=="新标注"&&
   f.clock.Reference.Index==76&&chart.PinLabels.ContainsKey("A"),"游标、基准和注释");
  SessionCheck(f.Selected().Start==76&&f.data.Phases.Count==4&&f.clock.Left==10&&f.clock.Right==19&&
   f.clock.Locked&&f.clock.Index==150&&f.speed.SelectedIndex==4&&!f.timer.Enabled,"任务阶段、时间缩放、暂停位置");
  SessionCheck(f.search.Text=="差值"&&f.marked.Contains("差值平方")&&f.plan.Output.Format=="emf","勾选、筛选和出图设置");
 }
 internal static void ReopenSessionTest(string dir){
  using(var f=OpenTestSession(Path.Combine(dir,"workspace"))){
   CheckRestored(f);
   f.ScreenImage(dir,"restored");
   f.Close();
  }
  File.WriteAllText(Path.Combine(dir,"restart-pass.txt"),"PASS");
 }
 internal static void SessionTests(string dir){
  string work=Path.Combine(dir,"workspace");
  string input=Path.Combine(dir,"original-session.csv");
  File.Copy(Path.Combine(Root,"demo.csv"),input,true);
  double[] expected;
  using(var f=OpenTestSession(work,input)){
   SessionCheck(f.Autosaving&&f.data!=null,"默认开启");
   using(var other=OpenTestSession(work)){
    SessionCheck(other.storage==null&&!other.Autosaving,"第二个窗口不可覆盖");
    other.Close();
   }
   f.Apply(Plot.Read(Path.Combine(Root,"游标标注示例.json")));
   f.Commit(new Recipe{Kind="公式",Name="差值平方",Expr="[跟踪误差]^2"},2,null);
   f.SaveStage(null,StageDialog.Timed("加速区间",2,7));
   f.SaveStage(f.plan.Steps.Last(),StageDialog.Timed("加速区间",3,6));f.UndoStage();
   f.DeleteSignals(new[]{"加速度X"});
   f.Park(f.plan.Charts[2]);f.AddBlank();f.RemoveChart();f.SelectView(f.plan.Charts[0],true);
   var chart=f.Current();var tile=f.cards[chart];tile.Shift(tile.Bounds,-50,-20,true);
   f.phase.SelectedIndex=1;f.clock.Range(10,19);f.clock.Locked=true;f.clock.Track(150);f.speed.SelectedIndex=4;
   tile.Plot.LoadLimits(new ViewLimits{Y=true,Low=-3,High=15});
   tile.SetReadings(true);chart.GridDivisions=5;f.plan.Output.Format="emf";
   f.search.Text="差值";
   f.clock.SetReference(f.clock.Pins[0]);f.clock.AddPin(162).Caption="新标注";
   expected=f.data.Get("差值平方");
   f.saveTimer.Interval=50;f.saveTimer.Start();
   var wait=System.Diagnostics.Stopwatch.StartNew();
   while(f.pendingSave==null&&f.lastSaved==null&&wait.ElapsedMilliseconds<3000){
    Application.DoEvents();System.Threading.Thread.Sleep(5);
   }
   f.saveTimer.Stop();
   SessionCheck(f.pendingSave!=null||f.lastSaved!=null,"定时发起自动保存");
   f.FinishWrite();
   var blobs=Directory.GetFiles(work,"*.column");
   SessionCheck(blobs.Length==f.data.Y.Count+f.data.Removed.Count,"存储列数量");
   f.ticksToSave=1;f.SaveTick();
   SessionCheck(f.pendingSave==null,"无变化不落盘");
   string current=Path.Combine(work,"current.json");
   string valid=File.ReadAllText(current);
   using(var blocked=new FileStream(current+".part",FileMode.Create,FileAccess.ReadWrite,FileShare.None)){
    chart.Title="未提交的修改";f.ticksToSave=1;f.SaveTick();
    bool failed=false;
    try{f.FinishWrite();}catch(IOException){failed=true;}
    SessionCheck(failed&&File.ReadAllText(current)==valid,"写入受阻时上一版仍有效");
   }
   chart.Title="写入中的上一版";f.ticksToSave=1;f.SaveTick();
   SessionCheck(f.pendingSave!=null,"再次后台写入");
   chart.Title="恢复测试";f.Close();
   SessionCheck(blobs.OrderBy(x=>x).SequenceEqual(Directory.GetFiles(work,"*.column").OrderBy(x=>x)),"修改布局复用已有列");
  }
  File.WriteAllText(input,"t,y\n0,200\n1,201\n");
  using(var f=OpenTestSession(work)){
   CheckRestored(f);
   SessionCheck(expected.SequenceEqual(f.data.Get("差值平方")),"原 CSV 变化后仍保留原结果");
   f.ScreenImage(dir,"restored");
   // Make the next session reference a path that never existed.
   f.path=Path.Combine(dir,"巡航记录.csv");f.SaveNow();f.Close();
  }
  using(var f=OpenTestSession(work)){
   CheckRestored(f);
   f.RedoStage();SessionCheck(f.data.Phases.Last().Start==30,"重做分段");
   f.UndoStage();SessionCheck(f.data.Phases.Last().Start==20,"撤销分段");
   f.UndoSignals();SessionCheck(f.data.Y.ContainsKey("加速度X"),"恢复信号");
   f.RestoreChart();SessionCheck(f.plan.Charts.Count==4,"恢复已删图");
   f.Undo();SessionCheck(!f.data.Y.ContainsKey("差值平方")&&f.data.Phases.Count==4,"独立撤销计算");
   f.SetAutoSave(false);f.Close();
  }
  using(var f=OpenTestSession(work)){
   SessionCheck(!f.Autosaving&&f.data==null,"关闭后不自动恢复");
   f.SetAutoSave(true);f.Close();
  }
  ReopenSessionTest(dir);
  string cal=Path.Combine(dir,"calendar-workspace");
  using(var f=OpenTestSession(cal,Path.Combine(Root,"时间分列示例.csv"))){
   f.ToggleClock();f.Commit(new Recipe{Kind="求导",Name="转速变化率",Expr="[实际转速]"},0,null);
   f.ToggleView(f.Current());f.ToggleFocus();f.SaveNow();
   f.Current().Title="第二版";f.SaveNow();f.Close();
  }
  File.WriteAllText(Path.Combine(cal,"current.json"),"{interrupted");
  using(var f=OpenTestSession(cal)){
   SessionCheck(f.storage.UsedBackup&&f.data!=null&&f.data.ClockLabels&&f.data.StampAt(80)=="2027-01-01 00:00:00"&&
    double.IsNaN(f.data.Get("转速变化率")[0])&&f.enlarged==f.Current()&&f.focusMode,"损坏后回退、日历时间和缺失值");
   f.SaveNow();f.Close();
  }
  using(var f=OpenTestSession(cal)){
   SessionCheck(!f.storage.UsedBackup&&f.data!=null,"从备份修复后重新打开");
   f.storage.Clear();f.Close();
   SessionCheck(!Directory.GetFiles(cal,"*.column").Any()&&!File.Exists(Path.Combine(cal,"current.json")),"清除本地缓存");
  }
  File.WriteAllText(Path.Combine(dir,"session-pass.txt"),"PASS");
 }
}