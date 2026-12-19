using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Linq;

partial class Scope {
 internal void DragTag(MeasurePin pin,double dx,double y){
  Refresh();
  var r=tags[pin];int sx=r.Left+r.Width/2,sy=r.Top+r.Height/2;
  int ex=(int)Math.Round(PX(X[pin.Index])+box.Width*dx),ey=(int)Math.Round(box.Top+box.Height*y);
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,sx,sy,0));
  OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,ex,ey,0));
  OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,ex,ey,0));
  Refresh();if(!tags[pin].Contains(ex,ey))throw new Exception("拖动标签未命中");
 }
 internal void EditLegend(string key){
  Refresh();var item=legend.First(k=>k.Value==key).Key;
  OnMouseDown(new MouseEventArgs(MouseButtons.Right,1,item.Left+3,item.Top+3,0));
 }
}
partial class StrokeEditor {
 internal void SetTestValues(Color c,int line,decimal pt){
  pattern.SelectedIndex=line;weight.Value=pt;SetColor(c);
 }
}
partial class AnnotationDialog {
 internal void TestXLine(){
  showName.Checked=time.Checked=false;
  lineEditor.SetTestValues(Color.FromArgb(133,55,93),2,1.2m);
  input.Text="进入巡航";ok.PerformClick();
 }
}
partial class FigureDialog {
 internal void LinePreview(string dir){
  onlyCaption.Checked=true;
  tabs.SelectedIndex=1;Application.DoEvents();
  targets.SelectedIndex=0;
  lineStyle.SetTestValues(Color.FromArgb(179,199,217),3,.48m);
  if(!lineGrid.Checked||!Draft.ShowGrid)throw new Exception("修改网格样式未启用网格");
  targets.SelectedIndex=1;
  lineStyle.SetTestValues(Color.FromArgb(36,86,160),0,1.44m);
  targets.SelectedIndex=2;
  lineStyle.SetTestValues(Color.FromArgb(187,66,39),1,.96m);
  DrawPreview();Application.DoEvents();
  if(preview.Image==null||!apply.Enabled)throw new Exception("线型预览失败 "+message.Text);
  using(var shot=new Bitmap(Width,Height)){
   DrawToBitmap(shot,new Rectangle(0,0,Width,Height));shot.Save(Path.Combine(dir,"line-options.png"),ImageFormat.Png);
  }
  apply.PerformClick();
 }
}
partial class MainForm {
 void LineDialog<T>(Action open,Action<T> exercise) where T:Form{
  bool ran=false;Exception failure=null;
  using(var timer=new Timer{Interval=220}){
   timer.Tick+=(o,e)=>{
    var dlg=Application.OpenForms.OfType<T>().FirstOrDefault(f=>typeof(T)!=typeof(Form)||f.Text=="曲线样式");
    if(dlg==null)return;
    timer.Stop();ran=true;
    try{exercise(dlg);}catch(Exception ex){failure=ex;dlg.Close();}
   };
   timer.Start();open();
  }
  if(!ran)throw new Exception("没有打开样式窗口 "+typeof(T).Name);
  if(failure!=null)throw failure;
 }
 internal void TestStrokeStyles(string dir){
  Action<bool,string> check=(ok,msg)=>{if(!ok)throw new Exception("线条样式测试失败 "+msg);};
  Demo();Application.DoEvents();
  var chart=Current();var plot=cards[chart].Plot;
  var a=clock.AddPin(76);var b=clock.AddPin(214);b.Caption="退出巡航";clock.NotifyPins();Application.DoEvents();
  LineDialog<AnnotationDialog>(()=>plot.OpenPinLabel(a),dlg=>dlg.TestXLine());
  check(a.Style.Pattern==2&&a.HideName&&a.HideTime&&a.Style.WidthPt==1.2,"标注编辑");
  plot.DragTag(a,.067,.30);
  check(a.Index==76&&Math.Abs(a.Placement(chart).DX-.067)<.002&&Math.Abs(a.Placement(chart).Y-.3)<.01,"拖动标注不改变时间");
  check(a.Placement(plan.Charts[1])==null,"每张图独立位置");
  plot.PinGesture(76,90);
  check(a.Index==90&&a.Placement(chart)!=null,"竖线仍可移动");
  clock.MovePin(a,76);
  plot.DragTag(b,.087,.30);
  var svg=Path.Combine(dir,"styles.svg");
  Func<XDocument> save=()=>{
   Plot.SaveSvg(svg,data,chart,Selected(),PinSnapshot());
   return XDocument.Load(svg);
  };
  var doc=save();var ns=doc.Root.Name.Namespace;
  Func<string,XElement> group=id=>doc.Descendants(ns+"g").SingleOrDefault(n=>(string)n.Attribute("id")==id);
  Func<string,string[]> headers=id=>group(id).Elements(ns+"text").Select(n=>n.Value).ToArray();
  check(headers("cursor-labels")[0]=="进入巡航"&&headers("cursor-labels")[1].Contains("21.4 s"),"单条游标隐藏编号和时间");
  check(group("grid")==null,"默认不显示网格");
  LineDialog<Form>(()=>plot.EditLegend("平滑速度"),dlg=>{
   dlg.Controls.OfType<StrokeEditor>().Single().SetTestValues(Color.DarkOrchid,4,1.08m);
   dlg.DialogResult=DialogResult.Cancel;
  });
  check(!chart.CurveStrokes.ContainsKey("平滑速度"),"取消图例编辑");
  LineDialog<Form>(()=>plot.EditLegend("平滑速度"),dlg=>{
   dlg.Controls.OfType<StrokeEditor>().Single().SetTestValues(Color.FromArgb(12,129,107),4,1.08m);
   dlg.DialogResult=DialogResult.OK;
  });
  check(chart.Curve("平滑速度").Pattern==4,"图例单独设置线型");
  LineDialog<FigureDialog>(()=>plot.SimulateAxisClick(),dlg=>dlg.LinePreview(dir));
  check(chart.CaptionOnly&&chart.ShowGrid&&chart.CurveStrokes.Count==3,"应用网格与曲线");
  doc=save();
  check(headers("cursor-labels").SequenceEqual(new[]{"进入巡航","退出巡航"}),"仅导出自写标注");
  var line=group("xlines").Elements(ns+"polyline").First();
  check((string)line.Attribute("stroke")=="#85375D"&&(string)line.Attribute("stroke-width")=="5"&&
   (string)line.Attribute("stroke-dasharray")=="25 10 6 10","竖线颜色、粗细、线型");
  var grid=group("grid").Elements(ns+"polyline").ToList();
  check(grid.Count>=6&&grid.All(el=>(string)el.Attribute("stroke")=="#B3C7D9"&&(string)el.Attribute("stroke-width")=="2"&&
   (string)el.Attribute("stroke-dasharray")=="2.4 4"),"网格颜色、粗细、线型");
  var pts=grid.Select(el=>((string)el.Attribute("points")).Trim().Split(' ',',' )).ToArray();
  check(pts.Any(v=>v[0]==v[2])&&pts.Any(v=>v[1]==v[3]),"纵横网格");
  var curves=doc.Descendants(ns+"polyline").Where(el=>((string)el.Attribute("points")).Length>1000).ToArray();
  check(curves.Length==3&&(string)curves[0].Attribute("stroke")=="#2456A0"&&curves[0].Attribute("stroke-dasharray")==null&&
   (string)curves[0].Attribute("stroke-width")=="6"&&(string)curves[1].Attribute("stroke-dasharray")=="22 10.8"&&
   (string)curves[2].Attribute("stroke-dasharray")=="36 9 5.4 9 5.4 9","每条曲线独立样式");
  var label=group("cursor-labels").Elements(ns+"text").First();
  double cy=double.Parse(((string)label.Attribute("transform")).Split(' ',')')[1],CultureInfo.InvariantCulture);
  check(cy>310&&cy<370,"自由标注导出位置");
  clock.Track(a.Index);ScreenImage(dir,"line-ui");
  using(var img=Plot.Render(data,chart,Selected(),PinSnapshot()))img.Save(Path.Combine(dir,"styles.png"),ImageFormat.Png);
  var template=Path.Combine(dir,"line-template.json");
  plan.Cursors=PinSnapshot();Plot.Write(template,plan);
  Apply(Plot.Read(template));Application.DoEvents();
  chart=Current();plot=cards[chart].Plot;a=clock.Pins[0];b=clock.Pins[1];
  check(a.Style.Pattern==2&&a.HideName&&b.Placement(chart)!=null&&chart.ShowGrid&&chart.CaptionOnly&&
   chart.GridStroke.WidthPt==.48&&chart.Curve("平滑速度").Pattern==4,"样式随模板恢复");
  plot.OpenTextMenu(33,7,3);
  check(!chart.ShowGrid,"空白处网格开关");
  plot.OpenTextMenu(33,7,3);
  FillPinMenu(pinMenu.Items,a);
  pinMenu.Items.Cast<ToolStripItem>().Single(i=>i.Text=="恢复标注自动位置").PerformClick();
  check(a.Placement(chart)==null&&b.Placement(chart)!=null,"恢复单个标注位置");
  Duplicate(chart);
  var copy=Current();copy.CurveStrokes["速度"].Pattern=3;copy.GridStroke.WidthPt=3;
  check(chart.Curve("速度").Pattern==0&&chart.GridStroke.WidthPt==.48,"复制图表独立样式");
  clock.RemovePin(b);
  var next=clock.AddPin(214);
  check(next.Name=="B"&&next.Placement(chart)==null&&next.Placement(copy)==null,"替换游标不继承旧位置");
  File.WriteAllText(Path.Combine(dir,"strokes.txt"),"PASS");
 }
}
