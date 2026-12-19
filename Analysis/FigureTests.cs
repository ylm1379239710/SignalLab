using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Xml.Linq;

partial class FigureDialog {
 internal void Exercise(string dir){
  if(original.Text!="m/s"||convert.Checked)throw new Exception("换算默认状态错误");
  name.Text="飞行速度";
  unit.Text="自定义单位";DrawPreview();
  if(Draft.YFactor!=1||Draft.YCaption!="飞行速度 (自定义单位)")throw new Exception("自定义单位");
  convert.Checked=true;original.SelectedItem="m/s";
  if(unit.Items.Contains("kPa")||!unit.Items.Contains("km/h"))throw new Exception("单位维度筛选");
  unit.SelectedItem="km/h";grid.Checked=true;title.Checked=true;
  DrawPreview();Application.DoEvents();
  if(!apply.Enabled||preview.Image==null)throw new Exception(message.Text);
  using(var img=new Bitmap(Width,Height)){
   DrawToBitmap(img,new Rectangle(0,0,Width,Height));img.Save(Path.Combine(dir,"units.png"),ImageFormat.Png);
  }
  apply.PerformClick();
 }
}

partial class Scope {
 internal void SimulateAxisClick(){
  Refresh();
  var pt=new Point(12,box.Top+box.Height/2);
  if(!OnYAxis(pt))throw new Exception("未识别 Y 轴区域");
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,pt.X,pt.Y,0));
 }
 internal void VerifyUnits(MeasurePin pin,double expected){
  Refresh();
  if(Math.Abs(DisplayValue(pin,"速度")-expected)>1e-9||ReadValue(pin,"速度")!=expected.ToString("G7"))
   throw new Exception("图中读数换算");
  if(box.Height<30||box.Width<120)throw new Exception("坐标轴布局");
 }
}
partial class MainForm {
 internal void TestPaper(string dir){
  Action<bool,string> check=(ok,msg)=>{if(!ok)throw new Exception("学术出图测试失败 "+msg);};
  Size=new Size(1330,870);Demo();Application.DoEvents();
  var origin=Current();var plot=cards[origin].Plot;
  var input=data.Get("速度").ToArray();var sec=data.T.ToArray();
  string svg=Path.Combine(dir,"speed.svg");
  Plot.SaveSvg(svg,data,origin,Selected());
  var doc=XDocument.Load(svg);var ns=doc.Root.Name.Namespace;
  check(doc.Descendants(ns+"text").Any(el=>el.Value=="速度 (m/s)")&&!doc.Descendants(ns+"image").Any(),"SVG 矢量及单位");
  check(doc.Descendants(ns+"polyline").Count(el=>((string)el.Attribute("points")).Trim().Split(' ').Length==601)==3,"全部 601 个点");
  var png=Path.Combine(dir,"demo","001_速度跟踪_全程.png");
  using(var img=Image.FromFile(png))check(img.Width==1800&&Math.Abs(img.HorizontalResolution-300)<.2&&Math.Abs(img.VerticalResolution-300)<.2,"PNG 分辨率");
  check(new AxisTicks(-.413,.413,2).Values.Count>=3,"小图刻度");
  check(new AxisTicks(-.0000003,.0000005,4).Suffix.Contains("10"),"极小量级");
  check(new AxisTicks(1700000000,1700000001,5,1700000000).Labels.Distinct().Count()>3,"时间戳");
  check(Math.Abs(Units.Factor("rad","°")*Math.PI-180)<1e-10&&Units.Factor("m","mm")==1000,"角度与长度换算");
  bool rejected=false;
  try{Units.Factor("m/s","V");}catch(Exception){rejected=true;}
  check(rejected,"拒绝跨量纲换算");
  var pin=clock.AddPin(143);cards[origin].SetReadings(true);
  Exception failure=null;
  using(var auto=new Timer{Interval=230}){
   auto.Tick+=(o,e)=>{
    var dialog=Application.OpenForms.OfType<FigureDialog>().FirstOrDefault();
    if(dialog==null)return;
    auto.Stop();
    try{dialog.Exercise(dir);}catch(Exception ex){failure=ex;dialog.Close();}
   };
   auto.Start();plot.SimulateAxisClick();
  }
  if(failure!=null)throw failure;
  check(origin.YUnit=="km/h"&&origin.YFromUnit=="m/s"&&origin.ShowGrid&&origin.ExportTitle,"保存样式");
  check(plan.Charts[1].YUnit=="m/s"&&plan.Charts[1].YFactor==1,"独立单位");
  plot.VerifyUnits(pin,input[143]*3.6);
  check(input.SequenceEqual(data.Get("速度"))&&sec.SequenceEqual(data.T),"原数据不变");
  check(PinRows().Last().Split(',')[4]==Data.Num(input[143]),"CSV 保留原单位");
  ScreenImage(dir,"converted");
  Duplicate(origin);
  check(Current().YCaption==origin.YCaption&&Current().YFactor==origin.YFactor,"复制图表");
  string file=Path.Combine(dir,"style.json");Plot.Write(file,plan);
  Apply(Plot.Read(file));Application.DoEvents();
  var saved=plan.Charts[0];
  check(saved.YCaption=="飞行速度 (km/h)"&&saved.ShowGrid&&saved.ExportTitle&&Math.Abs(saved.YFactor-3.6)<1e-9,"模板恢复");
  check(Plot.Export(Path.Combine(dir,"styled"),data,plan.Charts.Take(1),data.Phases)==3,"分阶段出图");
  string timed=Path.Combine(dir,"segment.svg");Plot.SaveSvg(timed,data,saved,data.Phases[1]);
  check(XDocument.Load(timed).Descendants(ns+"text").Any(el=>el.Value.Contains("巡航 #1")),"阶段标题");
  var sample=new Data{Time="t",T=new[]{0.0,1,2,3,4,5}};
  sample.Y["X"]=new[]{5.0,4,3,2,1,0};
  sample.Y["Y&1"]=new[]{1.0,1,double.NaN,1,1,1};
  var panel=new PanelSpec{Title="A < B & C",X="X",Columns=new[]{"Y&1"},YUnit="m/s²"};
  string xy=Path.Combine(dir,"xy-gap.svg");
  Plot.SaveSvg(xy,sample,panel,new Span{Start=0,End=5,Name="全程"});
  var gap=XDocument.Load(xy);
  check(gap.Descendants(ns+"polyline").Count(el=>(string)el.Attribute("stroke-width")=="4.4")==2,"缺失数据断线");
  check(gap.Descendants(ns+"text").Any(el=>el.Value=="Y&1 (m/s²)"),"特殊字符");
  panel.Dots=true;
  Plot.SaveSvg(xy,sample,panel,new Span{Start=0,End=5,Name="全程"});
  check(XDocument.Load(xy).Descendants(ns+"circle").Count()==5,"散点图");
  File.WriteAllText(Path.Combine(dir,"figures.txt"),"PASS");
 }
}
