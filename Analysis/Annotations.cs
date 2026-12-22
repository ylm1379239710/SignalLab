using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Anchors use the same unconverted coordinates as the original samples.
public class SampleMark {
 public string Signal;
 public double Time;
 public double? DX,DY;
 internal static readonly Color Label=Color.FromArgb(43,48,54),Value=Color.FromArgb(16,78,147),
  Border=Color.FromArgb(168,176,183),PointInk=Color.FromArgb(34,38,42);
 internal SampleMark Copy(){return (SampleMark)MemberwiseClone();}
}
public class PlotNote:ChartFont {
 public SampleMark Mark;
 internal void ResetFont(ChartFont source){
  Use(source);
  if(Mark==null)return;
  if(Points==9||Points==7&&Family=="Arial"&&ChineseFamily=="微软雅黑")Points=6;
 }
 // Keep the stored text as an optional caption. Resolve values against the current
 // file, signal and units every time, including template and phase exports.
 internal PlotNote Resolve(Data d,PanelSpec chart,double left,double right,double offset){
  if(Mark==null)return this;
  if((chart.X??"")!=Axis||Mark.Time<left||Mark.Time>right||
     !chart.Columns.Contains(Mark.Signal)||chart.Hidden.Contains(Mark.Signal))return null;
  int i=Array.BinarySearch(d.T,Mark.Time);
  if(i<0)return null;
  var n=Copy();
  n.X=Axis==""?d.T[i]:d.Get(Axis)[i];n.Y=d.Get(Mark.Signal)[i];
  double y=n.Y*chart.YFactor;
  if(!Data.Ok(n.X)||!Data.Ok(y))return null;
  string x=(n.X-offset).ToString("G12",System.Globalization.CultureInfo.InvariantCulture);
  if(Axis==""&&d.ClockLabels)x=d.AxisMoment(n.X);
  // Axis titles already carry units. Keep the full numeric precision in the tip.
  n.Text=(string.IsNullOrWhiteSpace(Text)?"":Text+"\n")+"X "+x+"\nY "+y.ToString("G10",System.Globalization.CultureInfo.InvariantCulture);
  return n;
 }
 public PlotNote(){Points=9;}
 public string Text="",Axis="";
 public double X,Y;
 public double? HeightFraction;
 public int Ink=Color.FromArgb(39,54,72).ToArgb();
 public bool White;
 internal PlotNote Copy(){
  var note=(PlotNote)MemberwiseClone();
  if(Mark!=null)note.Mark=Mark.Copy();
  return note;
 }
 internal double PositionY(double lo,double hi){
  return HeightFraction.HasValue?lo+HeightFraction.Value*(hi-lo):Y;
 }
 internal bool Visible(string axis,double xMin,double xMax,double yMin,double yMax){
  double y=PositionY(yMin,yMax);
  return (Axis??"")== (axis??"")&&X>=xMin&&X<=xMax&&y>=yMin&&y<=yMax;
 }
 // Bound the placement search independently of recording length.
 internal static int CurveHits(RectangleF rect,Data d,string[] keys,double[] axis,int start,int end,
  Func<double,float> px,Func<double,float> py,int limit){
  int step=Math.Max(1,(end-start)/800),hits=0;
  foreach(string key in keys){
   var a=d.Get(key);
   for(int i=start;i<=end;i+=step){
    if(Data.Ok(axis[i])&&Data.Ok(a[i])&&rect.Contains(px(axis[i]),py(a[i]))&&++hits>=limit)return hits;
   }
  }
  return hits;
 }
 internal sealed class Layout {
  public readonly string[] Lines;
  public readonly RectangleF Bounds;
  public readonly PointF Anchor,Leader;
  public readonly float Size,Step;
  readonly float valueOffset;
  public bool HasLeader{
   get{float dx=Anchor.X-Leader.X,dy=Anchor.Y-Leader.Y;return dx*dx+dy*dy>Size*Size;}
  }
  public void TipText(Color ink,Action<string,float,float,Color> draw){
   float x=Bounds.Left+Size*.27f,y=Bounds.Top+(Bounds.Height-(Lines.Length-1)*Step)/2;
   for(int i=0;i<Lines.Length;i++,y+=Step){
    if(i<Lines.Length-2){draw(Lines[i],x,y,ink);continue;}
    draw(Lines[i].Substring(0,1),x,y,SampleMark.Label);
    draw(Lines[i].Substring(2),x+valueOffset,y,ink);
   }
  }
  public Layout(PlotNote note,RectangleF area,float x,float y,float size,Func<string,float> measure,List<RectangleF> occupied=null,Func<RectangleF,bool> blocked=null){
   Anchor=new PointF(x,y);
   Lines=note.Text.Replace("\r","").Split('\n');
   bool tip=note.Mark!=null;
   float lineHeight=tip?1.16f:1.4f;
   float height=(Lines.Length*lineHeight+(tip?.28f:.16f))*size;
   float width;
   if(tip){
    valueOffset=Math.Max(measure("X"),measure("Y"))+.23f*size;
    width=Lines.Select((s,i)=>i<Lines.Length-2?measure(s):valueOffset+measure(s.Substring(2))).Max()+size*.54f;
   }else width=Lines.Max(measure)+size*.6f;
   float scale=Math.Min(1,Math.Min(area.Width/width,area.Height/height));
   Size=size*scale;Step=Size*lineHeight;valueOffset*=scale;width*=scale;height*=scale;
   if(note.Mark!=null){
    float dx=width/2+Size*.37f,dy=height/2+Size*.37f;
    if(x>area.Left+area.Width/2)dx=-dx;
    if(y<area.Top+area.Height/2)dy=-dy;
    if(note.Mark.DX.HasValue&&note.Mark.DY.HasValue){
     x+=(float)note.Mark.DX.Value*area.Width;y+=(float)note.Mark.DY.Value*area.Height;
    }else{
     PointF? fallback=null;
     bool found=false;
     foreach(float shift in new[]{dy,-dy,dy*1.8f,-dy*1.8f}){
      foreach(float side in new[]{dx,-dx,dx*.75f,-dx*.75f,dx*.5f,-dx*.5f,dx*.25f,-dx*.25f,0}){
       var r=new RectangleF(x+side-width/2,y+shift-height/2,width,height);
       if(!area.Contains(r)||occupied!=null&&occupied.Any(r.IntersectsWith))continue;
       if(!fallback.HasValue)fallback=r.Location;
       var clearance=r;clearance.Inflate(Size*.15f,Size*.15f);
       if(blocked!=null&&blocked(clearance))continue;
       fallback=r.Location;found=true;break;
      }
      if(found)break;
     }
     if(fallback.HasValue){x=fallback.Value.X+width/2;y=fallback.Value.Y+height/2;}
     else{x+=dx;y+=dy;}
    }
   }
   Bounds=new RectangleF(Math.Max(area.Left,Math.Min(area.Right-width,x-width/2)),
    Math.Max(area.Top,Math.Min(area.Bottom-height,y-height/2)),width,height);
   Leader=new PointF(Math.Max(Bounds.Left,Math.Min(Bounds.Right,Anchor.X)),Math.Max(Bounds.Top,Math.Min(Bounds.Bottom,Anchor.Y)));
  }
 }
}

partial class AnnotationDialog:SignalLabForm {
 readonly TextBox input=new TextBox();
 readonly CheckBox showName=new CheckBox{Text="游标编号",AutoSize=true};
 readonly CheckBox time=new CheckBox{Text="时间或序号",AutoSize=true};
 readonly StrokeEditor lineEditor;
 readonly CheckBox relative=new CheckBox{Text="保持相对高度，适合缩放和分阶段出图",AutoSize=true,Location=new Point(21,285)};
 internal bool Relative{get{return relative.Checked;}}
 readonly ComboBox familyHan=new ComboBox{Width=167,DropDownStyle=ComboBoxStyle.DropDownList,DropDownHeight=260};
 readonly ComboBox family=new ComboBox{Width=167,DropDownStyle=ComboBoxStyle.DropDownList,DropDownHeight=260};
 readonly NumericUpDown size=new NumericUpDown{Minimum=6,Maximum=28,DecimalPlaces=1,Increment=.5m,Width=75};
 readonly CheckBox italic=new CheckBox{Text="斜体",AutoSize=true};
 internal ChartFont Lettering;
 internal readonly CheckBox AllPins=new CheckBox{Text="样式和显示选项应用到所有游标及新游标",AutoSize=true,Location=new Point(20,392)};
 readonly CheckBox bold=new CheckBox{Text="加粗",AutoSize=true};
 readonly CheckBox white=new CheckBox{Text="白底",AutoSize=true};
 readonly Button color=new Button{Text="文字颜色",Width=96,Height=31,FlatStyle=FlatStyle.Flat};
 readonly Button ok=new Button{Text="确定",Width=94,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(26,94,164),ForeColor=Color.White};
 public AnnotationDialog(MeasurePin pin,PlotNote note,ChartFont typeface=null){
  bool label=pin!=null;
  bool mark=!label&&note.Mark!=null;
  Text=label?"游标 "+pin.Name+" 的样式与标注":mark?"数据标点  ·  "+note.Mark.Signal:"图中文字";
  Font=new Font("Microsoft YaHei UI",10);
  BackColor=Color.White;ForeColor=SignalLabStyle.Ink;
  FixedSize=true;StartPosition=FormStartPosition.CenterParent;
  AutoScaleMode=AutoScaleMode.Dpi;MaximizeBox=MinimizeBox=ShowInTaskbar=false;
  ClientSize=new Size(422,label?499:376);
  var hint=new Label{Text=label?"输入标注。拖动图上的文字可单独调整位置。":"可输入多行文字。放好后可在图上拖动或双击编辑。",
   AutoSize=true,Location=new Point(18,15),ForeColor=Color.SlateGray};
  if(mark)hint.Text="可填写标题。数值跟随坐标轴单位，取消白底可去掉边框。";
  input.Multiline=!label;input.MaxLength=label?60:500;
  input.SetBounds(21,48,380,label?28:90);
  input.Text=label?pin.Caption:note.Text;
  color.Click+=(o,e)=>{
   using(var pick=new ColorDialog{FullOpen=true,Color=color.BackColor})
    if(pick.ShowDialog(this)==DialogResult.OK)SetColor(pick.Color);
  };
  var font=typeface??note??new ChartFont();
  FigureDialog.FontChoices(family,familyHan);
  FigureDialog.ReadPair(family,familyHan,font);
  size.Value=(decimal)font.Points;bold.Checked=font.Bold;italic.Checked=font.Italic;
  int row=label?199:150;
  var hanRow=new FlowLayoutPanel{Location=new Point(18,row),Width=395,Height=37,WrapContents=false};
  hanRow.Controls.AddRange(new Control[]{new Label{Text="中文",Width=73,Height=27,TextAlign=ContentAlignment.MiddleLeft},
    familyHan,new Label{Text="字号",Width=40,Height=27,TextAlign=ContentAlignment.MiddleLeft},size});
  var fontRow=new FlowLayoutPanel{Location=new Point(18,row+38),Width=395,Height=37,WrapContents=false};
  fontRow.Controls.AddRange(new Control[]{new Label{Text="英文/数字",Width=73,Height=27,TextAlign=ContentAlignment.MiddleLeft},family});
  Controls.AddRange(new Control[]{hanRow,fontRow});
  var controls=new FlowLayoutPanel{Location=new Point(18,label?278:233),Width=395,Height=42,WrapContents=false};
  controls.Controls.AddRange(new Control[]{bold,italic});Controls.Add(controls);
  if(label){
   lineEditor=new StrokeEditor();LineControls(pin);AcceptButton=ok;
  }else{
   input.ScrollBars=ScrollBars.Vertical;input.AcceptsReturn=true;
   white.Checked=note.White;
   SetColor(Color.FromArgb(note.Ink));
   controls.Controls.AddRange(new Control[]{white,color});
   relative.Checked=note.HeightFraction.HasValue;
   if(!mark){
    Controls.Add(relative);
    ok.Enabled=!string.IsNullOrWhiteSpace(input.Text);
    input.TextChanged+=(o,e)=>ok.Enabled=!string.IsNullOrWhiteSpace(input.Text);
   }
   input.KeyDown+=(o,e)=>{if(e.Control&&e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;ok.PerformClick();}};
  }
  ok.Location=new Point(307,ClientSize.Height-52);
  var cancel=new Button{Text="取消",Location=new Point(200,ok.Top),Size=ok.Size,DialogResult=DialogResult.Cancel,
   FlatStyle=FlatStyle.Flat,BackColor=Color.White};
  SignalLabStyle.StyleButton(cancel);SignalLabStyle.StyleButton(ok,true);CancelButton=cancel;
  ok.Click+=(o,e)=>{
   string han=familyHan.SelectedIndex>0?familyHan.Text:null;
   if(AllPins.Checked||han!=font.ChineseFamily||family.Text!=font.Family||(double)size.Value!=font.Points||bold.Checked!=font.Bold||italic.Checked!=font.Italic)
    Lettering=new ChartFont{Family=family.Text,ChineseFamily=han,Points=(double)size.Value,Bold=bold.Checked,Italic=italic.Checked};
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
  showName.Checked=!pin.HideName;showName.Location=new Point(114,323);
  time.Checked=!pin.HideTime;time.Location=new Point(243,323);
  Controls.AddRange(new Control[]{lineEditor,AllPins,
   new Label{Text="导出时附加",AutoSize=true,Location=new Point(18,325)},showName,time,
   new Label{Text="两项都不勾选时，只显示自写标注。留空可只画线。",AutoSize=true,Location=new Point(18,358),ForeColor=Color.SlateGray}
  });
 }
 void SetColor(Color c){
  color.BackColor=c;color.ForeColor=c.GetBrightness()>.57?Color.Black:Color.White;
  color.FlatAppearance.BorderColor=Color.LightSteelBlue;
 }
}

partial class MainForm {
 void ApplyPinEverywhere(MeasurePin pin,ChartFont font){
  plan.StyleDefaults().SyncPins(pin,font,clock.Pins,plan.Charts);
  RefreshStyles();clock.NotifyPins();
  status.Text="已统一游标格式，保留各自的时间、标注和位置。新游标也将沿用此格式。";
 }
 void EditPinCaption(MeasurePin pin){
  StopPlay();
  var panel=ActiveChart;
  using(var dialog=new AnnotationDialog(pin,null,panel==null?null:panel.Fonts.ForPin(pin.Name))){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   if(dialog.AllPins.Checked){ApplyPinEverywhere(pin,dialog.Lettering);return;}
   if(panel!=null&&dialog.Lettering!=null){
    panel.Fonts.PinFonts[pin.Name]=dialog.Lettering;
    cards[panel].Plot.RefreshLayer();
   }
   clock.NotifyPins();
  }
 }
}

partial class Scope {
 readonly Dictionary<PlotNote,PointF> markPoints=new Dictionary<PlotNote,PointF>();
 readonly Dictionary<PlotNote,RectangleF> noteBounds=new Dictionary<PlotNote,RectangleF>();
 ContextMenuStrip noteMenu;
 PlotNote movingNote;
 bool panned;
 double startNoteX,startNoteY;
 bool NearStart(Point p){return Math.Abs(p.X-down.X)<4&&Math.Abs(p.Y-down.Y)<4;}
 void PaintNotes(Graphics g){
  noteBounds.Clear();markPoints.Clear();
  if(visible.Length==0||Chart.Notes.Count==0)return;
  var used=new List<RectangleF>();
  if(Chart.Legend.Inside)used.Add(legendBox);
  double offset=!XY&&D.Mapping==null&&!D.ByRow&&Math.Abs(x0)>1e6?D.T[Clock.Span.Start]:0;
  foreach(var original in Chart.Notes){
   var n=original.Resolve(D,Chart,Clock.Left,Clock.Right,offset);
   if(n==null||!n.Visible(Chart.X,x0,x1,y0,y1))continue;
   float pixels=n.Mark==null?n.Pixels(g.DpiY):Math.Max(n.Pixels(g.DpiY),11*g.DpiY/96);
   var layout=new PlotNote.Layout(n,box,PX(n.X),PY(n.PositionY(y0,y1)),pixels,s=>n.Measure(g,s,pixels),used,
     rect=>!XY&&Clock.Pins.Any(p=>PX(D.T[p.Index])>=rect.Left&&PX(D.T[p.Index])<=rect.Right)||
      PlotNote.CurveHits(rect,D,visible,X,Clock.Nearest(Clock.Left),Clock.Nearest(Clock.Right),PX,PY,1)>0);
   var r=layout.Bounds;noteBounds[original]=r;used.Add(r);
   if(n.Mark!=null){
    markPoints[original]=layout.Anchor;
    DrawTip(g,n,layout);continue;
   }
   if(n.White)g.FillRectangle(Brushes.White,r);
   using(var b=new SolidBrush(Color.FromArgb(n.Ink))){
    float y=r.Top+(r.Height-(layout.Lines.Length-1)*layout.Step)/2;
    foreach(string line in layout.Lines){n.DrawAt(g,line,b,layout.Size,r.Left+r.Width/2,y);y+=layout.Step;}
   }
  }
 }
 static void DrawTip(Graphics g,PlotNote n,PlotNote.Layout layout){
  var a=layout.Anchor;var r=layout.Bounds;
  float radius=Math.Max(2.5f,layout.Size*.22f);
  var state=g.Save();
  g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  using(var edge=new Pen(SampleMark.Border,Math.Max(1,layout.Size*.05f)))
  using(var dot=new SolidBrush(SampleMark.PointInk)){
   if(layout.HasLeader)g.DrawLine(edge,a,layout.Leader);
   if(n.White){g.FillRectangle(Brushes.White,r);g.DrawRectangle(edge,r.X,r.Y,r.Width,r.Height);}
   g.FillEllipse(dot,a.X-radius,a.Y-radius,2*radius,2*radius);
   g.DrawEllipse(Pens.White,a.X-radius,a.Y-radius,2*radius,2*radius);
  }
  layout.TipText(Color.FromArgb(n.Ink),(text,x,y,color)=>{
   using(var brush=new SolidBrush(color))n.DrawAt(g,text,brush,layout.Size,x,y,-1);
  });
  g.Restore(state);
 }
 PlotNote HitNote(Point where){
  if(noteBounds.Count==0)return null;
  RectangleF r;
  for(int i=Chart.Notes.Count-1;i>=0;i--){
   var note=Chart.Notes[i];
   if(noteBounds.TryGetValue(note,out r)&&r.Contains(where))return note;
   PointF a;
   if(markPoints.TryGetValue(note,out a)&&Math.Abs(a.X-where.X)<=6&&Math.Abs(a.Y-where.Y)<=6)return note;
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
 // Search original samples even when the displayed curve was reduced to pixel extrema.
 IEnumerable<PlotNote> NearbySamples(Point where){
  var axis=X;
  int radius=Math.Max(12,Font.Height);
  int first=Clock.Nearest(XY?Clock.Left:ValueX(where.X-radius));
  int end=Clock.Nearest(XY?Clock.Right:ValueX(where.X+radius));
  foreach(var key in visible){
   var y=D.Get(key);double best=radius*radius;int row=-1;
   for(int i=first;i<=end;i++){
    if(D.T[i]<Clock.Left||D.T[i]>Clock.Right||!Data.Ok(axis[i])||!Data.Ok(y[i])||
       axis[i]<x0||axis[i]>x1||y[i]<y0||y[i]>y1)continue;
    double dx=PX(axis[i])-where.X,dy=PY(y[i])-where.Y,dist=dx*dx+dy*dy;
    if(dist<best){best=dist;row=i;}
   }
   if(row<0)continue;
   var note=new PlotNote{Axis=Chart.X??"",X=axis[row],Y=y[row],Ink=SampleMark.Value.ToArgb(),White=true,
    Mark=new SampleMark{Signal=key,Time=D.T[row]}};
   note.ResetFont(Chart.Fonts.Notes);
   yield return note;
  }
 }
 void AddSample(PlotNote note){
  if(note==null){SetReadTip("请靠近曲线上的采样点，再按 Ctrl + 单击");return;}
  if(Clock.StopForNote!=null)Clock.StopForNote();
  if(!Chart.Notes.Any(n=>n.Mark!=null&&n.Axis==note.Axis&&n.Mark.Signal==note.Mark.Signal&&n.Mark.Time==note.Mark.Time))
   Chart.Notes.Add(note);
  Invalidate();
 }
 PlotNote[] SampleChoices(Point where){
  return NearbySamples(where).OrderBy(n=>Math.Pow(PX(n.X)-where.X,2)+Math.Pow(PY(n.Y)-where.Y,2)).ToArray();
 }
 void AddMarkCommands(Point where){
  var choices=SampleChoices(where);
  noteMenu.Items.Add(new ToolStripSeparator());
  if(choices.Length==1){
   var n=choices[0];
   noteMenu.Items.Add("标注 X/Y 值  ·  "+Chart.Legend.Caption(n.Mark.Signal),null,(o,e)=>AddSample(n));
  }else if(choices.Length>1){
   var menu=new ToolStripMenuItem("标注 X/Y 值");
   foreach(var n in choices)menu.DropDownItems.Add(Chart.Legend.Caption(n.Mark.Signal)+"    Y = "+(n.Y*Chart.YFactor).ToString("G8"),null,(o,e)=>AddSample(n));
   noteMenu.Items.Add(menu);
  }else noteMenu.Items.Add("靠近曲线 Ctrl + 单击标注 X/Y").Enabled=false;
  if(Chart.Notes.Any(n=>n.Mark!=null))noteMenu.Items.Add("清空本图数据标点",null,(o,e)=>{
   Chart.Notes.RemoveAll(n=>n.Mark!=null);Invalidate();
  });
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
   AddMarkCommands(where);
  }else{
   noteMenu.Items.Add(note.Mark==null?"编辑文字…":"编辑标点样式与标题…",null,(o,e)=>EditNote(note,false));
   noteMenu.Items.Add(note.Mark==null?"删除文字":"删除数据标点",null,(o,e)=>{Chart.Notes.Remove(note);Invalidate();});
   if(note.Mark!=null&&note.Mark.DX.HasValue)
    noteMenu.Items.Add("恢复标签自动位置",null,(o,e)=>{note.Mark.DX=note.Mark.DY=null;Invalidate();});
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
   if(note.Mark!=null){
    var r=noteBounds[note];var a=markPoints[note];
    startNoteX=(r.Left+r.Width/2-a.X)/box.Width;startNoteY=(r.Top+r.Height/2-a.Y)/box.Height;
   }
  }
  return true;
 }
 void MoveNote(Point p){
  if(movingNote.Mark!=null){
   movingNote.Mark.DX=Math.Max(-1,Math.Min(1,startNoteX+(p.X-down.X)/(double)box.Width));
   movingNote.Mark.DY=Math.Max(-1,Math.Min(1,startNoteY+(p.Y-down.Y)/(double)box.Height));
   Invalidate();return;
  }
  movingNote.X=Math.Max(x0,Math.Min(x1,startNoteX+(p.X-down.X)*(x1-x0)/box.Width));
  movingNote.Y=Math.Max(y0,Math.Min(y1,startNoteY-(p.Y-down.Y)*(y1-y0)/box.Height));
  if(movingNote.HeightFraction.HasValue)movingNote.HeightFraction=(movingNote.Y-y0)/(y1-y0);
  Invalidate();
 }
}
