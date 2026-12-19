using System;
using System.IO;
using System.Drawing;
using System.Linq;
class Tests {
 static void Check(bool b,string label){if(!b)throw new Exception(label);}
 public static void Run(string dir){
  MainForm.UpdateTests(dir);
  MainForm.SessionTests(dir);
  MainForm.ProjectTests(dir);
  MainForm.TableTests(dir);
  MainForm.ScreenTests(dir);
  MainForm.DialogTests(dir);
  CalendarTests.Run(dir);
  var file=Path.Combine(dir,"测试.csv");
  File.WriteAllText(file,"time,A,B\n0,1,0\n1,3,2\n3,7,3\n4,9,0\n5,11,2\n7,15,4\n");
  var t=new Template{Time="time"};
  t.Steps.Add(new Recipe{Name="新列",Kind="公式",Expr="sqrt([A]^2 + B^2) - 2*1"});
  t.Steps.Add(new Recipe{Name="平均",Kind="移动平均",Expr="A",Arg=2});
  t.Steps.Add(new Recipe{Name="滤波",Kind="低通滤波",Expr="A",Arg=1});
  t.Steps.Add(new Recipe{Name="导数",Kind="求导",Expr="A"});
  t.Steps.Add(new Recipe{Name="位移",Kind="积分",Expr="A"});
  t.Steps.Add(new Recipe{Name="任务",Kind="条件分段",Expr="[B]>=2 && [A]>1",Arg=1});
  t.Steps.Add(new Recipe{Name="巡航",Kind="时间分段",Expr="t>=1 && t<=4"});
  t.Steps.Add(new Recipe{Name="有向值",Kind="公式",Expr="if([B]==2,[A]*1,[A]*-1)"});
  t.Charts.Add(new PanelSpec{Title="测试",Columns=new[]{"新列","位移"}});
  t.Charts.Add(new PanelSpec{Title="比较",Columns=new[]{"A","B"}});
  string json=Path.Combine(dir,"模板.json");
  Plot.Write(json,t);t=Plot.Read(json);
  var d=Plot.Run(file,t);
  var entries=Library.Entries();
  foreach(var row in entries){
   var formula=new Formula(d,row[2]).Parse();
   Check(Enumerable.Range(0,d.T.Length).Select(formula).Any(Data.Ok),row[2]);
  }
  Func<string,double> eval=s=>new Formula(d,s).Parse()(0);
  Check(eval("=SUM([A])")==46&&eval("SUM(A,B)")==1,"列与行");
  Check(eval("SUMIFS(A,B,\">=2\",A,\"<10\")")==10,"条件汇总");
  Check(eval("COUNTIFS(B,2,A,\">3\")")==1&&eval("AVERAGEIF(B,2,A)")==7,"条件计数与均值");
  Check(eval("COUNTIF(A,\">0\")")==6&&eval("SUMIF(A,0)")==0&&double.IsNaN(eval("AVERAGEIF(A,0)")),"条件全选与空集");
  Check(eval("MAXIFS(A/0,B,2)")==0&&eval("MINIFS(A,B,99)")==0,"缺测和无匹配的条件极值");
  Check(eval("MAXIFS(A,B,0)")==9&&eval("MINIFS(A,B,2)")==3,"条件极值");
  Check(eval("ROUND(-2.5,0)")==-3&&eval("MOD(-3,2)")==1,"负数");
  Check(eval("IFERROR(A/B,9)")==9&&eval("IF(AND(B=0,A<>2),7,8)")==7,"条件");
  Check(eval("XLOOKUP(2,B,A)")==3&&eval("INDEX(A,MATCH(4,B,0))")==15,"查找");
  Check(eval("PERCENTILE.INC(A,50%)")==8&&eval("MEDIAN(A)")==8,"中位数");
  Check(eval("SLOPE(A,t)")==2&&eval("INTERCEPT(A,t)")==1,"回归");
  Check(eval("LOG(100)")==2&&eval("log(1)")==0,"对数兼容");
  var direction=new Formula(d,"=SWITCH([B],0,0,1,[A],2,-[A],99)").Parse();
  Check(direction(0)==0&&direction(1)==-3&&direction(2)==99,"多状态映射");
  using(var lib=new Library(new[]{"A","B"})){lib.Show();System.Windows.Forms.Application.DoEvents();lib.Close();}
  File.WriteAllLines(Path.Combine(dir,"functions.txt"),entries.Select(row=>row[2]+" OK"));
  Check(d.Get("有向值").SequenceEqual(new double[]{-1,3,-7,-9,11,-15}),"条件取反");
  Check(new Formula(d,"IF(B==2,A,A-1)").Parse()(2)==6,"条件减一");
  Check(new Formula(d,"if(B==0,0,if(B==2,A/B,1))").Parse()(0)==0,"零分母保护");
  Check(new Formula(d,"if(B==0,0,if(B==2,A/B,1))").Parse()(1)==1.5,"嵌套条件");
  Check(Math.Abs(d.Get("新列")[1]-Math.Sqrt(13)+2)<1e-8,"公式");
  Check(d.Get("平均")[2]==5&&d.Get("滤波")[1]<3&&d.Get("滤波")[1]>2,"滤波");
  Check(d.Get("导数").Skip(1).All(x=>x==2)&&d.Get("位移")[5]==56,"微积分");
  Check(d.Phases.Count==4&&d.Phases[3].End==3&&d.Get("任务")[5]==2,"阶段");
  Check(Plot.Export(dir,d,t.Charts,d.Phases)==8,"导图");
  foreach(string f in Directory.GetFiles(dir,"0*.png"))using(var i=Image.FromFile(f))Check(i.Width==1800,"PNG");
  var csv=Path.Combine(dir,"输出.csv");d.Save(csv,d.Phases[1]);
  Check(Data.Load(csv).Get("位移")[1]==12,"CSV");
  Check(double.IsNaN(new Formula(d,"A/B").Parse()(0)),"零分母");
  Check(new Formula(d,"-2^2+2^3^2").Parse()(0)==508,"优先级");
  File.WriteAllText(csv,"time;A;B\n0;1;0\n1;;1\n2;3;0");
  Check(double.IsNaN(Data.Load(csv).Get("A")[1]),"缺失值");
  Check(double.IsNaN(new Formula(Data.Load(csv),"if(A==1,B,-B)").Parse()(1)),"条件缺失");
  var root=AppDomain.CurrentDomain.BaseDirectory;
  var demo=Plot.Read(Path.Combine(root,"demo.json"));
  var real=Plot.Run(Path.Combine(root,"demo.csv"),demo);
  Check(real.Phases.Count==3,"示例阶段");
  var indexed=Data.Load(file,null,1,true);
  Check(indexed.T[2]==2&&indexed.Get("time")[2]==3,"序号导入");
  Check(Data.Load(file,"time",.001).T[2]==.003,"毫秒转换");
  var xy=new PanelSpec{Columns=new[]{"B"},Title="XY",X="A",Dots=true};
  xy.Colors["B"]=Color.Red.ToArgb();
  using(var img=Plot.Render(d,xy,d.Phases[0]))img.Save(Path.Combine(dir,"XY.png"));
  t.Charts.Add(xy);t.Panels=3;Plot.Write(json,t);var saved=Plot.Read(json);
  Check(saved.Charts.Last().X=="A"&&saved.Charts.Last().Dots&&saved.Panels==3,"图形配置");

  Check(Plot.Export(Path.Combine(dir,"demo"),real,demo.Charts,real.Phases)==9,"示例导出");
  ControlTests.Run(dir,real);
  using(var form=new MainForm())form.Smoke(file);
 }
}



