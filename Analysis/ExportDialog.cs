using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

partial class ExportDialog:SignalLabForm {
 readonly Data data;
 readonly PanelSpec chart;
 readonly Span span;
 readonly IEnumerable<CursorStamp> pins;
 readonly ComboBox format=Options("PNG  无损图片","JPEG  压缩图片","TIFF  无损图片","SVG  矢量图","EMF  增强型图元文件");
 readonly ComboBox theme=Options("A · 经典期刊","黑白印刷","跟随图表");
 readonly ComboBox resolution=Options("96","150","300","600","1200","2400");
 readonly ComboBox unit=Options("毫米 (mm)","像素 (px)");
 readonly NumericUpDown across=LengthBox(),high=LengthBox();
 readonly NumericUpDown quality=new NumericUpDown{Minimum=1,Maximum=100,Value=95};
 readonly CheckBox withPng=new CheckBox{AutoSize=true,Text="同时保存 PNG（可调 DPI）",Margin=new Padding(91,0,0,8)};
 readonly CheckBox automatic=new CheckBox{AutoSize=true,Text="自动高度，按图表内容排版",Margin=new Padding(91,0,0,10)};
 readonly CheckBox follow=new CheckBox{AutoSize=true,Text="文字和线宽随图宽缩放",Margin=new Padding(91,0,0,10)};
 readonly Button pixelPreset;
 readonly PictureBox preview=new PictureBox{BackColor=Color.White,Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom};
 readonly Label detail=new Label{Dock=DockStyle.Bottom,Height=65,TextAlign=ContentAlignment.MiddleLeft};
 readonly Timer refresh=new Timer{Interval=260};
 readonly Control qualityField;
 readonly Button save;
 bool updating,pixelMode;
 internal ImageSettings Result;
 static ComboBox Options(params string[] items){
  var combo=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
  combo.Items.AddRange(items);combo.SelectedIndex=0;return combo;
 }
 static NumericUpDown LengthBox(){
  return new NumericUpDown{Minimum=1,Maximum=100000,DecimalPlaces=2};
 }
 static Control Field(string text,Control control){
  var row=new FlowLayoutPanel{Height=40,Width=313,Margin=Padding.Empty,WrapContents=false};
  row.Controls.Add(new Label{Text=text,Width=80,Height=28,TextAlign=ContentAlignment.MiddleLeft});
  control.Width=207;row.Controls.Add(control);return row;
 }
 static Button ButtonFor(string text,int width,Action act,bool primary=false){
  var b=SignalLabStyle.Button(text,act,primary);b.Width=width;return b;
 }
 public ExportDialog(Data d,PanelSpec p,Span s,IEnumerable<CursorStamp> cursors,ImageSettings initial,bool many){
  data=d;chart=p;span=s;pins=cursors;
  Text=many?"导出全部图表与阶段":"导出图片    /    "+p.Title;
  StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.Dpi;
  Font=new Font("Microsoft YaHei UI",10);BackColor=Color.White;ForeColor=SignalLabStyle.Ink;
  ClientSize=new Size(Math.Min(1040,Screen.PrimaryScreen.WorkingArea.Width-60),613);
  MinimumSize=new Size(835,560);Padding=new Padding(17);
  var inputs=new FlowLayoutPanel{Dock=DockStyle.Left,Width=322,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
  resolution.DropDownStyle=ComboBoxStyle.DropDown;
  var heading=new Label{Text="图片设置",Font=new Font(Font.FontFamily,13,FontStyle.Bold),Width=288,Height=37};
  var presets=new FlowLayoutPanel{Width=311,Height=42,WrapContents=false,Margin=Padding.Empty};
  pixelPreset=ButtonFor("1920 × 1080",120,()=>Preset(true,1920,1080));
  presets.Controls.AddRange(new Control[]{ButtonFor("85 mm",78,()=>Preset(false,85,0)),
   ButtonFor("180 mm",86,()=>Preset(false,180,0)),pixelPreset});
  qualityField=Field("JPEG 质量",quality);
  inputs.Controls.AddRange(new Control[]{heading,Field("图片格式",format),Field("出图风格",theme),Field("分辨率 DPI",resolution),withPng,
   Field("尺寸单位",unit),Field("宽度",across),Field("高度",high),automatic,follow,
   new Label{Text="常用尺寸",Width=195,Height=22},presets,qualityField});
  var main=new Panel{Dock=DockStyle.Fill,Padding=new Padding(12),BackColor=SignalLabStyle.Tint};
  var title=new Label{Dock=DockStyle.Top,Height=35,Text=many?"预览示例图    ·    相同设置用于所有图表与阶段":"出图预览"};
  main.Controls.Add(preview);main.Controls.Add(title);
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=44,FlowDirection=FlowDirection.RightToLeft};
  save=ButtonFor(many?"选择输出目录…":"另存为…",145,()=>{if(RefreshImage())DialogResult=DialogResult.OK;},true);
  var cancel=ButtonFor("取消",90,Close);CancelButton=cancel;AcceptButton=save;
  buttons.Controls.AddRange(new Control[]{save,cancel});
  Controls.Add(main);Controls.Add(inputs);Controls.Add(detail);Controls.Add(buttons);
  initial=initial??new ImageSettings();
  format.SelectedIndex=Math.Max(0,Array.IndexOf(ImageSettings.Formats,initial.Format));
  resolution.Text=Math.Max(72,Math.Min(2400,initial.Dpi)).ToString();
  quality.Value=Math.Max(1,Math.Min(100,initial.Quality));
  theme.SelectedIndex=Math.Max(0,Math.Min(2,initial.Theme));
  theme.SelectedIndexChanged+=(o,e)=>Queue();
  withPng.Checked=initial.WithPng;
  withPng.CheckedChanged+=(o,e)=>ChangeFormat();
  follow.Checked=initial.ScaleWithWidth;
  follow.CheckedChanged+=(o,e)=>Queue();
  Preset(initial.Pixels,initial.Width,initial.Height);
  format.SelectedIndexChanged+=(o,e)=>{if(!updating)ChangeFormat();};
  unit.SelectedIndexChanged+=(o,e)=>{if(!updating)ChangeUnit();};
  automatic.CheckedChanged+=(o,e)=>{high.Enabled=!automatic.Checked;Queue();};
  across.ValueChanged+=(o,e)=>Queue();high.ValueChanged+=(o,e)=>Queue();
  resolution.TextChanged+=(o,e)=>Queue();quality.ValueChanged+=(o,e)=>Queue();
  refresh.Tick+=(o,e)=>RefreshImage();Shown+=(o,e)=>RefreshImage();
 }
 protected override void Dispose(bool disposing){
  if(disposing){refresh.Dispose();if(preview.Image!=null){preview.Image.Dispose();preview.Image=null;}}
  base.Dispose(disposing);
 }
 int Dpi{
  get{int n;return int.TryParse(resolution.Text,out n)&&n>=72&&n<=2400?n:0;}
 }
 void SetSize(bool pixels,double width,double height){
  pixelMode=pixels;unit.SelectedIndex=pixels?1:0;
  int digits=pixels?0:2;across.DecimalPlaces=high.DecimalPlaces=digits;
  across.Value=(decimal)Math.Max(1,Math.Min(100000,Math.Round(Data.Ok(width)?width:152.4,digits)));
  high.Value=(decimal)Math.Max(1,Math.Min(100000,Math.Round(Data.Ok(height)?height:0,digits)));
 }
 string SelectedFormat{get{return ImageSettings.Formats[format.SelectedIndex];}}
 void Preset(bool pixels,double width,double height){
  updating=true;
  if(ImageSettings.IsVector(SelectedFormat)&&pixels){
   double mm=25.4/(Dpi==0?300:Dpi);width*=mm;height*=mm;pixels=false;
  }
  SetSize(pixels,width,height);automatic.Checked=height<=0;high.Enabled=!automatic.Checked;
  updating=false;ChangeFormat();
 }
 void ChangeFormat(){
  bool vector=ImageSettings.IsVector(SelectedFormat);
  if(vector&&pixelMode)unit.SelectedIndex=0;
  withPng.Visible=SelectedFormat=="emf";
  resolution.Enabled=!vector||SelectedFormat=="emf"&&withPng.Checked;
  unit.Enabled=pixelPreset.Enabled=!vector;qualityField.Visible=SelectedFormat=="jpg";
  Queue();
 }
 void ChangeUnit(){
  bool pixels=unit.SelectedIndex==1;
  if(pixels==pixelMode)return;
  updating=true;
  double ratio=(Dpi==0?300:Dpi)/25.4;
  if(!pixels)ratio=1/ratio;
  SetSize(pixels,(double)across.Value*ratio,(double)high.Value*ratio);
  updating=false;Queue();
 }
 void Queue(){
  if(updating)return;
  refresh.Stop();refresh.Start();
 }
 bool RefreshImage(){
  refresh.Stop();updating=true;
  try{
   var opt=new ImageSettings{Format=SelectedFormat,Theme=theme.SelectedIndex,WithPng=SelectedFormat=="emf"&&withPng.Checked,Dpi=Dpi,Quality=(int)quality.Value,
    Width=(double)across.Value,Height=automatic.Checked?0:(double)high.Value,Pixels=pixelMode,ScaleWithWidth=follow.Checked};
   if(opt.Vector&&!opt.WithPng&&opt.Dpi==0)opt.Dpi=300;
   opt.Validate();
   detail.ForeColor=Color.FromArgb(34,75,106);
   if(data!=null&&chart!=null&&span!=null){
    OutputSize output;
    var next=Plot.OutputPreview(data,chart,span,pins,opt,out output);
    var old=preview.Image;preview.Image=next;if(old!=null)old.Dispose();
    if(automatic.Checked)high.Value=(decimal)Math.Max(1,Math.Min(100000,pixelMode?output.HeightPx:Math.Round(output.HeightMm,2)));
    string mm=output.WidthMm.ToString("0.##")+" × "+output.HeightMm.ToString("0.##")+" mm";
    detail.Text=opt.Vector?mm+"    ·    "+opt.Format.ToUpperInvariant()+" 矢量图，按毫米设置尺寸，无需设置 DPI。":
     output.WidthPx+" × "+output.HeightPx+" px    ·    "+mm+"    ·    "+opt.Dpi+" DPI";
    if(opt.Format=="emf")detail.Text=mm+"    ·    标准 EMF 矢量图。Word 请用“插入 → 图片”。用画图编辑建议选 PNG。";
    if(opt.WithPng)detail.Text=mm+"    ·    EMF + PNG（"+output.WidthPx+" × "+output.HeightPx+" px，"+opt.Dpi+" DPI）。同名 PNG 将自动编号。";
    if(output.Reduced)detail.Text+="    小尺寸排版将等比缩小文字和线宽。";
   }else detail.Text="当前模板没有可预览的图表。导出时按每个文件的数据排版。";
   Result=opt;save.Enabled=true;return true;
  }catch(Exception ex){
   detail.Text=ex.Message;detail.ForeColor=Color.Firebrick;save.Enabled=false;Result=null;return false;
  }finally{updating=false;}
 }
}
