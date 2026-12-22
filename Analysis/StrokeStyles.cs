using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Store widths in points. The shared layout uses 300 units per inch.
public class StrokeStyle {
 public int? Ink;
 public int Pattern=1;
 public double WidthPt=.6;
 internal Color Color{get{return Color.FromArgb(255,Color.FromArgb(Ink??Plot.AxisInk.ToArgb()));}}
 internal StrokeStyle Copy(){
  return new StrokeStyle{Ink=Ink,Pattern=Pattern>=0&&Pattern<Plot.Dashes.Length?Pattern:1,
   WidthPt=Data.Ok(WidthPt)?Math.Max(.2,Math.Min(6,WidthPt)):.6};
 }
 internal float Pixels(float dpi){return Math.Max(.6f,(float)WidthPt*dpi/72);}
 internal static StrokeStyle DefaultGrid(){return new StrokeStyle{Ink=Plot.Guide.ToArgb(),WidthPt=.36,Pattern=0};}
}

// Keep independent copies so a later edit to one view or cursor remains local.
public class SharedStyles {
 public StrokeStyle Grid,Cursor;
 public bool ShowGrid,HideTime,HideName;
 public int Divisions=1;
 public ChartFont Font;
 internal void SyncGrid(PanelSpec source,IEnumerable<PanelSpec> charts){
  Grid=source.GridStroke.Copy();Divisions=source.GridDivisions;ShowGrid=source.ShowGrid;
  foreach(var view in charts)ApplyGrid(view);
 }
 internal void SyncCursorLines(StrokeStyle line,IEnumerable<MeasurePin> pins){
  Cursor=line.Copy();
  foreach(var pin in pins)pin.Style=Cursor.Copy();
 }
 internal void SyncPins(MeasurePin source,ChartFont font,IEnumerable<MeasurePin> pins,IEnumerable<PanelSpec> charts){
  Cursor=source.Style.Copy();Cursor.Ink=source.Color.ToArgb();
  HideName=source.HideName;HideTime=source.HideTime;
  Font=(font??new ChartFonts().Cursors).CloneFont();
  foreach(var pin in pins)Apply(pin);
  foreach(var view in charts){
   view.Fonts.Cursors=Font.CloneFont();view.Fonts.PinFonts.Clear();
  }
 }
 internal void Apply(PanelSpec chart){
  ApplyGrid(chart);
  if(Font!=null)chart.Fonts.Cursors=Font.CloneFont();
 }
 void ApplyGrid(PanelSpec chart){
  if(Grid!=null){
   chart.ShowGrid=ShowGrid;chart.GridStroke=Grid.Copy();
   chart.GridDivisions=AxisTicks.Densities.Contains(Divisions)?Divisions:1;
  }
 }
 internal void Apply(MeasurePin pin){
  if(Cursor==null)return;
  pin.Style=Cursor.Copy();pin.HideTime=HideTime;pin.HideName=HideName;
 }
}

public partial class PanelSpec {
 public StrokeStyle GridStroke=StrokeStyle.DefaultGrid();
 public Dictionary<string,StrokeStyle> CurveStrokes=new Dictionary<string,StrokeStyle>();
 internal void NormalizeLines(){
  GridStroke=GridStroke==null?StrokeStyle.DefaultGrid():GridStroke.Copy();
  if(!GridStroke.Ink.HasValue)GridStroke.Ink=Plot.Guide.ToArgb();
  if(CurveStrokes==null)CurveStrokes=new Dictionary<string,StrokeStyle>();
  foreach(var key in CurveStrokes.Keys.ToArray()){
   var s=CurveStrokes[key];
   if(s==null){CurveStrokes.Remove(key);continue;}
   if(!s.Ink.HasValue)s.Ink=Plot.Hue(this,key).ToArgb();
   CurveStrokes[key]=s.Copy();
  }
 }
 internal void CopyLines(PanelSpec source){
  Colors=new Dictionary<string,int>(source.Colors);
  GridStroke=source.GridStroke.Copy();
  CurveStrokes=source.CurveStrokes.ToDictionary(pair=>pair.Key,pair=>pair.Value.Copy());
 }
 internal StrokeStyle Curve(string key){
  StrokeStyle style;
  if(CurveStrokes.TryGetValue(key,out style))return style;
  // Older templates only stored explicit colors. Preserve their palette and line cycle.
  return new StrokeStyle{Ink=Plot.Hue(this,key).ToArgb(),WidthPt=1.056,
   Pattern=Math.Max(0,Array.IndexOf(Columns,key))%Plot.Dashes.Length};
 }
}

// One editor for cursor lines, grid lines and individual curves.
partial class StrokeEditor:UserControl {
 readonly ComboBox pattern=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
 readonly NumericUpDown weight=new NumericUpDown{Minimum=.2m,Maximum=6,DecimalPlaces=2,Increment=.1m};
 readonly Button color=new Button{Text="选色…",FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
 readonly Panel sample=new Panel{BackColor=Color.FromArgb(246,248,251)};
 bool loading,dots;
 public event Action Changed;
 public StrokeEditor(){
  AutoScaleMode=AutoScaleMode.None;
  pattern.Items.AddRange(new[]{"实线","虚线","点划线","点线","双点划线"});
  pattern.SelectedIndex=0;
  var fields=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=3,Margin=Padding.Empty};
  foreach(float pct in new[]{36f,31f,33f})fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,pct));
  foreach(float pct in new[]{24f,39f,37f})fields.RowStyles.Add(new RowStyle(SizeType.Percent,pct));
  var inputs=new Control[]{pattern,weight,color};
  var titles=new[]{"线型","粗细 (pt)","颜色"};
  for(int i=0;i<inputs.Length;i++){
   fields.Controls.Add(new Label{Text=titles[i],AutoSize=true,Anchor=AnchorStyles.Left},i,0);
   var ctl=inputs[i];ctl.Dock=DockStyle.Fill;fields.Controls.Add(ctl,i,1);
  }
  sample.Dock=DockStyle.Fill;fields.Controls.Add(sample,0,2);fields.SetColumnSpan(sample,3);
  Controls.Add(fields);
  sample.Paint+=(o,e)=>{
   var line=Value;
   float w=line.Pixels(e.Graphics.DpiX);
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   if(dots){
    using(var brush=new SolidBrush(line.Color))
     for(int x=14;x<sample.Width-7;x+=22)e.Graphics.FillEllipse(brush,x-w,sample.Height/2-w,2*w,2*w);
   }else using(var p=Plot.SeriesPen(line.Color,w,line.Pattern))
    e.Graphics.DrawLine(p,12,sample.Height/2,sample.Width-12,sample.Height/2);
  };
  color.FlatAppearance.BorderColor=Color.LightSteelBlue;
  color.Click+=(o,e)=>{
   using(var picker=new ColorDialog{FullOpen=true,Color=color.BackColor})
    if(picker.ShowDialog(FindForm())==DialogResult.OK)SetColor(picker.Color);
  };
  weight.ValueChanged+=(o,e)=>Notify();
  pattern.SelectedIndexChanged+=(o,e)=>Notify();
 }
 void SetColor(Color c){
  color.BackColor=c;color.ForeColor=c.GetBrightness()>.57?Color.Black:Color.White;
  Notify();
 }
 void Notify(){
  sample.Invalidate();
  if(!loading&&Changed!=null)Changed();
 }
 public void Display(StrokeStyle style,bool asDots=false){
  loading=true;dots=asDots;
  pattern.Enabled=!asDots;
  pattern.SelectedIndex=style.Pattern;weight.Value=(decimal)style.WidthPt;
  SetColor(style.Color);loading=false;
 }
 public StrokeStyle Value{get{
  return new StrokeStyle{Ink=color.BackColor.ToArgb(),Pattern=pattern.SelectedIndex,WidthPt=(double)weight.Value};
 }}
 public static bool EditCurve(IWin32Window parent,PanelSpec chart,string key,bool dots){
  using(var form=new SignalLabForm{Text="曲线样式",BackColor=Color.White,Font=new Font("Microsoft YaHei UI",10),
    FixedSize=true,StartPosition=FormStartPosition.CenterParent,
    ClientSize=new Size(419,278),MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,AutoScaleMode=AutoScaleMode.Dpi}){
   var title=new Label{Text=key,AutoEllipsis=true,UseMnemonic=false,Location=new Point(18,14),Size=new Size(380,26)};
   var caption=new Label{Text="图例名称",Location=new Point(18,55),Size=new Size(74,28)};
   var alias=new TextBox{Location=new Point(95,52),Width=194,MaxLength=120,Text=chart.Legend.Caption(key)};
   var legend=chart.Legend.Copy();
   var font=new Button{Text="图例字体…",Location=new Point(298,49),Size=new Size(101,32),FlatStyle=FlatStyle.Flat};
   font.Click+=(o,e)=>{
    using(var current=new Font(legend.Family,(float)legend.Points,(legend.Bold?FontStyle.Bold:FontStyle.Regular)|(legend.Italic?FontStyle.Italic:FontStyle.Regular)))
    using(var picker=new FontDialog{Font=current,ShowEffects=false,AllowVerticalFonts=false,MinSize=6,MaxSize=28,FontMustExist=true}){
     if(picker.ShowDialog(form)!=DialogResult.OK)return;
     if(picker.Font.Name!=current.Name){legend.Family=picker.Font.Name;legend.ChineseFamily=null;}
     legend.Points=picker.Font.SizeInPoints;legend.Bold=picker.Font.Bold;legend.Italic=picker.Font.Italic;
     legend.ShowSingle=true;
    }
   };
   var editor=new StrokeEditor{Location=new Point(16,96),Size=new Size(387,103)};
   editor.Display(chart.Curve(key),dots);
   var ok=new Button{Text="确定",DialogResult=DialogResult.OK,Location=new Point(303,222),Size=new Size(96,35),
    BackColor=Color.FromArgb(26,94,164),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
   var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel,Location=new Point(195,222),Size=ok.Size,FlatStyle=FlatStyle.Flat};
   SignalLabStyle.StyleButton(ok,true);SignalLabStyle.StyleButton(cancel);SignalLabStyle.StyleButton(font);
   form.AcceptButton=ok;form.CancelButton=cancel;form.Controls.AddRange(new Control[]{title,caption,alias,font,editor,ok,cancel});
   if(form.ShowDialog(parent)!=DialogResult.OK)return false;
   legend.Rename(key,alias.Text);chart.Legend=legend;
   chart.CurveStrokes[key]=editor.Value;return true;
  }
 }
}
