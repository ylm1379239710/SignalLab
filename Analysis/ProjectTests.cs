using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
 static void ProjectCheck(bool ok,string what){
  if(!ok)throw new Exception("工程测试失败  "+what);
 }
 static void CheckSpaceFiles(string dir){
  string file=Path.Combine(dir,"分隔实验.txt");
  File.WriteAllText(file,"   time   \"电机 转速\"  状态   \r\n   0   -1.2E+02    0  \r\n\r\n0.01\t  \"\"  1\n0.02  156.678\t 2\n",Encoding.GetEncoding(936));
  var d=Data.Load(file);
  ProjectCheck(d.T.Length==3&&d.Get("电机 转速")[0]==-120&&double.IsNaN(d.Get("电机 转速")[1])&&d.Get("状态")[2]==2,"空格 TXT、GBK、引号、留空");
  File.WriteAllText(file,"t\t电机 转速\t状态\n0\t1\t0\n1\t\t2\n");
  d=Data.Load(file);ProjectCheck(double.IsNaN(d.Get("电机 转速")[1])&&d.Get("状态")[1]==2,"保留 TSV 空字段");
  File.WriteAllText(file,"time  A\tB\n0  10\t11\n1\t12 13\n");
  d=Data.Load(file);ProjectCheck(d.Get("B")[1]==13,"混合分隔");
  File.WriteAllText(file,"time   速度   状态\n0  1  0\n1  2\n");
  bool error=false;
  try{Data.Load(file);}catch(Exception e){error=e.Message.Contains("第 3 行");}
  ProjectCheck(error,"列数异常");
  File.WriteAllText(file,"年 月 日 时 分 秒 毫秒 电机转速\n2024   12 31 23 59 59   990  123.4\n2025 1  1 0 0 0 0  124.8\n");
  using(var dialog=new TimeImport(file)){dialog.Exercise();}
  using(var f=OpenTestSession(Path.Combine(dir,"txt-session"),file)){
   ProjectCheck(f.data.T[1]==.01&&f.Current().Columns[0]=="电机转速","空格 TXT 六列日期及毫秒");
   f.ToggleClock();f.clock.Track(1);f.PinHere();
   f.Commit(new Recipe{Kind="求导",Name="加速率",Expr="[电机转速]"},0,null);
   var doc=Path.Combine(dir,"计时测试.csvproj");
   f.WriteProject(doc);f.Close();
   Data result;var saved=ProjectFile.Read(doc,out result);
   ProjectCheck(result.ClockLabels&&result.StampAt(1)=="2025-01-01 00:00:00"&&saved.Pinned.Single()==1&&
    double.IsNaN(result.Get("加速率")[0])&&Math.Abs(result.Get("加速率")[1]-140)<1e-9,"分列日期、游标、NaN 与工程计算结果");
  }
  File.WriteAllText(Path.Combine(dir,"txt-pass.txt"),"PASS");
 }
 internal static void StandaloneProjectTest(string dir){
  string file=Path.Combine(Root,"巡航分析示例.csvproj");
  ProjectCheck(Directory.GetFiles(Root,"*.csv").Length==0&&Directory.GetFiles(Root,"*.json").Length==0,"隔离目录");
  using(var f=OpenTestSession(Path.Combine(dir,"clean"),file)){
   ProjectCheck(f.project!=null&&!f.DirtyProject()&&f.data.T.Length==601&&f.data.Phases.Count==3&&
    f.clock.Pins.Count==2&&f.plan.Charts.Count==3&&f.plan.Steps.Count==4,"仅凭工程和程序重开");
   f.Commit(new Recipe{Kind="公式",Name="新电脑续算",Expr="[跟踪误差]*2"},2,null);
   double value=f.data.Get("跟踪误差")[120]*2;
   var copy=Path.Combine(dir,"新电脑独立保存.csvproj");
   f.WriteProject(copy);f.Close();
   Data result;ProjectFile.Read(copy,out result);
   ProjectCheck(result.Get("新电脑续算")[120]==value,"续算和另存");
  }
  File.WriteAllText(Path.Combine(dir,"standalone-pass.txt"),"PASS");
 }
 static void TestUpgrade(string dir){
  string local=Path.GetFullPath(Path.Combine(dir,"upgrade"));
  var previous=SignalLabInfo.LegacyWorkspace(local);
  var target=SignalLabInfo.Workspace(local);
  string source=Path.Combine(Root,"巡航分析示例.csvproj");
  byte[] bytes=File.ReadAllBytes(source);
  var header=Encoding.ASCII.GetBytes(SignalLabInfo.Name+".Project/1\r\n");
  var old=Encoding.ASCII.GetBytes(SignalLabInfo.LegacyId+".Project/1\r\n");
  ProjectCheck(bytes.Take(header.Length).SequenceEqual(header)&&header.Length==old.Length,"新版工程头");
  Array.Copy(old,bytes,old.Length);
  Directory.CreateDirectory(previous);
  string path=Path.Combine(local,"旧工程.csvproj");
  File.WriteAllBytes(path,bytes);
  using(var f=OpenTestSession(previous,path)){
   ProjectCheck(f.project!=null&&f.clock.Pins.Count==2&&f.plan.Charts.Count==3,"读取旧工程");
   f.SaveNow();
   bool locked=false;
   try{SignalLabInfo.ImportWorkspace(previous,target);}catch(IOException){locked=true;}
   ProjectCheck(locked&&!Directory.Exists(target),"旧窗口占用时等待下次导入");
   f.Close();
  }
  File.WriteAllText(Path.Combine(previous,"unrelated.csv"),"private");
  SignalLabInfo.ImportWorkspace(previous,target);
  ProjectCheck(File.Exists(Path.Combine(previous,"current.json"))&&!File.Exists(Path.Combine(target,"unrelated.csv")),"只复制旧工作区");
  using(var f=OpenTestSession(target)){
   ProjectCheck(f.project!=null&&f.ReadRecent().Contains(path)&&f.data.T.Length==601&&
    f.clock.Pins.Count==2&&f.plan.Charts.Count==3,"迁移数据、近期工程、游标和图表");
   string copy=Path.Combine(local,"新工程.csvproj");
   f.WriteProject(copy);f.Close();
   ProjectCheck(File.ReadAllBytes(copy).Take(header.Length).SequenceEqual(header)&&
    File.ReadAllBytes(path).SequenceEqual(bytes),"新版另存不修改旧工程");
  }
  File.WriteAllText(Path.Combine(previous,"paused"),"off");
  SignalLabInfo.ImportWorkspace(previous,target);
  ProjectCheck(!File.Exists(Path.Combine(target,"paused")),"已有工作区不覆盖");
  string paused=Path.Combine(local,"paused-session");
  SignalLabInfo.ImportWorkspace(previous,paused);
  using(var store=new WorkspaceStore(paused))ProjectCheck(!store.Enabled,"保留关闭自动保存的选择");
  ProjectCheck(ProjectAssociation.CanRegister(SignalLabInfo.LegacyId+".Project.1")&&
   !ProjectAssociation.CanRegister("Unrelated.Application"),"文件关联兼容");
  File.WriteAllText(Path.Combine(dir,"upgrade-pass.txt"),"PASS");
 }
 internal static void ProjectTests(string dir){
  CheckSpaceFiles(dir);
  TestUpgrade(dir);
  var spaced=Data.Load(Path.Combine(Root,"空格分隔示例.txt"));
  ProjectCheck(spaced.T[80]==4&&spaced.StampAt(80)=="2027-01-01 00:00:00"&&spaced.Get("实际转速")[0]==1149.837,"发行包空格 TXT");
  var source=Path.GetFullPath(Path.Combine(dir,"信号采集 A.csv"));
  var demo=Path.Combine(Root,"demo.csv");
  File.Copy(demo,source,true);
  var home=Path.Combine(dir,"第一台");
  var second=Path.Combine(dir,"第二台");
  var sample=Path.Combine(dir,"巡航分析示例.csvproj");
  var another=Path.Combine(dir,"项目 B.csvproj");
  var moved=Path.Combine(dir,"新目录","移动后的 工程 A.csvproj");
  var steps=Path.Combine(Root,"游标标注示例.json");
  var formulas=Plot.Read(steps);
  double[] expected;
  using(var f=OpenTestSession(home,source)){
   f.Apply(formulas);f.SelectView(f.plan.Charts[0],true);
   f.WriteProject(sample);
   ProjectCheck(!f.DirtyProject()&&f.Text.Contains("巡航分析示例.csvproj"),"保存标识");
   expected=f.data.Get("跟踪误差");
   f.Commit(new Recipe{Kind="公式",Name="差值平方",Expr="[跟踪误差]^2"},2,null);
   f.SaveStage(null,StageDialog.Timed("加速区间",2,7));
   f.SaveStage(f.plan.Steps.Last(),StageDialog.Timed("加速区间",3,6));f.UndoStage();
   f.DeleteSignals(new[]{"加速度X"});f.Park(f.plan.Charts[2]);
   f.AddBlank();f.RemoveChart();f.SelectView(f.plan.Charts[0],true);
   var chart=f.Current();var tile=f.cards[chart];tile.Shift(tile.Bounds,-50,-20,true);
   f.phase.SelectedIndex=1;f.clock.Range(10,19);f.clock.Locked=true;f.clock.Track(150);f.speed.SelectedIndex=4;
   tile.Plot.LoadLimits(new ViewLimits{Y=true,Low=-3,High=15});
   tile.SetReadings(true);chart.GridDivisions=5;chart.Title="恢复测试";f.plan.Output.Format="emf";f.search.Text="差值";
   f.clock.SetReference(f.clock.Pins[0]);f.clock.AddPin(162).Caption="新标注";
   ProjectCheck(f.DirtyProject(),"识别修改");
   f.WriteProject(another);f.SaveNow();
   ProjectCheck(f.ReadRecent().Length==2&&!f.DirtyProject(),"另存副本和最近工程");
   f.Close();
  }
  File.Delete(source);
  Directory.CreateDirectory(Path.GetDirectoryName(moved));File.Copy(sample,moved,true);
  using(var f=OpenTestSession(second,moved)){
   ProjectCheck(f.project!=null&&f.path=="信号采集 A.csv"&&!File.Exists(f.path)&&!f.DirtyProject()&&
     f.data.T.Length==601&&f.plan.Charts.Count==3&&f.data.Phases.Count==3&&f.clock.Pins.Count==2&&
     f.data.Get("跟踪误差").SequenceEqual(expected)&&!f.data.Y.ContainsKey("差值平方"),"脱离源数据、模板和缓存重开");
   f.ScreenImage(dir,"project-restored");
   f.Apply(Plot.Read(steps),true);
   f.Commit(new Recipe{Kind="公式",Name="续算",Expr="[跟踪误差]*2"},0,null);
   ProjectCheck(f.data.Get("续算")[123]==2*expected[123],"跨目录后套模板和继续计算");
   f.SaveProject(false);f.SaveNow();
   using(var other=OpenTestSession(second,moved)){
    ProjectCheck(other.storage==null&&!other.DirtyProject(),"无本地缓存权限仍可打开工程");
    other.Current().Title="副本标题";
    f.Current().Title="甲窗口";f.WriteProject(moved);
    bool conflict=false;try{other.WriteProject(moved);}catch(IOException){conflict=true;}
    ProjectCheck(conflict,"并发覆盖保护");
    other.WriteProject(Path.Combine(dir,"项目 C.csvproj"));other.Close();
   }
   var bytes=File.ReadAllBytes(moved);
   string invalid=Path.Combine(dir,"损坏.csvproj");bytes[bytes.Length/2]^=1;File.WriteAllBytes(invalid,bytes);
   var prior=f.data;bool error=false;
   try{f.LoadFile(invalid);}catch(InvalidDataException){error=true;}
   ProjectCheck(error&&prior==f.data&&f.Current().Title=="甲窗口","损坏工程不替换已打开的工作区");
   f.LoadFile(another);CheckRestored(f);
   f.SwitchBack();ProjectCheck(f.Current().Title=="甲窗口"&&f.project.File==Path.GetFullPath(moved),"返回上份工程");
   f.SwitchBack();CheckRestored(f);
   f.RedoStage();ProjectCheck(f.data.Phases.Last().Start==30,"工程分段重做");
   f.UndoStage();f.UndoSignals();f.RestoreChart();f.Undo();
   ProjectCheck(!f.data.Y.ContainsKey("差值平方")&&f.data.Y.ContainsKey("加速度X"),"独立撤销计算、信号和分段");
   f.WriteProject(Path.Combine(dir,"项目 D.csvproj"));f.Close();
  }
  using(var f=OpenTestSession(home)){
   CheckRestored(f);
   ProjectCheck(f.project.File==Path.GetFullPath(another)&&!f.DirtyProject(),"本机恢复工程关联");
   f.Close();
  }
  Data read;
  var saved=ProjectFile.Read(moved,out read);
  ProjectCheck(read.Get("续算")[123]==2*expected[123]&&saved.Plan.Charts.Any(p=>p.Title=="甲窗口"),"重存后数据与图表");
  ProjectCheck(ProjectAssociation.Command(@"C:\测试 路径\程序.exe")=="\"C:\\测试 路径\\程序.exe\" \"%1\"","关联命令行引号");
  File.WriteAllText(Path.Combine(dir,"project-pass.txt"),"PASS");
 }
}
