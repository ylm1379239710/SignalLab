using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class MainForm {
 void RefreshStyles(){
  foreach(var card in cards.Values)if(card.Plot!=null)card.Plot.RefreshLayer();
 }
 void ApplyGridEverywhere(PanelSpec chart){
  plan.StyleDefaults().SyncGrid(chart,plan.Charts);
  RefreshStyles();
  status.Text="已统一所有视图的网格，新视图也将使用此设置。";
 }
 void EditFigure(PanelSpec chart,bool gridPage=false){
  Need();StopPlay();
  if(chart.Columns.Length==0)throw new Exception("请先添加曲线。");
  using(var dialog=new FigureDialog(data,chart,ViewRange(),PinSnapshot())){
   if(gridPage)dialog.OpenGrid();
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   chart.StyleFrom(dialog.Draft);cards[chart].UpdateTitleFont();cards[chart].SyncChartTools();
   if(dialog.MatchLines.Checked){
    plan.StyleDefaults().SyncCursorLines(chart.GridStroke,clock.Pins);
    clock.NotifyPins();
   }
   if(dialog.AllGrids.Checked){ApplyGridEverywhere(chart);return;}
   cards[chart].Plot.RefreshLayer();
   status.Text="已更新当前图表。双击 Y 轴可修改名称、单位和出图样式。";
  }
 }
}

partial class FigureDialog:SignalLabForm {
 readonly Data source;
 readonly IEnumerable<CursorStamp> pins;
 readonly CheckBox showPins=new CheckBox{Text="导出固定游标和标注",AutoSize=true};
 readonly CheckBox onlyCaption=new CheckBox{Text="仅导出自写标注（隐藏编号和时间）",AutoSize=true,Margin=new Padding(21,2,0,3)};
 readonly CheckBox showNotes=new CheckBox{Text="导出文字和数据标点",AutoSize=true};
 readonly Span span;
 public readonly PanelSpec Draft;
 readonly TextBox name=new TextBox();
 readonly ComboBox unit=new ComboBox{DropDownHeight=220};
 readonly ComboBox original=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,DropDownHeight=220};
 readonly CheckBox convert=new CheckBox{Text="按原始单位换算数值",AutoSize=true};
 readonly CheckBox title=new CheckBox{Text="导出时显示图名和阶段",AutoSize=true};
 readonly CheckBox grid=new CheckBox{Text="显示网格线（含导出）",AutoSize=true};
 readonly PictureBox preview=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White};
 readonly Label message=new Label{Dock=DockStyle.Bottom,Height=64,TextAlign=ContentAlignment.MiddleLeft};
 readonly Timer timer=new Timer{Interval=210};
 readonly Button apply;
 bool updating;
 static Label Caption(string text,int width){
  return new Label{Text=text,Width=width,Height=28,TextAlign=ContentAlignment.MiddleLeft};
 }
 static Control Field(string label,Control c){
  var host=new FlowLayoutPanel{Width=286,Height=40,WrapContents=false,Margin=Padding.Empty};
  c.Width=182;host.Controls.Add(Caption(label,80));host.Controls.Add(c);return host;
 }
 static Button ActionButton(string text,bool primary,Action action){
  var b=SignalLabStyle.Button(text,action,primary);b.Width=97;return b;
 }
 public FigureDialog(Data data,PanelSpec chart,Span range,IEnumerable<CursorStamp> stamps=null){
  pins=stamps;
  source=data;span=range;Draft=chart.ForPreview();
  Text="坐标轴与出图样式    /    "+chart.Title;
  Font=new Font("Microsoft YaHei UI",10);AutoScaleMode=AutoScaleMode.Dpi;
  BackColor=Color.White;ForeColor=SignalLabStyle.Ink;StartPosition=FormStartPosition.CenterParent;
  ClientSize=new Size(Math.Min(Screen.PrimaryScreen.WorkingArea.Width-60,1040),600);MinimumSize=new Size(835,570);
  Padding=new Padding(16);
  var options=new FlowLayoutPanel{Dock=DockStyle.Fill,Width=310,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false};
  var head=Caption("Y 轴",270);head.Font=new Font(Font.FontFamily,13,FontStyle.Bold);head.Height=38;
  var hint=Caption("名称留空时自动生成。单位可输入或选择。",285);hint.Font=new Font(Font.FontFamily,9);hint.ForeColor=Color.SlateGray;
  var style=Caption("图表样式",270);style.Font=head.Font;style.Height=45;
  options.Controls.AddRange(new Control[]{head,Field("轴名称",name),Field("显示单位",unit),hint,convert,Field("原始单位",original),style,grid,title,showPins,onlyCaption,showNotes});
  var panel=new Panel{Dock=DockStyle.Fill,BackColor=SignalLabStyle.Tint,Padding=new Padding(12)};
  var label=Caption("样式预览    ·    在顶部“导出”中设置图片格式、DPI 和尺寸",510);label.Dock=DockStyle.Top;label.Height=34;
  panel.Controls.Add(preview);panel.Controls.Add(label);
  var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,FlowDirection=FlowDirection.RightToLeft,Height=44};
  apply=ActionButton("应用",true,()=>{if(UpdateDraft())DialogResult=DialogResult.OK;});
  var cancel=ActionButton("取消",false,Close);CancelButton=cancel;
  footer.Controls.AddRange(new Control[]{apply,ActionButton("刷新预览",false,DrawPreview),cancel});
  Controls.Add(panel);Controls.Add(LineTabs(options));Controls.Add(message);Controls.Add(footer);
  name.Text=chart.YName??"";unit.Text=chart.YUnit??"";
  showPins.Checked=!chart.OmitPins;showNotes.Checked=!chart.OmitNotes;
  onlyCaption.Checked=chart.CaptionOnly;onlyCaption.Enabled=showPins.Checked;
  title.Checked=chart.ExportTitle;grid.Checked=chart.ShowGrid;
  original.Items.AddRange(Units.Names);
  convert.Checked=!string.IsNullOrEmpty(chart.YFromUnit);
  string from=convert.Checked?chart.YFromUnit:unit.Text;
  original.SelectedIndex=Math.Max(0,original.Items.IndexOf(from));
  SetChoices();
  original.SelectedIndexChanged+=(o,e)=>SetChoices();convert.CheckedChanged+=(o,e)=>SetChoices();
  name.TextChanged+=(o,e)=>Queue();unit.TextChanged+=(o,e)=>Queue();
  onlyCaption.CheckedChanged+=(o,e)=>Queue();
  showPins.CheckedChanged+=(o,e)=>{onlyCaption.Enabled=showPins.Checked;Queue();};showNotes.CheckedChanged+=(o,e)=>Queue();
  title.CheckedChanged+=(o,e)=>Queue();grid.CheckedChanged+=(o,e)=>{lineGrid.Checked=grid.Checked;Queue();};
  WirePreviewDrag();
  timer.Tick+=(o,e)=>DrawPreview();Shown+=(o,e)=>DrawPreview();
 }
 readonly TabControl tabs=new TabControl{Dock=DockStyle.Left,Width=312};
 internal void OpenGrid(){tabs.SelectedIndex=1;}
 internal readonly CheckBox MatchLines=new CheckBox{Text="所有游标线沿用网格的颜色、线型和粗细",AutoSize=true};
 internal readonly CheckBox AllGrids=new CheckBox{Text="网格设置应用到所有视图及新视图",AutoSize=true};
 readonly CheckBox lineGrid=new CheckBox{Text="显示网格线（含导出）",AutoSize=true};
 readonly ListBox targets=new ListBox{Width=278,Height=126,DrawMode=DrawMode.OwnerDrawFixed,IntegralHeight=false};
 readonly StrokeEditor lineStyle=new StrokeEditor{Width=279,Height=110};
 string LineKey{get{return targets.SelectedIndex<=0?null:Draft.Columns[targets.SelectedIndex-1];}}
 Control LineTabs(Control options){
  var layout=new TabPage("坐标与出图"){BackColor=Color.White,Padding=new Padding(4)};
  var strokes=new TabPage("网格与曲线"){BackColor=Color.White};
  tabs.TabPages.AddRange(new[]{layout,strokes,LegendPage(),TypographyPage()});layout.Controls.Add(options);
  var list=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,
   Padding=new Padding(6,3,3,3),AutoScroll=true};
  strokes.Controls.Add(list);
  targets.ItemHeight=Font.Height+9;
  targets.Items.Add("网格线");targets.Items.AddRange(Draft.Columns);
  targets.DrawItem+=(o,e)=>{
   if(e.Index<0)return;
   e.DrawBackground();
   string key=e.Index==0?null:Draft.Columns[e.Index-1];
   var style=key==null?Draft.GridStroke:Draft.Curve(key);
   var r=e.Bounds;
   float mid=r.Top+r.Height/2;
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   using(var pen=Plot.SeriesPen(style.Color,Math.Max(1,style.Pixels(e.Graphics.DpiX)),style.Pattern))
    e.Graphics.DrawLine(pen,r.Left+7,mid,r.Left+53,mid);
   string value=key==null?"网格线":key+(Draft.Hidden.Contains(key)?"  (已隐藏)":"");
   TextRenderer.DrawText(e.Graphics,value,Font,new Rectangle(r.Left+60,r.Top,r.Width-62,r.Height),
    e.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
  };
  targets.SelectedIndexChanged+=(o,e)=>LoadStroke();
  targets.SelectedIndex=0;
  MatchLines.CheckedChanged+=(o,e)=>Queue();
  lineGrid.Checked=Draft.ShowGrid;
  lineGrid.CheckedChanged+=(o,e)=>grid.Checked=lineGrid.Checked;
  lineStyle.Changed+=()=>{
   var key=LineKey;
   if(key==null){Draft.GridStroke=lineStyle.Value;grid.Checked=true;}
   else Draft.CurveStrokes[key]=lineStyle.Value;
   targets.Invalidate();Queue();
  };
  var reset=ActionButton("恢复默认",false,()=>{
   var key=LineKey;
   if(key==null)Draft.GridStroke=StrokeStyle.DefaultGrid();
   else{Draft.CurveStrokes.Remove(key);Draft.Colors.Remove(key);}
   LoadStroke();targets.Invalidate();Queue();
  });
  var tip=Caption("选中一行，修改该线条的样式",275);tip.Height=31;
  list.Controls.AddRange(new Control[]{lineGrid,GridSpacing(),AllGrids,MatchLines,tip,targets,lineStyle,reset});
  return tabs;
 }
 void LoadStroke(){
  var key=LineKey;
  lineStyle.Display(key==null?Draft.GridStroke:Draft.Curve(key),key!=null&&Draft.Dots);
 }
 protected override void Dispose(bool disposing){
  if(disposing){timer.Dispose();if(preview.Image!=null){preview.Image.Dispose();preview.Image=null;}}
  base.Dispose(disposing);
 }
 void SetChoices(){
  updating=true;
  string value=unit.Text;original.Enabled=convert.Checked;
  unit.Items.Clear();
  if(convert.Checked){
   unit.DropDownStyle=ComboBoxStyle.DropDownList;
   var choices=Units.Targets(original.Text);unit.Items.AddRange(choices);
   unit.SelectedItem=choices.Contains(value)?value:original.Text;
  }else{
   unit.DropDownStyle=ComboBoxStyle.DropDown;
   unit.Items.AddRange(new[]{""}.Concat(Units.Names).Concat(new[]{"°C","dB","W","kW","kg","L/min"}).ToArray());
   unit.Text=value;
  }
  updating=false;Queue();
 }
 void Queue(){
  if(updating)return;
  timer.Stop();
  if(!UpdateDraft())return;
  if((long)(span.End-span.Start+1)*Draft.Columns.Length<=300000)timer.Start();
  else message.Text+="   数据较多，点击「刷新预览」查看效果。";
 }
 bool UpdateDraft(){
  try{
   Draft.CaptionOnly=onlyCaption.Checked;Draft.OmitPins=!showPins.Checked;Draft.OmitNotes=!showNotes.Checked;
   Draft.YName=name.Text.Trim();Draft.YUnit=unit.Text.Trim();
   Draft.YFromUnit=convert.Checked?original.Text:"";Draft.ExportTitle=title.Checked;Draft.ShowGrid=grid.Checked;
   double factor=Draft.YFactor;
   message.ForeColor=Color.FromArgb(47,77,99);
   message.Text=convert.Checked?"当前图全部 Y 曲线与图内游标按 "+original.Text+" → "+Draft.YUnit+" 显示，数值乘以 "+factor.ToString("G8")+"。左侧、计算及 CSV 仍用原始值。":
    "单位仅用于标注，数值保持不变。同一张图的所有 Y 曲线共用一个单位。";
   if(tabs.SelectedIndex==1)message.Text="同步仅在点击“应用”时生效。此后可以单独修改，已有游标的标注和位置会保留。";
   else if(tabs.SelectedIndex==3)message.Text="预设作用于当前整张图。中文和英文、数字按文字内容自动选用字体。选择“同英文字体”可统一字形。";
   else if(tabs.SelectedIndex==2)message.Text="单击图例名称可切换显隐。主图和预览均可拖动图例，出图仅包含可见曲线。";
   apply.Enabled=true;return true;
  }catch(Exception e){message.Text=e.Message;message.ForeColor=Color.Firebrick;apply.Enabled=false;return false;}
 }
 void DrawPreview(){
  timer.Stop();if(!UpdateDraft())return;
  try{
   var displayed=pins;
   if(MatchLines.Checked&&pins!=null)
    displayed=pins.Select(p=>new CursorStamp{Id=p.Id,Time=p.Time,Caption=p.Caption,HideTime=p.HideTime,HideName=p.HideName,Style=Draft.GridStroke});
   var previous=preview.Image;preview.Image=Plot.PreviewImage(source,Draft,span,displayed,out plotFrame,out legendFrame);if(previous!=null)previous.Dispose();
  }catch(Exception e){message.Text=e.Message;message.ForeColor=Color.Firebrick;apply.Enabled=false;}
 }
}
