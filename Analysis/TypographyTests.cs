using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Linq;
using System.Globalization;

partial class FigureDialog {
 internal void TestFonts(string dir){
  tabs.SelectedIndex=3;Application.DoEvents();
  typeface.SelectedItem="Arial";
  if(Draft.Fonts.Title.Points==Draft.Fonts.XTicks.Points||Draft.Fonts.Title.Family!="Arial"||Draft.Notes[0].Family!="Arial")
   throw new Exception("统一字体时丢失了字号或文字");
  points.Value=10;uniform.PerformClick();DrawPreview();
  if(Draft.Fonts.Parts().Any(x=>x.Points!=10)||Draft.Legend.Points!=10||Draft.Notes[0].Points!=10)
   throw new Exception("整张图统一字号失败");
  if(pinKeys.Count!=2)throw new Exception("字体设置缺少游标");
  title.Checked=true;
  part.SelectedIndex=1;points.Value=13;
  part.SelectedIndex=2;points.Value=11;
  part.SelectedIndex=3;points.Value=12;
  part.SelectedIndex=4;points.Value=8;
  part.SelectedIndex=5;points.Value=9;
  part.SelectedIndex=6;points.Value=8.5m;typeface.SelectedItem="Microsoft YaHei UI";
  part.SelectedIndex=7;points.Value=8;
  part.SelectedIndex=8;points.Value=10.5m;
  part.SelectedIndex=9;points.Value=11;
  part.SelectedIndex=FirstPin;points.Value=9;slant.Checked=true;
  part.SelectedIndex=FirstPin+2;points.Value=12;typeface.SelectedItem="Microsoft YaHei UI";
  DrawPreview();Application.DoEvents();
  if(!apply.Enabled||preview.Image==null)throw new Exception(message.Text);
  using(var shot=new Bitmap(Width,Height)){
   DrawToBitmap(shot,new Rectangle(0,0,Width,Height));shot.Save(Path.Combine(dir,"font-options.png"),ImageFormat.Png);
  }
  apply.PerformClick();
 }
}
partial class AnnotationDialog {
 internal void PickFont(string name,decimal pt){family.SelectedItem=name;size.Value=pt;ok.PerformClick();}
}
partial class MainForm {
 internal void TestAllFonts(string dir){
  Action<bool,string> check=(ok,msg)=>{if(!ok)throw new Exception("全图字体测试失败 "+msg);};
  Demo();Apply(Plot.Read(Path.Combine(Root,"游标标注示例.json")));Application.DoEvents();
  var spec=Current();var plot=cards[spec].Plot;
  LineDialog<FigureDialog>(()=>plot.SimulateAxisClick(),dlg=>dlg.TestFonts(dir));
  check(spec.Fonts.Readings.Points==10.5&&spec.Fonts.Title.Points==13&&spec.Legend.Points==8.5,"保存字号");
  string svg=Path.Combine(dir,"typography.svg");
  Plot.SaveSvg(svg,data,spec,Selected(),PinSnapshot());
  var doc=XDocument.Load(svg);var ns=doc.Root.Name.Namespace;
  var text=doc.Descendants(ns+"text").ToArray();
  Func<XElement,double> pt=el=>Math.Round(double.Parse((string)el.Attribute("font-size"),CultureInfo.InvariantCulture)*72/300,2);
  check(pt(text.First(t=>t.Value==spec.Title))==13,"图名");
  check(pt(text.First(t=>t.Value=="时间 (s)"))==11&&pt(text.First(t=>t.Value==spec.YCaption))==12,"轴标题");
  check(text.Any(t=>t.Value=="0"&&pt(t)==8)&&text.Any(t=>t.Value=="0"&&pt(t)==9),"横纵轴刻度");
  var a=text.First(t=>t.Value=="进入巡航");
  check(pt(a)==9&&(string)a.Attribute("font-style")=="italic"&&pt(text.First(t=>t.Value=="退出巡航"))==8,"各游标独立字体");
  check(pt(text.First(t=>t.Value=="第一次巡航"))==12&&pt(text.First(t=>t.Value=="实测速度"))==8.5,"普通文字和图例");
  using(var img=Plot.Render(data,spec,Selected(),PinSnapshot()))img.Save(Path.Combine(dir,"typography.png"),ImageFormat.Png);
  cards[spec].SetReadings(true);ScreenImage(dir,"font-ui");
  var file=Path.Combine(dir,"fonts.json");plan.Cursors=PinSnapshot();Plot.Write(file,plan);
  Apply(Plot.Read(file));Application.DoEvents();spec=Current();plot=cards[spec].Plot;
  check(spec.Fonts.Title.Family=="Arial"&&spec.Fonts.ForPin("A").Italic&&spec.Notes[0].Points==12,"字体模板恢复");
  LineDialog<AnnotationDialog>(()=>plot.OpenPinLabel(clock.Pins[0]),dlg=>dlg.PickFont("Arial",9.5m));
  var note=spec.Notes.Single();
  LineDialog<AnnotationDialog>(()=>plot.OpenTextMenu(note.X,note.Y,0),dlg=>dlg.PickFont("Arial",8.5m));
  check(note.Points==8.5&&note.Family=="Arial"&&spec.Fonts.ForPin("A").Points==9.5,"直接设置标注与文字");
  var copy=spec.ForPreview();copy.Notes[0].Points=20;copy.Fonts.ForPin("A").Points=19;
  check(note.Points==8.5&&spec.Fonts.ForPin("A").Points==9.5,"取消预览隔离");
  foreach(var f in copy.Fonts.Parts())f.Points=28;
  copy.Legend.Points=28;copy.Legend.Inside=false;
  using(var img=Plot.Render(data,copy,Selected(),PinSnapshot()))img.Save(Path.Combine(dir,"large-font.png"),ImageFormat.Png);
  var large=Path.Combine(dir,"large-font.svg");
  Plot.SaveSvg(large,data,copy,Selected(),PinSnapshot());
  var layout=XDocument.Load(large);
  var bounds=layout.Descendants(ns+"g").Single(g=>(string)g.Attribute("id")=="cursor-labels")
   .Elements(ns+"rect").Select(r=>new RectangleF((float)r.Attribute("x"),(float)r.Attribute("y"),
    (float)r.Attribute("width"),(float)r.Attribute("height"))).ToArray();
  check(bounds.Length==2&&!bounds[0].IntersectsWith(bounds[1])&&bounds[0].Left<bounds[1].Left,"大字号标注错开并保留先后顺序");
  File.WriteAllText(Path.Combine(dir,"type.txt"),"PASS");
 }
}
