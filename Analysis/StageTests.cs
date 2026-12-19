using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class StageDialog {
 internal void VerifyForm(string file,int n){
  Show();Application.DoEvents();Preview();
  if(intervals.Rows.Count!=n)throw new Exception("预览 "+status.Text+" / "+Build().Expr);
  using(var img=new Bitmap(Width,Height)){
   DrawToBitmap(img,new Rectangle(0,0,Width,Height));img.Save(file,ImageFormat.Png);
  }
  if(selectedMode==1){
   count.SelectedIndex=1;tests[1][0].SelectedItem="速度";tests[1][2].Text="10";Preview();
   if(!Build().Expr.Contains("[速度]>10")||intervals.Rows.Count<1)throw new Exception("组合条件");
   count.SelectedIndex=0;
  }
  Submit();Close();
 }
}
partial class MainForm {
 internal void TestStages(string dir){
  Action<bool,string> verify=(ok,what)=>{if(!ok)throw new Exception("分段测试失败 "+what);};
  Demo();Application.DoEvents();
  var rule=plan.Steps.Single(r=>r.ActiveStage);
  string[] keys=data.Y.Keys.Where(k=>k!=rule.Name).ToArray();
  using(var editor=new StageDialog(data,keys,data.Phases[0],false,rule,false,new string[0])){
   Recipe answer=null;editor.SaveRule=r=>answer=r;
   editor.VerifyForm(Path.Combine(dir,"condition.png"),2);
   verify(answer!=null&&answer.Expr=="[目标速度]>=11"&&answer.Arg==3,"条件分段回填");
  }
  clock.AddPin(185);clock.AddPin(102);
  var bounds=PinRange();
  verify(bounds.Start==102&&bounds.End==185,"游标起止");
  using(var editor=new StageDialog(data,data.Y.Keys.ToArray(),bounds,true,null,false,new string[0])){
   editor.SaveRule=r=>SaveStage(null,r);
   editor.VerifyForm(Path.Combine(dir,"time-stage.png"),1);
  }
  verify(Selected().Start==102&&Selected().End==185,"按时间分段");
  var named=plan.Steps.Last();
  Commit(new Recipe{Kind="公式",Expr="[速度]*2",Name="两倍速度"},0,null);
  Commit(new Recipe{Kind="低通滤波",Expr="[两倍速度]",Name="速度低通",Arg=0.6},1,null);
  var graph=Current();var first=data.Get("两倍速度");var second=data.Get("速度低通");
  graph.ShowReadings=true;Preview();
  UndoStage();
  verify(data.Phases.Count==3&&!data.Y.ContainsKey(named.Name)&&phase.SelectedIndex==0,"只撤回最新分段");
  verify(data.Get("两倍速度")==first&&data.Get("速度低通")==second&&Current()==graph&&clock.Pins.Count==2,"两步计算、图表、游标保留");
  ScreenImage(dir,"after-undo-stage");
  RedoStage();
  verify(data.Phases.Count==4&&Selected().Start==102,"重做分段");
  SaveStage(rule,null);
  verify(data.Phases.Count==2&&!data.Y.ContainsKey("巡航")&&Selected().Start==102&&second==data.Get("速度低通"),"删除任意规则");
  UndoStage();verify(data.Phases.Count==4&&data.Get("巡航")[130]==1,"恢复指定规则");
  var edited=StageDialog.Timed("新阶段",12,15);
  SaveStage(named,edited);verify(Selected().Start==120&&Selected().End==150&&data.Get("速度低通")==second,"编辑阶段");
  UndoStage();verify(Selected().Start==102&&!data.Y.ContainsKey("新阶段"),"撤销编辑");
  Undo();verify(!data.Y.ContainsKey("速度低通")&&data.Get("两倍速度")==first&&data.Phases.Count==4,"撤销计算保留分段");
  SaveStage(null,StageDialog.Timed("结束段",51,60));Undo();
  verify(!data.Y.ContainsKey("两倍速度")&&Selected().Start==510&&data.Phases.Count==5,"最后一步为分段时撤销计算");
  UndoStage();verify(data.Phases.Count==4,"撤销计算后分段撤销记录仍独立");
  Demo();
  rule=plan.Steps.Single(r=>r.ActiveStage);
  Commit(new Recipe{Kind="公式",Name="区间值",Expr="IF([巡航]>0,[速度],0)"},0,null);
  Commit(new Recipe{Kind="公式",Name="下游结果",Expr="区间值+1"},1,null);
  var result=data.Get("下游结果");var ids=data.Get("巡航");
  UndoStage();
  verify(data.Phases.Count==1&&data.Get("巡航")==ids&&data.Get("下游结果")==result,"撤销分段保留已用编号与依赖结果");
  string path=Path.Combine(dir,"retained.json");Plot.Write(path,plan);
  var replay=Plot.Run(this.path,Plot.Read(path));
  verify(replay.Phases.Count==1&&result.SequenceEqual(replay.Get("下游结果")),"编号列独立重放");
  RedoStage();
  verify(data.Phases.Count==3&&data.Get("下游结果").SequenceEqual(result),"恢复依赖分段");
  var updated=StageDialog.Timed("巡航",13,18);
  SaveStage(rule,updated);
  verify(result[110]!=1&&data.Get("下游结果")[110]==1&&data.Get("下游结果")[155]==result[155],"连锁重算");
  bool failed=false;
  try{SaveStage(updated,StageDialog.Timed("巡航",90,100));}catch(Exception){failed=true;}
  verify(failed&&Selected().Start==130&&data.Phases.Count==2,"错误规则不改变原结果");
  UndoStage();verify(data.Get("下游结果").SequenceEqual(result),"撤销修改恢复计算");
  LoadFile(Path.Combine(Root,"demo.csv"));
  verify(stageUndo.Count==0&&stageRedo.Count==0,"切换数据清空历史");
  Size=MinimumSize;Application.DoEvents();
  verify(stageMenu.Placement==ToolStripItemPlacement.Main,"分段菜单");
  File.WriteAllText(Path.Combine(dir,"stages.txt"),"PASS");
 }
 void TestSignalRemoval(string dir){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("删除信号测试失败 "+name);};
  Size=new Size(1330,870);Demo();Application.DoEvents();
  var chart=Current();var series=chart.Columns.ToArray();var keys=Signals();
  var speed=data.Get("速度");var error=data.Get("跟踪误差");
  clock.AddPin(62);clock.AddPin(159);cards[chart].SetReadings(true);
  var item=columns.Items.Cast<ListViewItem>().Single(row=>row.Text=="速度");
  item.Selected=true;columns.Focus();Application.DoEvents();
  OnKeyDown(new KeyEventArgs(Keys.Delete));
  check(data.Removed.ContainsKey("速度")&&!data.Y.ContainsKey("速度")&&!chart.Columns.Contains("速度")&&clock.Pins.Count==2,"聚焦信号按 Delete");
  check(data.Get("跟踪误差")==error&&!probeSignal.Items.Contains("速度"),"保留计算，更新读数");
  UndoSignals();
  check(data.Get("速度")==speed&&Signals().SequenceEqual(keys)&&chart.Columns.SequenceEqual(series),"撤销删除");
  chart.X="目标速度";
  foreach(ListViewItem row in columns.Items)row.Checked=new[]{"目标速度","平滑速度","位移"}.Contains(row.Text);
  var context=columns.ContextMenuStrip;
  context.Show(columns,new Point(22,75));
  var batch=context.Items.Cast<ToolStripItem>().Single(it=>it.Text!=null&&it.Text.StartsWith("删除勾选信号"));
  check(batch.Enabled&&batch.Text.Contains("(3)"),"批量删除菜单");
  batch.PerformClick();context.Close();
  DeleteSignals(new[]{data.Time});
  check(chart.X==null&&data.Y.ContainsKey(data.Time)&&!data.Y.ContainsKey("平滑速度")&&chart.Columns.SequenceEqual(new[]{"速度"}),"原始及计算信号批删，保护时间");
  check(cards[plan.Charts[2]].Plot==null&&data.Phases.Count==3,"空视图保留，分段不变");
  string output=Path.Combine(dir,"active-signals.csv");
  data.Save(output,data.Phases[0]);
  check(Data.Load(output).Y.Keys.SequenceEqual(data.Y.Keys)&&!PinRows().First().Contains("平滑速度"),"导出排除已删信号");
  UndoStage();check(!data.Y.ContainsKey("巡航")&&data.Removed.Count==3,"分段独立撤销");
  RedoStage();check(data.Phases.Count==3&&data.Get("跟踪误差")==error,"删除规则输入后仍可重做分段");
  var json=Path.Combine(dir,"signal-removal.json");plan.Cursors=PinSnapshot();Plot.Write(json,plan);
  Apply(Plot.Read(json));Application.DoEvents();
  check(data.Removed.Count==3&&!data.Y.ContainsKey("平滑速度")&&data.Get("跟踪误差").SequenceEqual(error),"模板重放");
  RestoreSignals(new[]{"目标速度"});
  check(Current().X=="目标速度"&&Current().Columns.Length==2,"部分恢复");
  RestoreSignals(data.Removed.Keys.ToArray());
  check(Current().Columns.SequenceEqual(series)&&keys.SequenceEqual(Signals())&&cards[plan.Charts[2]].Plot!=null,"恢复列顺序与图表");
  DeleteSignals(Signals());check(data.Y.Count==1&&cards.Values.All(card=>card.Plot==null),"删除全部数值信号");
  UndoSignals();check(keys.SequenceEqual(Signals())&&cards.Values.All(card=>card.Plot!=null),"恢复全部");
  SaveStage(null,StageDialog.Timed("加速段",3,7.6));
  Exception failure=null;
  using(var auto=new Timer{Interval=200}){
   auto.Tick+=(o,e)=>{
    var manager=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="管理任务分段");
    if(manager==null)return;
    auto.Stop();
    try{
     var grid=manager.Controls.OfType<DataGridView>().Single();
     check(grid.Rows.Count==2,"管理分段");
     using(var img=new Bitmap(manager.Width,manager.Height)){
      manager.DrawToBitmap(img,new Rectangle(Point.Empty,manager.Size));
      img.Save(Path.Combine(dir,"stage-manager.png"),ImageFormat.Png);
     }
     var buttons=manager.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>();
     buttons.Single(b=>b.Text=="删除分段").PerformClick();check(grid.Rows.Count==1,"管理窗口删除");
     buttons.Single(b=>b.Text=="撤销分段").PerformClick();check(grid.Rows.Count==2,"管理窗口撤销");
    }catch(Exception ex){failure=ex;}finally{manager.Close();}
   };
   auto.Start();ManageStages();
  }
  if(failure!=null)throw failure;
  File.WriteAllText(Path.Combine(dir,"signals.txt"),"PASS");
 }
}
