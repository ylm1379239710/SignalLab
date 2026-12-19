using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class FigureDialog {
 readonly ComboBox part=ChoiceBox(),typeface=ChoiceBox();
 readonly NumericUpDown points=new NumericUpDown{Minimum=6,Maximum=28,Increment=.5m,DecimalPlaces=1};
 readonly CheckBox strong=new CheckBox{Text="加粗",AutoSize=true};
 readonly CheckBox slant=new CheckBox{Text="斜体",AutoSize=true};
 readonly Panel fontSample=new Panel{Width=275,Height=76,BackColor=Color.FromArgb(244,247,251)};
 readonly Label typeHint=new Label{Width=275,Height=68,ForeColor=Color.SlateGray};
 readonly List<string> pinKeys=new List<string>();
 Button uniform;
 bool loadingFont;
 const int FirstPin=10;
 TabPage TypographyPage(){
  var page=new TabPage("字体"){BackColor=Color.White};
  var body=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,
   Padding=new Padding(7,7,1,3),AutoScroll=true};
  page.Controls.Add(body);
  part.DropDownWidth=305;
  part.Items.AddRange(new[]{"整张图","图名与任务阶段","X 轴标题与单位","Y 轴标题与单位","X 轴刻度","Y 轴刻度","图例","所有游标标注","游标读数表","所有图中文字"});
  foreach(var pin in MeasurePin.Resolve(source,pins)){
   pinKeys.Add(pin.Name);part.Items.Add("游标 "+pin.TagText);
  }
  int number=0;
  foreach(var note in Draft.Notes)part.Items.Add("文字 "+(++number)+"  "+note.Text.Split('\r','\n')[0]);
  typeface.Items.AddRange(installed.Value);
  var emphasis=new FlowLayoutPanel{Width=278,Height=38,WrapContents=false};
  emphasis.Controls.AddRange(new Control[]{Caption("字形",77),strong,slant});
  uniform=ActionButton("统一全部字体和字号",false,()=>{
   ChangeFont(f=>{f.Family=typeface.Text;f.Points=(double)points.Value;});
  });
  uniform.Width=190;
  var reset=ActionButton("恢复默认",false,ResetTypeface);
  var buttons=new FlowLayoutPanel{Width=280,Height=45,WrapContents=false,Margin=Padding.Empty};
  uniform.Width=164;buttons.Controls.AddRange(new Control[]{uniform,reset});
  body.Controls.AddRange(new Control[]{Field("应用范围",part),Field("字体",typeface),Field("字号 (pt)",points),
   emphasis,fontSample,typeHint,buttons});
  fontSample.Paint+=(o,e)=>{
   if(typeface.SelectedIndex<0)return;
   var spec=new ChartFont{Family=typeface.Text,Points=(double)points.Value,Bold=strong.Checked,Italic=slant.Checked};
   using(var f=spec.Face(spec.Pixels(e.Graphics.DpiY)))
   using(var ink=new SolidBrush(Plot.AxisInk))
   using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
    e.Graphics.DrawString("速度  12.5",f,ink,fontSample.ClientRectangle,fmt);
  };
  part.SelectedIndexChanged+=(o,e)=>ReadFontChoice();
  typeface.SelectedIndexChanged+=(o,e)=>ChangeFont(f=>f.Family=typeface.Text);
  points.ValueChanged+=(o,e)=>ChangeFont(f=>f.Points=(double)points.Value);
  strong.CheckedChanged+=(o,e)=>ChangeFont(f=>f.Bold=strong.Checked);
  slant.CheckedChanged+=(o,e)=>ChangeFont(f=>f.Italic=slant.Checked);
  part.SelectedIndex=0;
  tabs.SelectedIndexChanged+=(o,e)=>{
   if(tabs.SelectedTab==page)ReadFontChoice();
   else if(tabs.SelectedIndex==2)FillLegend();
   UpdateDraft();
  };
  return page;
 }
 IEnumerable<ChartFont> SelectedFonts(bool edit){
  var f=Draft.Fonts;
  switch(part.SelectedIndex){
   case 0:return new ChartFont[]{Draft.Legend}.Concat(f.Parts()).Concat(Draft.Notes);
   case 1:return new[]{f.Title};
   case 2:return new[]{f.XTitle};
   case 3:return new[]{f.YTitle};
   case 4:return new[]{f.XTicks};
   case 5:return new[]{f.YTicks};
   case 6:return new ChartFont[]{Draft.Legend};
   case 7:return new[]{f.Cursors}.Concat(f.PinFonts.Values);
   case 8:return new[]{f.Readings};
   case 9:return new[]{f.Notes}.Concat(Draft.Notes);
   default:
    int i=part.SelectedIndex-FirstPin;
    if(i>=pinKeys.Count)return new ChartFont[]{Draft.Notes[i-pinKeys.Count]};
    string key=pinKeys[i];
    if(edit&&!f.PinFonts.ContainsKey(key))f.PinFonts[key]=f.Cursors.CloneFont();
    return new[]{f.ForPin(key)};
  }
 }
 void ReadFontChoice(){
  loadingFont=true;
  var f=SelectedFonts(false).First();
  if(!typeface.Items.Contains(f.Family))typeface.Items.Add(f.Family);
  typeface.SelectedItem=f.Family;points.Value=(decimal)f.Points;strong.Checked=f.Bold;slant.Checked=f.Italic;
  uniform.Visible=part.SelectedIndex==0;
  typeHint.Text=part.SelectedIndex==0?"以图例为初值。只修改字体可保留各处字号。点下方按钮可统一整张图的字体和字号。":
   part.SelectedIndex==1?"图名包含阶段名。在“坐标与出图”中可勾选导出图名和阶段。":
   part.SelectedIndex==8?"读数表显示在主图和展示区截图中。单图导出不含读数表。":
   part.SelectedIndex>=FirstPin?"仅修改当前图中的这一项。恢复默认可重新沿用同类文字的字体。":
   "此设置只影响当前图。可在应用范围中选中单条游标或单段文字。";
  loadingFont=false;fontSample.Invalidate();
 }
 void ChangeFont(Action<ChartFont> change){
  if(loadingFont)return;
  foreach(var f in SelectedFonts(true))change(f);
  if(part.SelectedIndex==6&&Draft.Columns.Length==1)single.Checked=true;
  fontSample.Invalidate();Queue();
 }
 void ResetTypeface(){
  int i=part.SelectedIndex;
  var defaults=new ChartFonts();
  if(i==0){
   Draft.Fonts=defaults;Draft.Legend.Use(new LegendStyle());
   foreach(var n in Draft.Notes)n.Use(defaults.Notes);
  }else if(i>=FirstPin){
   if(i-FirstPin<pinKeys.Count)Draft.Fonts.PinFonts.Remove(pinKeys[i-FirstPin]);
   else SelectedFonts(false).First().Use(Draft.Fonts.Notes);
  }else{
   var standard=new ChartFont[]{null,defaults.Title,defaults.XTitle,defaults.YTitle,defaults.XTicks,defaults.YTicks,
    new LegendStyle(),defaults.Cursors,defaults.Readings,defaults.Notes};
   foreach(var f in SelectedFonts(true))f.Use(standard[i]);
   if(i==7)Draft.Fonts.PinFonts.Clear();
  }
  ReadFontChoice();Queue();
 }
}
