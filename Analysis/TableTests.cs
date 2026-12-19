using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

sealed partial class TimeImport {
 internal void CheckPasted(){
  if(!ready||!apply.Enabled||fields.Length!=4||table.Separator!="\t"||fields[1]!="电机 转速"||
    rows[1][1]!=""||rows[1][3]!="2")throw new Exception("表格粘贴预览 "+message.Text);
  Import();
  if(Result==null||!double.IsNaN(Result.Get("电机 转速")[1])||Result.Get("列3")[1]!=5||
     Result.Get("状态")[1]!=2||Result.T[1]!=.1)throw new Exception("表格粘贴后的列和值");
 }
 internal void CheckSampleOption(){
  if(!ready||apply.Enabled||!useSamples.Visible||!message.Text.Contains("已分为 3 列")||!message.Text.Contains("第 3 行"))
   throw new Exception("分列与时间轴提示 "+message.Text);
  useSamples.PerformClick();
  if(!apply.Enabled||type.SelectedIndex!=8||useSamples.Visible)throw new Exception("改用样本序号");
  Import();
  if(Result==null||!Result.ByRow||Result.T[2]!=2||Result.Get("time")[1]!=0||Result.Get("压力")[1]!=14)
   throw new Exception("样本序号保留原数据");
 }
 internal void CheckDelimiterPreview(){
  if(!ready||!apply.Enabled||!detected.Text.Contains("第 3 行")||fields.Length!=4||
     fields[2]!="列3"||rows[1][3]!="2")throw new Exception("自动识别预览 "+detected.Text+" "+message.Text);
 }
 internal void CheckOverride(){
  headerRow.Value=1;
  if(ready||apply.Enabled||sourcePreview.Rows.Count==0)throw new Exception("错误表头不会显示原文");
  headerRow.Value=3;
  separator.Text="~";
  if(!ready||!apply.Enabled||fields.Length!=3||sourcePreview.Rows[1].Cells[1].Value.ToString()!="13")
   throw new Exception("自定义字符及行号预览 "+detected.Text+" "+message.Text);
  Import();
  if(Result==null||Result.Get("转速")[1]!=13||Result.Table.HeaderRow!=3||Result.Table.Separator!="~")
   throw new Exception("预览和导入不一致");
 }
}
partial class MainForm {
 internal static void TableTests(string dir){
  int cases=0;
  Action<bool,string> check=(ok,msg)=>{if(!ok)throw new Exception("分隔符测试失败  "+msg);cases++;};
  string input=Path.Combine(dir,"分隔符验证.txt");
  Func<string,Data> read=s=>{File.WriteAllText(input,s,Encoding.UTF8);return Data.Load(input);};
  foreach(string sep in TableReader.Separators){
   string sample="时间/速度/状态\n0/10/0\n0.1/11/1\n0.2/12/2\n";
   Data d=read(sample.Replace("/",sep));
   check(d.Get("状态")[2]==2&&d.Get("速度")[1]==11&&d.T[2]==.2,"基本分隔符 "+sep);
  }
  foreach(bool bigEndian in new[]{false,true}){
   File.WriteAllText(input,"时间\t速度\t状态\t\n0\t1234\t0\n1\t1250\t2\n",new UnicodeEncoding(bigEndian,false));
   check(Data.Load(input).Get("速度")[1]==1250,"无 BOM 的 UTF-16");
  }
  var units=read("# time [ms] 转速 (rpm) 状态\n0 90 0\n100 93 1");
  check(units.T[1]==.1&&units.Get("转速(rpm)")[1]==93,"表头前缀和独立单位");
  var x=read("\n时间\t速度\t状态\t\n0\t2\t0\n1\t3\t1\n");
  check(x.Get("状态")[1]==1&&x.Y.Count==3,"表头末尾 Tab");
  x=read("\t时间\t速度\t状态\n0\t2\t0\n1\t3\t1\n");
  check(x.Get("速度")[0]==2&&x.T[1]==1,"表头开头 Tab");
  x=read("time\t\t转速\t\t状态\t\n  0   10\t0\n1    11   1\n2\t12\t2");
  check(x.Get("转速")[2]==12&&x.Get("状态")[1]==1,"连续 Tab 与空格混排");
  x=read("time\t\tB\n0\t10\t1\n1\t\t2\n2\t12\t3");
  check(x.Get("列2")[2]==12&&double.IsNaN(x.Get("列2")[1])&&x.Get("B")[1]==2,"真实缺列名与 TSV 缺测点");
  x=read("time,,B,列2,B\n0,9,3,4,5\n1,,8,7,6");
  check(double.IsNaN(x.Get("列2_2")[1])&&x.Get("B_2")[0]==5&&x.Get("列2")[1]==7,"补名不冲突");
  x=read("time|\"速度, 指令; A|B\"|状态|\n0|2|0|\n1|3|1|");
  check(x.Get("速度, 指令; A|B")[1]==3&&x.Y.Count==3,"带引号的符号和末尾分隔符");
  x=read("time  Motor speed  目标值\n0  1.25  6\n1  3.75  7");
  check(x.Get("Motor speed")[0]==1.25,"多空格与列名内空格");
  x=read("time,电压,状态\n0,\"1.1\",1\n1,,2\n2,5.2,0");
  check(double.IsNaN(x.Get("电压")[1])&&x.Get("状态")[1]==2,"CSV 保留空值");
  x=read("年月日时分秒记录\n年；月；日；时；分；秒；转速\n2025；1；1；12；0；1；300\n2025；1；1；12；0；2；500");
  check(x.Get("转速")[1]==500&&x.T[1]==1,"说明行与全角分号");
  x=read("设备记录\n\n时间|转速||状态\n0|1200|3.2|1\n0.05|1250||2\n0.1|1300|3.4|2\n0.15|1270|3.1|0");
  check(x.Get("列3")[0]==3.2&&double.IsNaN(x.Get("列3")[1])&&x.Get("状态")[1]==2,"前置文字与缺失列名");
  using(var dialog=new TimeImport(input)){
   dialog.Show();Application.DoEvents();dialog.CheckDelimiterPreview();
   CaptureDialog(dialog,dir,"delimiter-preview");dialog.Close();
  }
  File.WriteAllText(input,"采集记录\n转速控制试验\n时间~转速~状态\n0~10~1\n1~13~2");
  using(var dialog=new TimeImport(input)){
   dialog.Show();Application.DoEvents();dialog.CheckOverride();
   var template=new Template{Time=dialog.Result.Time,Table=dialog.Result.Table};
   var json=Path.Combine(dir,"自定义分隔符.json");
   Plot.Write(json,template);check(Plot.Run(input,Plot.Read(json)).Get("转速")[1]==13,"手动选项套模板");
   dialog.Close();
  }
  string problem=null;
  try{read("\ntime|a|b\n0|1|2\n1|4\n2|3|4");}catch(InvalidDataException e){problem=e.Message;}
  check(problem!=null&&problem.Contains("第 4 行")&&problem.Contains("2 列")&&problem.Contains("3 列"),"列数错误定位 "+problem);
  using(var dialog=new TimeImport(TableSource.Pasted("time_ms\t电机 转速\t\t状态\r\n0\t10\t2\t0\r\n100\t\t5\t2\r\n"))){
   dialog.Show();Application.DoEvents();dialog.CheckPasted();dialog.Close();
  }
  using(var dialog=new TimeImport(TableSource.Pasted("time\t压力\t状态\r\n0\t12\t0\r\n0\t14\t1\r\n1\t13\t2\r\n"))){
   dialog.Show();Application.DoEvents();CaptureDialog(dialog,dir,"time-help");
   dialog.CheckSampleOption();dialog.Close();
  }
  bool rejected=false;
  try{TableSource.Pasted("单行表头");}catch(InvalidDataException){rejected=true;}
  check(rejected,"无数据时不能粘贴");
  problem=null;
  try{read("设备信息\n\ntime\t信号\n1\t123\n1\t124\n2\t125");}catch(Exception ex){problem=ex.Message;}
  check(problem!=null&&problem.Contains("第 5 行")&&problem.Contains("重复"),"实际时间错误行号 "+problem);
  File.WriteAllText(Path.Combine(dir,"table-pass.txt"),"PASS "+cases+" + UI");
 }
}
