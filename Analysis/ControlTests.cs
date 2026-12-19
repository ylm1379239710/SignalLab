using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Imaging;

partial class Processing {
 internal void ScreenTest(string dir,string id,string name){
  menu.SelectedIndex=menu.Items.IndexOf(catalog.First(op=>op.Id==id));
  Evaluate();Application.DoEvents();
  if(!apply.Enabled)throw new Exception(id+" 未生成预览 "+feedback.Text);
  using(var img=new Bitmap(Width,Height)){
   DrawToBitmap(img,new Rectangle(0,0,Width,Height));
   img.Save(Path.Combine(dir,name+".png"),ImageFormat.Png);
  }
 }
 internal void ClickApply(int mode){
  destination.SelectedIndex=mode;
  Evaluate();
  if(!apply.Enabled)throw new Exception("预览无法应用 "+feedback.Text);
  apply.PerformClick();
 }
 internal void CheckTools(string dir){
  var log=new List<string>();
  for(int i=0;i<catalog.Count;i++){
   menu.SelectedIndex=i;Evaluate();
   if(!apply.Enabled)throw new Exception("表单 "+current.Id+" 失败 "+feedback.Text);
   if(current.Id=="SWITCH"){
    var y=scratch.Get(ready.Name);
    if(y[0]!=0||y[1]!=2||y[2]!=-3)throw new Exception("状态映射错误");
    var number=fields.Controls.Cast<Control>().SelectMany(c=>c.Controls.Cast<Control>()).OfType<ComboBox>().First(c=>c.Items.Count==16);
    number.SelectedIndex=4;Evaluate();if(ready==null||rebuildCount!=5)throw new Exception("添加规则失败");
    number.SelectedIndex=2;Evaluate();if(ready==null||rebuildCount!=3)throw new Exception("减少规则失败");
   }
   if(current.Id=="IF"){
    var rhs=fields.Controls.Cast<Control>().SelectMany(c=>c.Controls.Cast<Control>()).OfType<ComboBox>()
       .Single(c=>c.DropDownStyle==ComboBoxStyle.DropDown);
    rhs.SelectedIndex=1;Evaluate();
    if(ready==null||!ready.Expr.Contains("[A]=[B]"))throw new Exception("列间比较失败");
   }
   if(ready!=null&&source.Y.ContainsKey(ready.Name))throw new Exception("预览写入原始数据");
   log.Add(current.Group+" | "+current.Title+" | "+(ready==null?"report":ready.Expr));
  }
  File.WriteAllLines(Path.Combine(dir,"controls.txt"),log);
  search.Text="没有此工具";if(apply.Enabled)throw new Exception("空搜索结果仍可提交");
  search.Text="SUMIFS";Evaluate();if(ready==null||current.Id!="SUMIFS")throw new Exception("搜索筛选");
  search.Clear();menu.SelectedIndex=catalog.FindIndex(op=>op.Id=="限幅");Evaluate();output.Text="A";Evaluate();
  if(apply.Enabled)throw new Exception("重名检查失败");
  output.Text="限幅结果";Evaluate();
  if(!apply.Enabled)throw new Exception(feedback.Text);
  Confirm();if(Result==null||Result.Name!="限幅结果")throw new Exception("没有提交");
 }
}

static class ControlTests {
 static void Verify(bool ok,string name){if(!ok)throw new Exception("控制计算测试失败 "+name);}
 static bool Close(double a,double b){return Math.Abs(a-b)<1e-9;}
 static double[] Compute(string name,double[] input,params double[] options){
  return ControlOps.Calculate(new Recipe{Kind=name,Parameters=options},input,new[]{0.0,1.0,3.0,4.0,5.0});
 }
 public static void Run(string dir,Data demo){
  var a=new[]{0.0,2,4,3,1};
  Verify(Compute("限幅",a,1,3).SequenceEqual(new double[]{1,2,3,3,1}),"限幅");
  Verify(Compute("死区",new double[]{-3,-1,0,1,2},1).SequenceEqual(new double[]{-2,0,0,0,1}),"死区");
  Verify(Compute("变化率限制",a,1,.5).SequenceEqual(new double[]{0,1,3,3,2.5}),"变化率限制");
  Verify(Compute("迟滞开关",a,1,4).SequenceEqual(new double[]{0,0,1,1,0}),"迟滞开关");
  Verify(Compute("角度展开",new double[]{359,1,2,358,0},360).SequenceEqual(new double[]{359,361,362,358,360}),"角度");
  Verify(Close(Compute("时间平移",a,1)[2],3)&&double.IsNaN(Compute("时间平移",a,1)[0]),"时间平移");
  Verify(Compute("移动中值",a,3).SequenceEqual(new double[]{0,1,2,3,3}),"中值");
  Verify(Close(Compute("滑动 RMS",a,2)[2],Math.Sqrt(10)),"滑动 RMS");
  Verify(Close(Compute("高通滤波",a,1)[1],2*Math.Exp(-2*Math.PI)),"高通");
  Verify(Close(Compute("带通滤波",a,.1,1)[1],2*Math.Exp(-.2*Math.PI)*(1-Math.Exp(-2*Math.PI))),"带通");
  Verify(Close(Compute("PID 离线输出",a,2,1,.5,0)[2],15.5),"PID");
  Verify(Close(Compute("累计 RMSE",a)[2],Math.Sqrt(20.0/3))&&Compute("累计 MAE",a)[2]==2,"累计误差");
  Verify(Compute("IAE",a)[2]==7&&Compute("ISE",a)[2]==22&&Compute("ITAE",a)[2]==15&&Compute("ITSE",a)[2]==54,"误差积分");
  Verify(Compute("IAE",new double[]{1,1,double.NaN,3,3})[4]==4,"缺失值");
  var t=new double[]{2,3,4,5,6};var span=new Span{End=4};
  foreach(double sign in new[]{1.0,-1.0}){
   var metrics=ControlOps.Step(t,new[]{0.0,.5*sign,1.1*sign,1.01*sign,sign},span,0,sign,2,"秒");
   Verify(Close(metrics["上升时间 10%–90% (秒)"],1.0+.4/.6-.2)&&Close(metrics["超调量 (%)"],10)&&metrics["调节时间 (秒)"]==3,"阶跃响应");
  }
  Verify(double.IsNaN(ControlOps.Step(t,a,span,0,5,2,"秒")["调节时间 (秒)"]),"未达到");
  var file=Path.Combine(dir,"control.csv");
  File.WriteAllText(file,"time,A,B\n0,0,1\n1,1,2\n2,2,3\n3,2,1\n4,4,2\n5,5,3\n6,6,4\n7,7,2\n8,8,3\n9,9,2\n10,10,4\n");
  var d=Data.Load(file);
  var plan=new Template{Time="time"};
  plan.Steps.Add(new Recipe{Name="滤波后",Kind="带通滤波",Expr="[A]",Parameters=new[]{.01,.25}});
  plan.Steps.Add(new Recipe{Name="偏差",Kind="IAE",Expr="[滤波后]-[B]"});
  var json=Path.Combine(dir,"control.json");Plot.Write(json,plan);
  Verify(Plot.Run(file,Plot.Read(json)).Get("偏差").Last()>0,"模板重放");
  using(var dialog=new Processing(d,new[]{"A","B"},d.Phases[0],false)){
   dialog.Show();Application.DoEvents();dialog.ScreenTest(dir,"SWITCH","mapping");dialog.CheckTools(dir);
  }
  using(var dialog=new Processing(demo,new[]{"速度","目标速度"},demo.Phases[0],false)){
   dialog.Show();Application.DoEvents();dialog.ScreenTest(dir,"低通滤波","lowpass");
   dialog.ScreenTest(dir,"PID 离线输出","pid");
   dialog.ScreenTest(dir,"跟踪误差","tracking");
   dialog.ScreenTest(dir,"阶跃响应","step");
   dialog.Close();
  }
  using(var dialog=new Processing(demo,new[]{"巡航","速度"},demo.Phases[0],false,"SWITCH")){
   dialog.Show();dialog.ScreenTest(dir,"SWITCH","demo-switch");
   dialog.Size=new Size(1040,620);dialog.ScreenTest(dir,"SUMIFS","compact");dialog.Close();
  }
 }
}
