using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Linq;

partial class ExportDialog {
 internal void TestSettings(string folder,bool accept){
  resolution.Text="600";format.SelectedIndex=0;
  Preset(false,85,50);
  if(!RefreshImage()||high.Enabled==false||!detail.Text.Contains("2008 × 1181 px"))throw new Exception("毫米换算 "+detail.Text);
  unit.SelectedIndex=1;
  if(across.Value!=2008||high.Value!=1181)throw new Exception("像素换算");
  format.SelectedIndex=1;
  if(!qualityField.Visible)throw new Exception("JPEG 质量选项");
  format.SelectedIndex=3;
  if(unit.Enabled||resolution.Enabled||pixelPreset.Enabled||pixelMode)throw new Exception("矢量图使用物理尺寸");
  format.SelectedIndex=1;unit.SelectedIndex=1;
  format.SelectedIndex=Array.IndexOf(ImageSettings.Formats,"emf");
  if(pixelMode||unit.SelectedIndex!=0||qualityField.Visible)throw new Exception("切换 EMF 自动转换毫米");
  Preset(false,85,50);follow.Checked=true;
  if(!RefreshImage()||!Result.Vector||!detail.Text.Contains("EMF")||unit.Enabled||resolution.Enabled||pixelPreset.Enabled||
   pixelMode||Result.Width!=85||Result.Height!=50)throw new Exception("EMF 矢量图尺寸 "+detail.Text);
  Application.DoEvents();
  using(var img=new Bitmap(Width,Height)){
   DrawToBitmap(img,new Rectangle(0,0,Width,Height));
   img.Save(Path.Combine(folder,"emf-dialog.png"),ImageFormat.Png);
  }
  follow.Checked=false;
  format.SelectedIndex=2;resolution.Text="0";
  if(RefreshImage()||save.Enabled)throw new Exception("分辨率验证");
  resolution.Text="600";
  Preset(true,20000,10000);
  if(RefreshImage()||save.Enabled)throw new Exception("超大图片内存保护");
  format.SelectedIndex=0;Preset(false,180,0);
  if(!RefreshImage()||high.Enabled)throw new Exception("自动高度 "+detail.Text);
  follow.Checked=true;
  Preset(false,85,50);
  if(!RefreshImage()||!Result.ScaleWithWidth)throw new Exception("等比缩放");
  follow.Checked=false;
  Preset(false,152.4,88.9);
  if(!RefreshImage())throw new Exception(detail.Text);
  Application.DoEvents();
  using(var img=new Bitmap(Width,Height)){
   DrawToBitmap(img,new Rectangle(0,0,Width,Height));
   img.Save(Path.Combine(folder,"export-dialog.png"),ImageFormat.Png);
  }
  if(accept)save.PerformClick();else Close();
 }
}
partial class MainForm {
 internal void TestImageOutput(string dir){
  Action<bool,string> check=(ok,msg)=>{if(!ok)throw new Exception("导出测试失败 "+msg);};
  Demo();Application.DoEvents();
  var chart=Current();var card=cards[chart];
  Size=MinimumSize;Application.DoEvents();
  check(addTextTool.Placement==ToolStripItemPlacement.Main&&gridTool.Placement==ToolStripItemPlacement.Main&&
   exportTool.Placement==ToolStripItemPlacement.Main,"小窗口工具栏");
  EnterAnnotation(()=>addTextTool.PerformClick(),"试验阶段");
  check(chart.Notes.Count==1&&Math.Abs(chart.Notes[0].X-30)<.2,"工具栏添加文本");
  chart.Legend.Rename("速度","实测速度");chart.Legend.Points=10;
  card.Plot.MoveLegendForTest(.6,.38);Application.DoEvents();
  check(card.legendHome.Visible,"图例复位入口");
  card.legendHome.PerformClick();Application.DoEvents();
  check(!card.legendHome.Visible&&!chart.Legend.Inside&&chart.Legend.Caption("速度")=="实测速度"&&
   chart.Legend.Points==10&&chart.Hidden.Count==0,"只复位位置");
  foreach(int density in AxisTicks.Densities){
   gridTool.ShowDropDown();Application.DoEvents();
   gridTool.DropDownItems[Array.IndexOf(AxisTicks.Densities,density)+2].PerformClick();gridTool.HideDropDown();
   check(chart.ShowGrid&&chart.GridDivisions==density,"网格菜单 "+density);
  }
  gridTool.ShowDropDown();gridTool.DropDownItems[0].PerformClick();gridTool.HideDropDown();
  check(!chart.ShowGrid,"关闭网格");
  Size=new Size(1330,870);
  Apply(Plot.Read(Path.Combine(Root,"游标标注示例.json")));Application.DoEvents();
  chart=Current();var pins=PinSnapshot();var span=ViewRange();
  ScreenImage(dir,"new-toolbar");
  LineDialog<ExportDialog>(()=>exportTool.PerformButtonClick(),dlg=>dlg.TestSettings(dir,false));
  check(plan.Output.Dpi==300,"取消不影响上次设置");
  bool saved=false;
  LineDialog<ExportDialog>(()=>saved=ChooseImage(plan,data,chart,span,pins,false),dlg=>dlg.TestSettings(dir,true));
  check(saved&&plan.Output.Dpi==600&&plan.Output.Height==88.9,"应用自定义尺寸");
  string templ=Path.Combine(dir,"export-template.json");Plot.Write(templ,plan);
  var settings=Plot.Read(templ).Output;
  check(settings.Dpi==600&&settings.Width==152.4&&settings.Height==88.9,"模板保存导出设置");
  var log=new System.Collections.Generic.List<string>();
  Action<ImageSettings,int,int,ImageFormat> raster=(opt,w,h,format)=>{
   string file=Path.Combine(dir,"output-"+opt.Dpi+"."+opt.Format);
   Plot.SaveFigure(file,data,chart,span,pins,opt);
   using(var image=Image.FromFile(file)){
    string info=opt.Format+"  "+image.Width+" × "+image.Height+"  "+image.HorizontalResolution+" × "+image.VerticalResolution+" DPI";
    log.Add(info);
    check(image.Width==w&&image.Height==h&&image.RawFormat.Guid==format.Guid,info);
    check(Math.Abs(image.HorizontalResolution-opt.Dpi)<.05&&Math.Abs(image.VerticalResolution-opt.Dpi)<.05,"DPI "+info);
   }
  };
  raster(settings,3600,2100,ImageFormat.Png);
  raster(new ImageSettings{Format="jpg",Pixels=true,Width=1920,Height=1080,Dpi=150},1920,1080,ImageFormat.Jpeg);
  raster(new ImageSettings{Format="tif",Width=85,Height=50,Dpi=300},1004,591,ImageFormat.Tiff);
  raster(new ImageSettings{Width=85,Height=50,ScaleWithWidth=true},1004,591,ImageFormat.Png);
  var vector=new ImageSettings{Format="svg",Width=85,Height=50};
  string svg=Path.Combine(dir,"output.svg");
  Plot.SaveFigure(svg,data,chart,span,pins,vector);
  var doc=XDocument.Load(svg);var ns=doc.Root.Name.Namespace;
  check((string)doc.Root.Attribute("width")=="85mm"&&(string)doc.Root.Attribute("height")=="50mm"&&
   !doc.Descendants(ns+"image").Any()&&doc.Descendants(ns+"text").Any(t=>t.Value=="实测速度"),"SVG 矢量尺寸");
  string folder=Path.Combine(dir,"export-batch");
  check(Plot.Export(folder,data,new[]{chart},data.Phases,pins,vector)==3&&Directory.GetFiles(folder,"*.svg").Length==3,"批量输出格式");
  log.Add("SVG 85 mm × 50 mm");
  plan.Output=new ImageSettings{Format="emf",Width=85,Height=50,ScaleWithWidth=true};
  Plot.Write(templ,plan);
  var emf=Plot.Read(templ).Output;
  check(emf.Format=="emf"&&emf.Vector&&emf.ScaleWithWidth,"模板恢复 EMF");
  string sample=Path.Combine(dir,"output.emf");
  Plot.SaveFigure(sample,data,chart,span,pins,emf);
  log.Add(VerifyEmf(sample,85,50));
  using(var image=new Metafile(sample))
  using(var bitmap=new Bitmap(1700,1000))
  using(var graphics=Graphics.FromImage(bitmap)){
   graphics.DrawImage(image,new Rectangle(0,0,bitmap.Width,bitmap.Height));
   bitmap.Save(Path.Combine(dir,"emf-playback.png"),ImageFormat.Png);
  }
  emf.Width=180;emf.Height=0;emf.ScaleWithWidth=false;
  check(Plot.Export(folder,data,new[]{chart},data.Phases,pins,emf)==3,"分阶段 EMF 导出");
  var exports=Directory.GetFiles(folder,"*.emf");
  check(exports.Length==3,"批量 EMF 文件数量");
  foreach(var f in exports)log.Add(VerifyEmf(f,180,0));
  log.Add("PASS");
  File.WriteAllLines(Path.Combine(dir,"image-output.txt"),log);
 }
 // Inspect the Windows EMF frame (0.01 mm) and require vector geometry and text, without bitmap transfers.
 static string VerifyEmf(string file,double width,double height){
  using(var image=new Metafile(file)){
   if(image.GetMetafileHeader().Type!=MetafileType.Emf)throw new Exception("EMF 文件格式错误");
  }
  var bytes=File.ReadAllBytes(file);
  Func<int,int> read=i=>BitConverter.ToInt32(bytes,i);
  double w=(read(32)-read(24))/100.0,h=(read(36)-read(28))/100.0;
  if(w!=width||h<=0||height>0&&h!=height)throw new Exception("EMF 尺寸错误 "+w+" × "+h);
  double refX=w*read(72)/read(80),refY=h*read(76)/read(84);
  if(Math.Round(refX)+1!=Math.Round(w*96/25.4)||Math.Round(refY)+1!=Math.Round(h*96/25.4)||
     Math.Abs(read(16)-refX)>2||Math.Abs(read(20)-refY)>2)throw new Exception("EMF 参考设备或绘图范围错误");
  int shapes=0,text=0;
  for(int i=0;i<bytes.Length;){
   int kind=read(i),len=read(i+4);
   if(len<8||len>bytes.Length-i)throw new Exception("EMF 记录错误");
   if(kind>=76&&kind<=81||kind==114||kind==116)throw new Exception("EMF 含有位图记录 "+kind);
   if(kind>=2&&kind<=8||kind>=85&&kind<=91||kind==54)shapes++;
   if(kind==84)text++;
   i+=len;
  }
  if(shapes<5||text<3)throw new Exception("EMF 缺少图形或文字 "+shapes+" / "+text);
  return "EMF "+w+" mm × "+h+" mm  geometry "+shapes+"  text "+text+"  bitmap 0";
 }
}
