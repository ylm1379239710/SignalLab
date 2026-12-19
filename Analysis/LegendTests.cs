using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Xml.Linq;

partial class Scope {
 internal void MoveLegendForTest(double x,double y){
  Refresh();
  var start=Point.Round(new PointF(legendBox.Left+10,legendBox.Top+10));
  var end=new Point(box.Left+(int)(x*box.Width),box.Top+(int)(y*box.Height));
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,start.X,start.Y,0));
  OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,end.X,end.Y,0));
  OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,end.X,end.Y,0));
  Refresh();
  if(y>=0&&(!Chart.Legend.Inside||!legendArea.Contains(legendBox)))throw new Exception("图内图例越界 "+legendArea+" "+legendBox);
 }
}
partial class FigureDialog {
 internal void TestLegendUI(string dir){
  tabs.SelectedIndex=2;Application.DoEvents();
  if(alias.Text!="实测速度")throw new Exception("图例名称丢失");
  legendSignal.SelectedIndex=1;alias.Text="目标值 <A & B>";
  legendSignal.SelectedIndex=2;alias.Text="滑动平均";
  fontList.SelectedItem="Arial";fontSize.Value=10.5m;heavy.Checked=true;
  legendMode.SelectedIndex=0;density.SelectedIndex=2;
  DrawPreview();Application.DoEvents();
  var source=ImageRect(legendFrame);var area=ImageRect(plotFrame);
  BeginPreviewDrag(new MouseEventArgs(MouseButtons.Left,1,(int)source.Left+8,(int)source.Top+5,0));
  var destination=new Point((int)(area.Left+area.Width*.51),(int)(area.Top+area.Height*.51));
  MovePreviewDrag(destination);EndPreviewDrag(destination);
  if(!Draft.Legend.Inside||!plotFrame.Contains(legendFrame))throw new Exception("拖入出图预览失败");
  legendMode.SelectedIndex=2;DrawPreview();
  if(!apply.Enabled||preview.Image==null)throw new Exception(message.Text);
  var from=ImageRect(legendFrame);
  BeginPreviewDrag(new MouseEventArgs(MouseButtons.Left,1,(int)from.Left+9,(int)from.Top+9,0));
  var plot=ImageRect(plotFrame);
  var finish=new Point((int)(plot.Left+(plot.Width-from.Width)*.82+9),(int)(plot.Top+(plot.Height-from.Height)*.47+9));
  MovePreviewDrag(finish);EndPreviewDrag(finish);Application.DoEvents();
  if(Math.Abs(Draft.Legend.X-.82)>.03||Math.Abs(Draft.Legend.Y-.47)>.03)throw new Exception("预览位置");
  using(var shot=new Bitmap(Width,Height)){
   DrawToBitmap(shot,new Rectangle(0,0,Width,Height));shot.Save(Path.Combine(dir,"legend-options.png"),ImageFormat.Png);
  }
  apply.PerformClick();
 }
}
partial class MainForm {
 internal void TestLegendStyles(string dir){
  Action<bool,string> check=(ok,msg)=>{if(!ok)throw new Exception("图例测试失败 "+msg);};
  Demo();Application.DoEvents();
  var chart=Current();var plot=cards[chart].Plot;
  var raw=data.Get("速度").ToArray();
  LineDialog<Form>(()=>plot.EditLegend("速度"),f=>{
   f.Controls.OfType<TextBox>().Single().Text="实测速度";
   f.DialogResult=DialogResult.OK;
  });
  check(chart.Legend.Caption("速度")=="实测速度"&&chart.Columns[0]=="速度"&&data.Get("速度").SequenceEqual(raw),"右键改名");
  plot.MoveLegendForTest(.6,.56);
  check(chart.Hidden.Count==0&&chart.Legend.X>0&&!plan.Charts[1].Legend.Inside,"拖动不会隐藏曲线或改变其他图");
  plot.MoveLegendForTest(1,1);
  check(chart.Legend.X==1&&chart.Legend.Y==1,"边界");
  plot.MoveLegendForTest(.5,-.2);
  check(!chart.Legend.Inside,"移回上方");
  LineDialog<FigureDialog>(()=>plot.SimulateAxisClick(),dlg=>dlg.TestLegendUI(dir));
  check(chart.Legend.Inside&&chart.Legend.Vertical&&chart.Legend.Bold&&chart.Legend.Family=="Arial"&&chart.Legend.Points==10.5,"字体与布局");
  check(chart.ShowGrid&&chart.GridDivisions==2,"选择密度自动开启网格");
  var before=chart.Legend.X;
  ScreenImage(dir,"legend-ui");
  var span=Selected();
  Func<string,XDocument> export=name=>{
   var file=Path.Combine(dir,name+".svg");
   Plot.SaveSvg(file,data,chart,span,PinSnapshot());return XDocument.Load(file);
  };
  var doc=export("legend");
  var ns=doc.Root.Name.Namespace;
  Func<XDocument,string,XElement> group=(d,id)=>d.Descendants(ns+"g").Single(el=>(string)el.Attribute("id")==id);
  var text=group(doc,"legend").Elements(ns+"text").ToList();
  check(text.Select(el=>el.Value).SequenceEqual(new[]{"实测速度","目标值 <A & B>","滑动平均"}),"特殊字符");
  check(text.All(el=>((string)el.Attribute("font-family")).StartsWith("Arial,")&&(string)el.Attribute("font-weight")=="bold"&&
   (string)el.Attribute("font-size")=="43.75"),"SVG 字体与字号");
  int count=0;
  var normal=doc.Descendants(ns+"text").Select(el=>el.Value).ToArray();
  foreach(int n in AxisTicks.Densities){
   chart.GridDivisions=n;
   var d=export("grid-"+n);
   int now=group(d,"grid").Elements(ns+"polyline").Count();
   check(now>count&&normal.SequenceEqual(d.Descendants(ns+"text").Select(el=>el.Value)),"网格密度 "+n);
   count=now;
  }
  chart.GridDivisions=2;
  using(var png=Plot.Render(data,chart,span,PinSnapshot()))png.Save(Path.Combine(dir,"legend.png"),ImageFormat.Png);
  clock.Range(12,30);plot.Refresh();
  check(chart.Legend.X==before,"缩放保持相对位置");
  clock.Reset();clock.AddPin(125);cards[chart].SetReadings(true);plot.Refresh();
  plot.MoveLegendForTest(.38,.64);
  check(chart.Hidden.Count==0&&clock.Pins[0].Index==125,"读数表和游标兼容");
  string path=Path.Combine(dir,"legend-template.json");plan.Cursors=PinSnapshot();Plot.Write(path,plan);Apply(Plot.Read(path));Application.DoEvents();
  chart=Current();
  check(chart.Legend.Inside&&chart.Legend.Vertical&&chart.Legend.Caption("速度")=="实测速度"&&chart.GridDivisions==2,"模板恢复");
  var draft=chart.ForPreview();draft.Legend.Rename("速度","未应用");
  Duplicate(chart);Current().Legend.Rename("速度","副本");Current().GridDivisions=1;
  check(chart.Legend.Caption("速度")=="实测速度"&&chart.GridDivisions==2,"取消编辑及副本隔离");
  var one=new PanelSpec{Columns=new[]{"速度"},Title="速度",Legend=new LegendStyle{Inside=true,Points=28,X=1,Y=1}};
  one.Legend.Rename("速度",new string('长',100));
  RectangleF area,rect;
  using(var image=Plot.PreviewImage(data,one,span,null,out area,out rect))check(area.Contains(rect)&&!rect.IsEmpty,"长图例限制在图内");
  File.WriteAllText(Path.Combine(dir,"legend.txt"),"PASS");
 }
}
