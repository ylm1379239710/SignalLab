using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;

static class CalendarTests {
 public static void Run(string dir){
  Action<bool,string> check=(ok,msg)=>{if(!ok)throw new Exception("时间解析 "+msg);};
  string f=Path.Combine(dir,"dates.csv");
  Func<string,Data> read=content=>{File.WriteAllText(f,content,Encoding.UTF8);return Data.Load(f);};
  Action<string,string> invalid=(text,msg)=>{
   string problem=null;try{read(text);}catch(Exception e){problem=e.Message;}
   check(problem!=null&&problem.Contains(msg),"预期 "+msg+" 实际 "+problem);
  };
  var d=read("年,月,日,时,分,秒,毫秒,电机转速\n2024,12,31,23,59,59,990,5\n2025,1,1,0,0,0,0,6\n2025,1,1,0,0,1,10,8");
  check(d.T.SequenceEqual(new[]{0d,.01,1.02})&&d.Y.Count==2&&d.StampAt(0)=="2024-12-31 23:59:59.99"&&
   d.StampAt(1)=="2025-01-01 00:00:00","七列跨年");
  var template=new Template{Calendar=d.Mapping,Time=d.Time};
  template.Steps.Add(new Recipe{Name="变化率",Kind="求导",Expr="[电机转速]"});
  template.Charts.Add(new PanelSpec{Columns=new[]{"变化率"},Title="变化率"});
  var name=Path.Combine(dir,"calendar.json");Plot.Write(name,template);
  File.WriteAllText(Path.Combine(dir,"time-fields.csv"),File.ReadAllText(f),Encoding.UTF8);
  File.WriteAllText(f,"电机转速,月,年,日,时,分,秒,毫秒\n2,2,2024,29,23,59,59,995\n3,3,2024,1,0,0,0,0",Encoding.UTF8);
  var next=Plot.Run(f,Plot.Read(name));check(next.Get("变化率")[1]==200,"按列名套用和闰日计算");
  d.Save(Path.Combine(dir,"time-export.csv"),d.Phases[0]);
  var again=Data.Load(Path.Combine(dir,"time-export.csv"));
  check(again.T.SequenceEqual(d.T)&&again.Y.Count==2&&again.StampAt(1)==d.StampAt(1),"时间导出重读");
  check(read("Year,Month,Day,Hour,Minute,Second,x\n2026,1,1,0,0,0.123456,3\n2026,1,1,0,0,0.123457,4").T[1]==1e-6,"小数秒");
  check(read("YYYY,MM,DD,HH,MM,SS,x\n2024,1,31,23,59,59,1\n2024,2,1,0,0,1,2").T[1]==2,"两个 MM");
  check(read("日期,时间,A\n2026/5/3,12:34:56.789,1\n2026/5/3,12:34:56.790,2").T[1]==.001,"两列时间");
  check(read("date,time,x\n20261231,235959,1\n20270101,000000,2").T[1]==1,"紧凑日期和时间");
  check(read("日期,时,分,秒,A\n2026年1月1日,1,1,1,1\n2026年1月1日,1,2,1,2").T[1]==60,"中文日期");
  check(read("日期时间,A\n2026-12-19 12:34:56,9\n2026-12-20 12:34:56,10").T[1]==86400,"单列日期时间");
  check(read("TimeStamp,A\n20261231235959.999,1\n20270101000000.1,2").T[1]==.101,"紧凑单列");
  d=read("time,x\n2026-01-01T08:00:00+08:00,1\n2026-01-01T00:00:00.001Z,2");
  check(d.T[1]==.001&&d.StampAt(0)=="2026-01-01 00:00:00Z","时区");
  check(read("时,分,秒,纳秒,z\n23,59,59,999999999,1\n0,0,0,0,2").T[1]==1e-9,"无日期跨午夜");
  check(read("time,x\n23:59:59.9,0\n00:00:00.3,2").T[1]==.4,"时刻跨午夜");
  check(read("time_ms,y\n0,2\n100,4").T[1]==.1,"单位识别");
  invalid("年,月,日,时,分,秒,A\n2023,2,29,12,0,0,0","日期无效");
  invalid("时间,A\n11:00:00,0\n11:00:00,1","重复");
  invalid("时间,A\n11:00:00,0\n10:59:59,1","倒退");
  invalid("时间,A\n2025-01-01 12:30:60,3","第 2 行");
  var manual=new CalendarMapping{Date="A",Clock="B",Order="dmy",KeepComponents=true};
  File.WriteAllText(f,"A,B,C\n31/12/2026,23:59:59,3\n01/01/2027,00:00:01,2");
  check(Data.Load(f,null,1,false,manual).T[1]==2,"手选日期顺序");
  d=read("Y,M,D,H,M,S,Z\n2024,12,31,23,59,59,2\n2025,1,1,0,1,1,8");
  check(d.T[1]==62,"年月日字段简写");
  var gbk="年,月,日,时,分,秒,电压\n2025,1,1,0,0,0,10\n2025,1,1,0,0,1,11";
  File.WriteAllText(f,gbk,Encoding.GetEncoding(936));
  check(Data.Load(f).Get("电压")[1]==11,"GBK 中文时间列");
  d=read("time_ms,value\n0,1\n1000,2");
  d.Save(f,d.Phases[0]);check(Data.Load(f).T[1]==1,"毫秒转秒后导出重读");
  d=read("Date,HH,mm,SS,signal\n2026-12-31,23,59,59,1\n2027-01-01,0,0,1,2");
  check(d.T[1]==2,"日期时分秒分列");
  d=read("年,月,日,时刻,速度\n2026,12,31,23:59:59,1\n2027,1,1,00:00:01,2");
  check(d.T[1]==2,"年月日时刻分列");
  d=read("Time,速度\n2026年12月31日23时59分59秒,1\n2027年1月1日00时00分01秒,2");
  check(d.T[1]==2,"中文年月日单列");
  File.WriteAllText(Path.Combine(dir,"calendar-pass.txt"),"PASS");
 }
}
sealed partial class TimeImport {
 internal void Exercise(){
  if(type.SelectedIndex!=1||!apply.Enabled||fraction.Text!="毫秒")throw new Exception("六列预识别");
  minute.SelectedItem=month.Text;if(apply.Enabled)throw new Exception("时间列重复映射");
  minute.SelectedItem="分";keep.Checked=true;Import();
  if(Result==null||Result.Y.Count!=9)throw new Exception("时间分量保留");
 }
}
partial class MainForm {
 void TestTimeImport(string folder){
  var f=Path.Combine(folder,"time-fields.csv");
  LoadFile(f);
  if(data.T[1]!=.01||Signals().Length!=1||Current().Columns[0]!="电机转速"||plan.Calendar==null)throw new Exception("合成时间轴");
  clock.Track(1);PinHere();
  if(!PinRows().Last().Contains("2025-01-01 00:00:00"))throw new Exception("游标时刻");
  using(var dlg=new TimeImport(f,null,data)){dlg.Show(this);CaptureDialog(dlg,folder,"time-import");dlg.Exercise();}
  string demo=Path.Combine(Root,"时间分列示例.csv");
  LoadFile(demo);ToggleClock();clock.Track(80);PinHere();
  if(!data.ClockLabels||data.T[80]!=4||data.AxisMoment(4)!="00:00:00"||Current().Columns.Length!=2)throw new Exception("切换时间标注");
  var t=Path.Combine(folder,"timestamped.json");plan.Cursors=PinSnapshot();Plot.Write(t,plan);
  var saved=Plot.Read(t);var replay=Plot.Run(demo,saved);
  if(!replay.ClockLabels||replay.StampAt(80)!="2027-01-01 00:00:00")throw new Exception("采集时刻模板");
  Plot.Export(Path.Combine(folder,"timestamped"),replay,saved.Charts,replay.Phases,saved.Cursors,new ImageSettings{Format="svg"});
  var svg=File.ReadAllText(Directory.GetFiles(Path.Combine(folder,"timestamped"),"*.svg").Single());
  if(!svg.Contains("00:00:00")||!svg.Contains("23:59:")||!svg.Contains("采集时刻"))throw new Exception("采集时刻出图");
  Plot.SaveFigure(Path.Combine(folder,"time-export.emf"),replay,saved.Charts[0],replay.Phases[0],saved.Cursors,new ImageSettings{Format="emf"});
  using(var dlg=new TimeImport(demo,null,data)){dlg.Show(this);CaptureDialog(dlg,folder,"time-sample");dlg.Close();}
  ScreenImage(folder,"calendar-chart");
  ToggleClock();if(data.ClockLabels||data.T[80]!=4)throw new Exception("还原相对秒数");
 }
}