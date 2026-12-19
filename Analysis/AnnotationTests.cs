using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Linq;

partial class Scope {
 internal void OpenPinLabel(MeasurePin pin){
  Refresh();var r=tags[pin];
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,r.Left+r.Width/2,r.Top+4,0));
 }
 internal void OpenTextMenu(double x,double y,int item){
  Refresh();int px=(int)Math.Round(PX(x)),py=(int)Math.Round(PY(y));
  var e=new MouseEventArgs(MouseButtons.Right,1,px,py,0);
  OnMouseDown(e);OnMouseUp(e);
  if(noteMenu==null||!noteMenu.Visible)throw new Exception("图中文字菜单未显示");
  var command=noteMenu.Items[item];noteMenu.Close();command.PerformClick();
  Refresh();
 }
 internal void DragText(PlotNote note,int dx,int dy){
  Refresh();var r=noteBounds[note];
  int px=(int)(r.Left+r.Width/2),py=(int)(r.Top+r.Height/2);
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,px,py,0));
  OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,px+dx,py+dy,0));
  OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,px+dx,py+dy,0));
  Refresh();
 }
}
partial class AnnotationDialog {
 internal void EnterText(string text,string file,bool hideTime,bool cancel){
  input.Text=text;
  time.Checked=!hideTime;
  if(input.Multiline){relative.Checked=true;size.Value=10;bold.Checked=true;white.Checked=true;SetColor(Color.FromArgb(42,65,92));}
  if(file!=null)using(var shot=new Bitmap(Width,Height)){
   DrawToBitmap(shot,new Rectangle(0,0,Width,Height));shot.Save(file,ImageFormat.Png);
  }
  if(cancel)Close();else ok.PerformClick();
 }
}
partial class FigureDialog {
 internal void TestSwitches(){
  DrawPreview();int height=preview.Image.Height;
  showPins.Checked=false;DrawPreview();
  if(!Draft.OmitPins||Draft.OmitNotes||preview.Image.Height>=height)throw new Exception("预览游标开关");
  showNotes.Checked=false;DrawPreview();
  if(!Draft.OmitNotes||!apply.Enabled)throw new Exception("预览文字开关");
 }
}
partial class MainForm {
 void EnterAnnotation(Action open,string value,string file=null,bool hideTime=false,bool cancel=false){
  Exception failure=null;bool shown=false;
  using(var timer=new Timer{Interval=160}){
   timer.Tick+=(o,e)=>{
    var dialog=Application.OpenForms.OfType<AnnotationDialog>().FirstOrDefault();
    if(dialog==null)return;
    timer.Stop();shown=true;
    try{dialog.EnterText(value,file,hideTime,cancel);}catch(Exception ex){failure=ex;dialog.Close();}
   };
   timer.Start();open();
  }
  if(failure!=null)throw failure;
  if(!shown)throw new Exception("没有打开标注窗口");
 }
 internal void TestAnnotations(string dir){
  Action<bool,string> check=(ok,msg)=>{if(!ok)throw new Exception("标注测试失败 "+msg);};
  Demo();Application.DoEvents();
  var chart=Current();var plot=cards[chart].Plot;
  var a=clock.AddPin(76);var b=clock.AddPin(214);Application.DoEvents();
  EnterAnnotation(()=>plot.OpenPinLabel(a),"进入巡航",Path.Combine(dir,"pin-dialog.png"));
  FillPinMenu(pinMenu.Items,b);
  EnterAnnotation(()=>pinMenu.Items.Cast<ToolStripItem>().First(i=>i.Text=="游标样式与标注…").PerformClick(),"退出巡航");
  check(a.Caption=="进入巡航"&&b.Caption=="退出巡航","两种标注入口");
  EnterAnnotation(()=>plot.OpenTextMenu(14,7.4,0),"第一次巡航",Path.Combine(dir,"note-dialog.png"));
  var note=chart.Notes.Single();double initialX=note.X,initialY=note.Y;
  plot.DragText(note,9,5);
  check(note.X>initialX&&note.Y<initialY&&note.HeightFraction.HasValue&&note.Bold&&note.White&&note.Points==10,"文字拖动和样式");
  EnterAnnotation(()=>plot.OpenTextMenu(note.X,note.Y,0),"不保存",null,false,true);
  check(note.Text=="第一次巡航"&&plan.Charts[1].Notes.Count==0,"取消编辑和独立标注");
  clock.Track(a.Index);clock.SelectPin(a);ScreenImage(dir,"annotation-ui");
  var pins=PinSnapshot();
  var svg=Path.Combine(dir,"annotated.svg");
  using(var png=Plot.Render(data,chart,Selected(),pins))png.Save(Path.Combine(dir,"annotated.png"),ImageFormat.Png);
  Plot.SaveSvg(svg,data,chart,Selected(),pins);
  var doc=XDocument.Load(svg);var ns=doc.Root.Name.Namespace;
  Func<XDocument,string,XElement> group=(x,name)=>x.Descendants(ns+"g").SingleOrDefault(el=>(string)el.Attribute("id")==name);
  check(group(doc,"xlines").Elements(ns+"polyline").Count(el=>el.Attribute("stroke-dasharray")!=null)==2,"导出两条虚线");
  check(doc.Root.Value.Contains("7.6 s")&&doc.Root.Value.Contains("进入巡航")&&doc.Root.Value.Contains("第一次巡航"),"输出文字");
  var path=Path.Combine(dir,"check-notes.svg");
  Func<Span,XDocument> export=span=>{Plot.SaveSvg(path,data,chart,span,PinSnapshot());return XDocument.Load(path);};
  using(var dialog=new FigureDialog(data,chart,Selected(),pins)){
   dialog.TestSwitches();
   chart.StyleFrom(dialog.Draft);
  }
  var plain=export(Selected());
  check(group(plain,"notes")==null&&group(plain,"xlines")==null,"关闭导出保留标注");
  chart.OmitNotes=chart.OmitPins=false;
  clock.Range(12,27);var zoom=export(ViewRange());
  check(!zoom.Root.Value.Contains("进入巡航")&&zoom.Root.Value.Contains("退出巡航")&&zoom.Root.Value.Contains("第一次巡航"),"时间范围筛选");
  clock.Reset();
  var first=export(data.Phases[1]);
  check(group(first,"xlines").Elements(ns+"polyline").Count()==2,"阶段两端");
  check(group(first,"notes").Value=="第一次巡航","切换阶段保持文字高度");
  var fraction=note.HeightFraction;
  note.HeightFraction=null;
  check(group(export(data.Phases[1]),"notes").Value==""&&group(export(Selected()),"notes").Value=="第一次巡航","保留数值坐标");
  note.HeightFraction=fraction;
  var second=export(data.Phases[2]);
  check(!second.Root.Value.Contains("第一次巡航")&&group(second,"xlines")==null,"排除阶段外标记");
  check(Plot.Export(Path.Combine(dir,"annotation-stages"),data,new[]{chart},data.Phases,pins)==3,"阶段批量出图");
  chart.YUnit="km/h";chart.YFromUnit="m/s";
  check((string)group(export(Selected()),"notes").Element(ns+"text").Attribute("transform")==
   (string)group(doc,"notes").Element(ns+"text").Attribute("transform"),"换算不移动标注");
  clock.MovePin(b,77);
  EnterAnnotation(()=>plot.OpenPinLabel(b),"B < C & D",null,true);
  note.Text="第 1 行\r\nx < y & z";
  var close=export(Selected());
  check(group(close,"notes").Elements(ns+"text").Last().Value=="x < y & z","多行及特殊字符");
  check(group(close,"cursor-labels").Elements(ns+"text").Last().Value.EndsWith("B < C & D"),"隐藏时间和重新标注");
  check(close.Root.Attribute("viewBox").Value!=doc.Root.Attribute("viewBox").Value,"相邻标注分行");
  var file=Path.Combine(dir,"note-template.json");plan.Cursors=PinSnapshot();Plot.Write(file,plan);
  Apply(Plot.Read(file));Application.DoEvents();chart=Current();
  check(chart.Notes.Single().Text==note.Text&&chart.Notes.Single().HeightFraction==fraction&&clock.Pins[1].HideTime&&clock.Pins[0].Caption==a.Caption,"模板恢复");
  Duplicate(chart);
  check(Current().Notes[0]!=chart.Notes[0]&&Current().Notes[0].Text==note.Text,"复制独立标注");
  var copy=Current();copy.X="目标速度";
  var xy=Path.Combine(dir,"annotation-xy.svg");Plot.SaveSvg(xy,data,copy,Selected(),PinSnapshot());
  var scatter=XDocument.Load(xy);
  check(group(scatter,"xlines")==null&&group(scatter,"cursor-labels").Elements(ns+"circle").Count()==12&&!scatter.Root.Value.Contains("第 1 行"),"XY 图显示采样点");
  copy.X=null;cards[copy].Plot.RefreshLayer();Application.DoEvents();
  cards[copy].Plot.OpenTextMenu(note.X,note.Y,1);
  check(copy.Notes.Count==0&&chart.Notes.Count==1&&clock.Pins.Count==2,"独立删除文字");
  Apply(Plot.Read(Path.Combine(Root,"游标标注示例.json")));Application.DoEvents();
  check(clock.Pins.Count==2&&clock.Pins[0].Index==76&&clock.Pins[1].Index==214&&Current().Notes.Count==1,"随附模板");
  using(var image=Plot.Render(data,Current(),Selected(),PinSnapshot()))image.Save(Path.Combine(dir,"example.png"),ImageFormat.Png);
  File.WriteAllText(Path.Combine(dir,"annotations.txt"),"PASS");
 }
}
