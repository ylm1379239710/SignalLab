using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Anchors use the same unconverted coordinates as the original samples.
public class PlotNote:ChartFont {
 public PlotNote(){Points=9;}
 public string Text="",Axis="";
 public double X,Y;
 public double? HeightFraction;
 public int Ink=Color.FromArgb(39,54,72).ToArgb();
 public bool White;
 internal PlotNote Copy(){return (PlotNote)MemberwiseClone();}
 internal double PositionY(double lo,double hi){
  return HeightFraction.HasValue?lo+HeightFraction.Value*(hi-lo):Y;
 }
 internal bool Visible(string axis,double xMin,double xMax,double yMin,double yMax){
  double y=PositionY(yMin,yMax);
  return (Axis??"")== (axis??"")&&X>=xMin&&X<=xMax&&y>=yMin&&y<=yMax;
 }
 internal sealed class Layout {
  public readonly string[] Lines;
  public readonly RectangleF Bounds;
  public readonly float Size,Step;
  public Layout(PlotNote note,RectangleF area,float x,float y,float size,Func<string,float> measure){
   Lines=note.Text.Replace("\r","").Split('\n');
   float width=Lines.Max(measure)+size*.6f,height=(Lines.Length*1.4f+.16f)*size;
   float scale=Math.Min(1,Math.Min(area.Width/width,area.Height/height));
   Size=size*scale;Step=Size*1.4f;width*=scale;height*=scale;
   Bounds=new RectangleF(Math.Max(area.Left,Math.Min(area.Right-width,x-width/2)),
    Math.Max(area.Top,Math.Min(area.Bottom-height,y-height/2)),width,height);
  }
 }
}

partial class AnnotationDialog:SignalLabForm {
 readonly TextBox input=new TextBox();
 readonly CheckBox showName=new CheckBox{Text="游标编号",AutoSize=true};
 readonly CheckBox time=new CheckBox{Text="时间或序号",AutoSize=true};
 readonly StrokeEditor lineEditor;
 readonly CheckBox relative=new CheckBox{Text="保持相对高度，适合缩放和分阶段出图",AutoSize=true,Location=new Point(21,247)};
 internal bool Relative{get{return relative.Checked;}}
 readonly ComboBox family=new ComboBox{Width=167,DropDownStyle=ComboBoxStyle.DropDownList,DropDownHeight=260};
 readonly NumericUpDown size=new NumericUpDown{Minimum=6,Maximum=28,DecimalPlaces=1,Increment=.5m,Width=75};
 readonly CheckBox italic=new CheckBox{Text="斜体",AutoSize=true};
 internal ChartFont Lettering;
 readonly CheckBox bold=new CheckBox{Text="加粗",AutoSize=true};
 readonly CheckBox white=new CheckBox{Text="白底",AutoSize=true};
 readonly Button color=new Button{Text="文字颜色",Width=96,Height=31,FlatStyle=FlatStyle.Flat};
 readonly Button ok=new Button{Text="确定",Width=94,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(26,94,164),ForeColor=Color.White};
 public AnnotationDialog(MeasurePin pin,PlotNote note,ChartFont typeface=null){
  bool label=pin!=null;
  Text=label?"游标 "+pin.Name+" 的样式与标注":"图中文字";
  Font=new Font("Microsoft YaHei UI",10);
  BackColor=Color.White;ForeColor=SignalLabStyle.Ink;
  FixedSize=true;StartPosition=FormStartPosition.CenterParent;
  AutoScaleMode=AutoScaleMode.Dpi;MaximizeBox=MinimizeBox=ShowInTaskbar=false;
  ClientSize=new Size(422,label?421:338);
  var hint=new Label{Text=label?"输入标注。拖动图上的文字可单独调整位置。":"可输入多行文字。放好后可在图上拖动或双击编辑。",
   AutoSize=true,Location=new Point(18,15),ForeColor=Color.SlateGray};
  input.Multiline=!label;input.MaxLength=label?60:500;
  input.SetBounds(21,48,380,label?28:90);
  input.Text=label?pin.Caption:note.Text;
  color.Click+=(o,e)=>{
   using(var pick=new ColorDialog{FullOpen=true,Color=color.BackColor})
    if(pick.ShowDialog(this)==DialogResult.OK)SetColor(pick.Color);
  };
  var font=typeface??note??new ChartFont();
  family.Items.AddRange(FigureDialog.installed.Value);
  if(!family.Items.Contains(font.Family))family.Items.Add(font.Family);
  family.SelectedItem=font.Family;size.Value=(decimal)font.Points;bold.Checked=font.Bold;italic.Checked=font.Italic;
  var fontRow=new FlowLayoutPanel{Location=new Point(18,label?199:150),Width=395,Height=37,WrapContents=false};
  fontRow.Controls.AddRange(new Control[]{new Label{Text="字体",Width=42,Height=27,TextAlign=ContentAlignment.MiddleLeft},
    family,new Label{Text="字号 (pt)",Width=69,Height=27,TextAlign=ContentAlignment.MiddleLeft},size});
  Controls.Add(fontRow);
  var controls=new FlowLayoutPanel{Location=new Point(18,label?240:195),Width=395,Height=42,WrapContents=false};
  controls.Controls.AddRange(new Control[]{bold,italic});Controls.Add(controls);
  if(label){
   lineEditor=new StrokeEditor();LineControls(pin);AcceptButton=ok;
  }else{
   input.ScrollBars=ScrollBars.Vertical;input.AcceptsReturn=true;
   white.Checked=note.White;
   SetColor(Color.FromArgb(note.Ink));
   controls.Controls.AddRange(new Control[]{white,color});
   relative.Checked=note.HeightFraction.HasValue;
   Controls.Add(relative);
   ok.Enabled=!string.IsNullOrWhiteSpace(input.Text);
   input.TextChanged+=(o,e)=>ok.Enabled=!string.IsNullOrWhiteSpace(input.Text);
   input.KeyDown+=(o,e)=>{if(e.Control&&e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;ok.PerformClick();}};
  }
  ok.Location=new Point(307,ClientSize.Height-52);
  var cancel=new Button{Text="取消",Location=new Point(200,ok.Top),Size=ok.Size,DialogResult=DialogResult.Cancel,
   FlatStyle=FlatStyle.Flat,BackColor=Color.White};
  SignalLabStyle.StyleButton(cancel);SignalLabStyle.StyleButton(ok,true);CancelButton=cancel;
  ok.Click+=(o,e)=>{
   if(family.Text!=font.Family||(double)size.Value!=font.Points||bold.Checked!=font.Bold||italic.Checked!=font.Italic)
    Lettering=new ChartFont{Family=family.Text,Points=(double)size.Value,Bold=bold.Checked,Italic=italic.Checked};
   if(label){
    pin.Caption=input.Text.Replace("\r"," ").Replace("\n"," ").Trim();pin.HideTime=!time.Checked;pin.HideName=!showName.Checked;
    pin.Style=lineEditor.Value;
   }else{
    if(Lettering!=null)note.Use(Lettering);
    note.Text=input.Text.Trim();note.Ink=color.BackColor.ToArgb();note.White=white.Checked;
   }
   DialogResult=DialogResult.OK;
  };
  Controls.AddRange(new Control[]{hint,input,ok,cancel});
  Shown+=(o,e)=>{input.Focus();input.SelectAll();};
 }
 void LineControls(MeasurePin pin){
  lineEditor.SetBounds(18,85,386,104);
  var style=pin.Style.Copy();style.Ink=pin.Color.ToArgb();lineEditor.Display(style);
  showName.Checked=!pin.HideName;showName.Location=new Point(114,285);
  time.Checked=!pin.HideTime;time.Location=new Point(243,285);
  Controls.AddRange(new Control[]{lineEditor,
   new Label{Text="导出时附加",AutoSize=true,Location=new Point(18,287)},showName,time,
   new Label{Text="两项都不勾选时，只显示自写标注。留空可只画线。",AutoSize=true,Location=new Point(18,320),ForeColor=Color.SlateGray}
  });
 }
 void SetColor(Color c){
  color.BackColor=c;color.ForeColor=c.GetBrightness()>.57?Color.Black:Color.White;
  color.FlatAppearance.BorderColor=Color.LightSteelBlue;
 }
}

partial class MainForm {
 void EditPinCaption(MeasurePin pin){
  StopPlay();
  var panel=ActiveChart;
  using(var dialog=new AnnotationDialog(pin,null,panel==null?null:panel.Fonts.ForPin(pin.Name))){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   if(panel!=null&&dialog.Lettering!=null){
    panel.Fonts.PinFonts[pin.Name]=dialog.Lettering;
    cards[panel].Plot.RefreshLayer();
   }
   clock.NotifyPins();
  }
 }
}

partial class Scope {
 readonly Dictionary<PlotNote,RectangleF> noteBounds=new Dictionary<PlotNote,RectangleF>();
 ContextMenuStrip noteMenu;
 PlotNote movingNote;
 bool panned;
 double startNoteX,startNoteY;
 bool NearStart(Point p){return Math.Abs(p.X-down.X)<4&&Math.Abs(p.Y-down.Y)<4;}
 void PaintNotes(Graphics g){
  noteBounds.Clear();
  if(visible.Length==0||Chart.Notes.Count==0)return;
  using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
   foreach(var n in Chart.Notes){
    if(!n.Visible(Chart.X,x0,x1,y0,y1))continue;
    float pixels=n.Pixels(g.DpiY);
    PlotNote.Layout layout;
    using(var f=n.Face(pixels))
     layout=new PlotNote.Layout(n,box,PX(n.X),PY(n.PositionY(y0,y1)),pixels,s=>g.MeasureString(s,f).Width);
    var r=layout.Bounds;noteBounds[n]=r;
    if(n.White)g.FillRectangle(Brushes.White,r);
    using(var f=n.Face(layout.Size))
    using(var b=new SolidBrush(Color.FromArgb(n.Ink))){
     float y=r.Top+(r.Height-(layout.Lines.Length-1)*layout.Step)/2;
     foreach(string line in layout.Lines){g.DrawString(line,f,b,r.Left+r.Width/2,y,format);y+=layout.Step;}
    }
   }
  }
 }
 PlotNote HitNote(Point where){
  if(noteBounds.Count==0)return null;
  RectangleF r;
  for(int i=Chart.Notes.Count-1;i>=0;i--){
   var note=Chart.Notes[i];
   if(noteBounds.TryGetValue(note,out r)&&r.Contains(where))return note;
  }
  return null;
 }
 void EditNote(PlotNote note,bool create){
  if(Clock.StopForNote!=null)Clock.StopForNote();
  double y=note.PositionY(y0,y1);
  using(var dialog=new AnnotationDialog(null,note)){
   if(dialog.ShowDialog(FindForm())!=DialogResult.OK)return;
   note.Y=y;
   note.HeightFraction=dialog.Relative?(double?)((y-y0)/(y1-y0)):null;
  }
  if(create)Chart.Notes.Add(note);
  Invalidate();
 }
 public void AddText(){
  if(layer==null&&Width>=140&&Height>=70)Build();
  if(box.IsEmpty||visible==null||visible.Length==0)throw new Exception("请先显示一条曲线。");
  PlaceText(new Point(box.Left+box.Width/2,box.Top+box.Height/2));
 }
 void PlaceText(Point where){
  var anchor=new PlotNote{Axis=Chart.X??"",X=ValueX(where.X),Y=ValueY(where.Y)};
  anchor.Use(Chart.Fonts.Notes);EditNote(anchor,true);
 }
 void ShowNoteMenu(Point where,PlotNote note){
  if(visible.Length==0)return;
  if(noteMenu!=null)noteMenu.Dispose();
  noteMenu=new ContextMenuStrip{Font=Font};
  if(note==null){
   noteMenu.Items.Add("在这里添加文本…",null,(o,e)=>PlaceText(where));
   int index=Find(where);
   if(index>=0)noteMenu.Items.Add("在这里固定游标",null,(o,e)=>Clock.AddPin(index));
   noteMenu.Items.Add(new ToolStripSeparator());
   var grid=new ToolStripMenuItem("显示网格线（含导出）"){Checked=Chart.ShowGrid};
   grid.Click+=(o,e)=>{Chart.ShowGrid=!Chart.ShowGrid;RefreshLayer();};
   noteMenu.Items.Add(grid);
   var spacing=new ToolStripMenuItem("网格疏密");
   GridMenu.Fill(spacing.DropDownItems,Chart,RefreshLayer);noteMenu.Items.Add(spacing);
   if(Chart.Legend.Inside)noteMenu.Items.Add("图例复位",null,(o,e)=>RestoreLegend());
  }else{
   noteMenu.Items.Add("编辑文字…",null,(o,e)=>EditNote(note,false));
   noteMenu.Items.Add("删除文字",null,(o,e)=>{Chart.Notes.Remove(note);Invalidate();});
  }
  noteMenu.Show(this,where);
 }
 bool HandleNote(MouseEventArgs e){
  if(ActivateView==null||box.IsEmpty||e.Button==MouseButtons.Middle||(ModifierKeys&Keys.Shift)!=0)return false;
  var note=HitNote(e.Location);if(note==null)return false;
  if(e.Button==MouseButtons.Right)ShowNoteMenu(e.Location,note);
  else if(e.Clicks==2)EditNote(note,false);
  else{
   movingNote=note;startNoteX=note.X;startNoteY=note.PositionY(y0,y1);down=e.Location;Capture=true;
  }
  return true;
 }
 void MoveNote(Point p){
  movingNote.X=Math.Max(x0,Math.Min(x1,startNoteX+(p.X-down.X)*(x1-x0)/box.Width));
  movingNote.Y=Math.Max(y0,Math.Min(y1,startNoteY-(p.Y-down.Y)*(y1-y0)/box.Height));
  if(movingNote.HeightFraction.HasValue)movingNote.HeightFraction=(movingNote.Y-y0)/(y1-y0);
  Invalidate();
 }
}
