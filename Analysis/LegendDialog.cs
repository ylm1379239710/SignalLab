using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class FigureDialog {
 readonly ComboBox density=ChoiceBox(),legendSignal=ChoiceBox(),fontList=ChoiceBox(),legendHan=ChoiceBox(),legendMode=ChoiceBox();
 readonly TextBox alias=new TextBox{MaxLength=120};
 readonly NumericUpDown fontSize=new NumericUpDown{Minimum=6,Maximum=28,DecimalPlaces=1,Increment=.5m,Width=74};
 readonly CheckBox heavy=new CheckBox{Text="加粗",AutoSize=true};
 readonly CheckBox italic=new CheckBox{Text="斜体",AutoSize=true};
 readonly CheckBox background=new CheckBox{Text="图内使用白底",AutoSize=true};
 readonly CheckBox single=new CheckBox{Text="单条曲线也显示图例",AutoSize=true};
 bool fillingLegend;
 static ComboBox ChoiceBox(){return new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,DropDownHeight=260,DropDownWidth=260};}
 internal static readonly Lazy<string[]> installed=new Lazy<string[]>(()=>{
  var families=FontFamily.Families;
  try{return families.Select(f=>f.Name).Where(n=>!n.StartsWith("@")).Distinct().OrderBy(n=>n).ToArray();}
  finally{foreach(var f in families)f.Dispose();}
 });
 Control GridSpacing(){
  density.Items.AddRange(AxisTicks.DensityNames);
  density.SelectedIndex=Array.IndexOf(AxisTicks.Densities,Draft.GridDivisions);
  density.SelectedIndexChanged+=(o,e)=>{
   if(density.SelectedIndex<0)return;
   Draft.GridDivisions=AxisTicks.Densities[density.SelectedIndex];
   grid.Checked=true;Queue();
  };
  return Field("网格疏密",density);
 }
 string SignalKey{get{return legendSignal.SelectedItem as string;}}
 TabPage LegendPage(){
  var page=new TabPage("图例"){BackColor=Color.White};
  var list=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,
   Padding=new Padding(7,5,2,3),AutoScroll=true};
  page.Controls.Add(list);
  legendSignal.Items.AddRange(Draft.Columns);
  if(legendSignal.Items.Count>0)legendSignal.SelectedIndex=0;
  FontChoices(fontList,legendHan);
  legendMode.Items.AddRange(new[]{"自动（期刊图内）","图内横排","图内竖排","图外上方"});
  var hint=Caption("留空恢复原名，不影响公式或 CSV。",275);hint.ForeColor=Color.SlateGray;
  var fontRow=new FlowLayoutPanel{Height=38,Width=279,WrapContents=false,Margin=Padding.Empty};
  fontRow.Controls.AddRange(new Control[]{Caption("字号 (pt)",80),fontSize,heavy,italic});
  var guide=new Label{Text="在预览或主图中拖动整组图例，拖至上方可移回图外。",Width=274,Height=48,ForeColor=Color.SlateGray};
  var reset=ActionButton("恢复默认",false,()=>{
   Draft.Legend=new LegendStyle();FillLegend();Queue();
  });
  var actions=new FlowLayoutPanel{Width=279,Height=46,Margin=Padding.Empty};
  var home=ActionButton("图例复位",true,()=>{Draft.Legend.RestorePosition();FillLegend();Queue();});
  actions.Controls.AddRange(new Control[]{home,reset});
  list.Controls.AddRange(new Control[]{Field("原始信号",legendSignal),Field("图例名称",alias),hint,
   Field("中文",legendHan),Field("英文/数字",fontList),fontRow,Field("图例位置",legendMode),background,single,guide,actions});
  FillLegend();
  legendSignal.SelectedIndexChanged+=(o,e)=>FillLegend();
  alias.TextChanged+=(o,e)=>{
   if(fillingLegend||SignalKey==null)return;
   Draft.Legend.Rename(SignalKey,alias.Text);Queue();
  };
  legendHan.SelectedIndexChanged+=(o,e)=>UpdateFont();
  fontList.SelectedIndexChanged+=(o,e)=>UpdateFont();
  fontSize.ValueChanged+=(o,e)=>UpdateFont();heavy.CheckedChanged+=(o,e)=>UpdateFont();italic.CheckedChanged+=(o,e)=>UpdateFont();
  legendMode.SelectedIndexChanged+=(o,e)=>{
   if(fillingLegend)return;
   var style=Draft.Legend;
   style.ForceOutside=legendMode.SelectedIndex==3;
   style.Inside=!style.ForceOutside&&legendMode.SelectedIndex>0;style.Vertical=legendMode.SelectedIndex==2;
   background.Enabled=style.Inside;Queue();
  };
  background.CheckedChanged+=(o,e)=>{if(!fillingLegend){Draft.Legend.White=background.Checked;Queue();}};
  single.CheckedChanged+=(o,e)=>{if(!fillingLegend){Draft.Legend.ShowSingle=single.Checked;Queue();}};
  return page;
 }
 void FillLegend(){
  fillingLegend=true;
  var s=Draft.Legend;
  alias.Text=SignalKey==null?"":s.Caption(SignalKey);
  ReadPair(fontList,legendHan,s);fontSize.Value=(decimal)s.Points;heavy.Checked=s.Bold;italic.Checked=s.Italic;
  legendMode.SelectedIndex=s.Inside?(s.Vertical?2:1):s.ForceOutside?3:0;
  background.Checked=s.White;background.Enabled=s.Inside;single.Checked=s.ShowSingle;
  fillingLegend=false;
 }
 void UpdateFont(){
  if(fillingLegend)return;
  var s=Draft.Legend;
  s.Family=fontList.Text;s.ChineseFamily=legendHan.SelectedIndex>0?legendHan.Text:null;s.Points=(double)fontSize.Value;s.Bold=heavy.Checked;s.Italic=italic.Checked;
  if(Draft.Columns.Length==1)single.Checked=true;
  Queue();
 }

 RectangleF plotFrame,legendFrame,dragFrame;
 PointF previewGrab;
 Point press;
 bool previewPressed,previewMoving;
 RectangleF ImageRect(RectangleF r){
  if(preview.Image==null)return RectangleF.Empty;
  float w=preview.Image.Width,h=preview.Image.Height;
  float scale=Math.Min(preview.ClientSize.Width/w,preview.ClientSize.Height/h);
  return new RectangleF((preview.ClientSize.Width-w*scale)/2+r.X*scale,
   (preview.ClientSize.Height-h*scale)/2+r.Y*scale,r.Width*scale,r.Height*scale);
 }
 void WirePreviewDrag(){
  preview.MouseDown+=(o,e)=>BeginPreviewDrag(e);
  preview.MouseMove+=(o,e)=>MovePreviewDrag(e.Location);
  preview.MouseUp+=(o,e)=>EndPreviewDrag(e.Location);
  preview.MouseCaptureChanged+=(o,e)=>{
   if(!preview.Capture&&previewPressed){previewPressed=previewMoving=false;preview.Invalidate();}
  };
  preview.Paint+=(o,e)=>{
   if(!previewMoving)return;
   using(var pen=new Pen(Color.SteelBlue,1.4f){DashStyle=System.Drawing.Drawing2D.DashStyle.Dash})
    e.Graphics.DrawRectangle(pen,Rectangle.Round(dragFrame));
  };
 }
 void BeginPreviewDrag(MouseEventArgs e){
  var rect=ImageRect(legendFrame);
  if(e.Button!=MouseButtons.Left||!rect.Contains(e.Location))return;
  timer.Stop();previewPressed=true;press=e.Location;
  previewGrab=new PointF(e.X-rect.Left,e.Y-rect.Top);preview.Capture=true;
 }
 void MovePreviewDrag(Point p){
  var rect=ImageRect(legendFrame);
  preview.Cursor=previewPressed||rect.Contains(p)?Cursors.SizeAll:Cursors.Default;
  if(!previewPressed||(!previewMoving&&Math.Abs(press.X-p.X)<4&&Math.Abs(press.Y-p.Y)<4))return;
  previewMoving=true;
  var area=ImageRect(plotFrame);
  var temp=Draft.Legend.Copy();
  temp.Move(area,rect.Size,p.X-previewGrab.X,p.Y-previewGrab.Y);
  dragFrame=temp.Place(area,rect.Size);preview.Invalidate();
 }
 void EndPreviewDrag(Point p){
  if(!previewPressed)return;
  bool moved=previewMoving;
  previewPressed=previewMoving=false;preview.Capture=false;preview.Invalidate();
  if(!moved){Queue();return;}
  var area=ImageRect(plotFrame);
  if(p.Y<area.Top-4){Draft.Legend.Inside=false;Draft.Legend.ForceOutside=true;}
  else Draft.Legend.Move(area,dragFrame.Size,dragFrame.X,dragFrame.Y);
  FillLegend();DrawPreview();
 }
}
