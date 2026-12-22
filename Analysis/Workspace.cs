using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using Microsoft.VisualBasic.FileIO;

partial class MainForm {
 readonly TimeView clock=new TimeView();
 readonly ListView columns=new ListView{Dock=DockStyle.Fill,View=View.Details,CheckBoxes=true,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.None};
 readonly HashSet<string> marked=new HashSet<string>();
 readonly TextBox search=new TextBox();
 readonly ComboBox speed=Choice();
 readonly TrackBar seek=new TrackBar{AutoSize=false,Height=30,TickStyle=TickStyle.None,Minimum=0,Maximum=10000};
 readonly Label reading=TextLabel("时间  —");
 readonly Timer timer=new Timer{Interval=35};
 readonly Stopwatch elapsed=new Stopwatch();
 Button play;
 Control signalPane,playerPane;
 double startAt;
 bool changing;
 string[] Signals(){return data==null?new string[0]:data.Y.Keys.Where(s=>s!=data.Time).ToArray();}
 void FitColumns(){
  if(columns.ClientSize.Width>Px(160)&&columns.Columns.Count>=2){
   columns.Columns[1].Width=Px(100);
   columns.Columns[0].Width=columns.Width-Px(105)-SystemInformation.VerticalScrollBarWidth;
  }
 }
 void Filter(){
  changing=true;columns.BeginUpdate();columns.Items.Clear();
  var terms=search.Text.Split(new[]{' ','　','\t'},StringSplitOptions.RemoveEmptyEntries);
  var derived=new HashSet<string>(plan.Steps.Select(step=>step.Name));
  foreach(var key in Signals()){
   if(signalMode==1&&!marked.Contains(key)||signalMode==2&&!derived.Contains(key))continue;
   if(terms.Any(t=>key.IndexOf(t,StringComparison.OrdinalIgnoreCase)<0))continue;
   var item=new ListViewItem(new[]{key,""}){Checked=marked.Contains(key),ToolTipText=key};
   if(derived.Contains(key)){item.ForeColor=SignalLabStyle.Teal;item.ToolTipText=key+"    ·    计算列";}
   columns.Items.Add(item);
  }
  columns.EndUpdate();changing=false;FitColumns();
  noMatches.Visible=columns.Items.Count==0;
  noMatches.Text=terms.Length>0?"没有匹配的信号，试试其他关键词":signalMode==1?"还没有勾选信号":signalMode==2?"计算结果会出现在这里":"可从右键菜单恢复已删信号";
  if(noMatches.Visible)noMatches.BringToFront();
  UpdateSelection();ReadPoint();
 }
 void Check(bool on){
  batchMarking=true;columns.BeginUpdate();
  try{
   if(!on)marked.Clear();
   foreach(ListViewItem row in columns.Items)row.Checked=on;
  }finally{batchMarking=false;columns.EndUpdate();}
  if(signalMode==1&&!on)SetSignalMode(0);else UpdateSelection();
 }
 void ReadPoint(){
  if(clock.Data!=data||data==null)return;
  int i=clock.Index;
  reading.Text=(clock.Locked?"●  ":"")+(data.Mapping==null?data.Time+"  "+Data.Num(data.T[i]):data.StampAt(i)+"  ·  "+ShortNumber(data.T[i])+" s");
  seek.Value=(int)(10000.0*(i-clock.Span.Start)/Math.Max(1,clock.Span.End-clock.Span.Start));
  columns.BeginUpdate();
  foreach(ListViewItem row in columns.Items){
   double v=data.Y[row.Text][i];row.SubItems[1].Text=Data.Ok(v)?v.ToString("G7"):"—";
  }
  columns.EndUpdate();
 }
 Span ViewRange(){
  var visible=VisibleSamples();
  if(visible==null)throw new Exception("当前时间范围内无采样点，请调整缩放。");
  return visible;
 }
 Span VisibleSamples(){
  var phaseRange=Selected();
  int first=clock.Nearest(clock.Left),end=clock.Nearest(clock.Right);
  if(data.T[first]<clock.Left)first++;
  if(data.T[end]>clock.Right)end--;
  if(first>end)return null;
  return new Span{Name=phaseRange.Name,Start=first,End=end};
 }
 void Snapshot(){
  if(cards.Count==0)throw new Exception("请先添加视图");
  var file=SaveAs("联动视图","png");if(file==null)return;
  using(var img=new Bitmap(view.Width,view.Height)){
   view.DrawToBitmap(img,view.ClientRectangle);
   img.Save(file,System.Drawing.Imaging.ImageFormat.Png);
  }
 }
 void Statistics(){InspectRange(false);}
 void ResetZoom(){
  if(clock.Data==null)return;
  foreach(var card in cards.Values)if(card.Plot!=null)card.Plot.Reset();
  clock.Reset();clock.Locked=false;ReadPoint();
 }
 void StopPlay(){timer.Stop();elapsed.Stop();play.Text="播放";}
 void TogglePlay(){
  Need();if(timer.Enabled){StopPlay();return;}
  if(clock.Index>=clock.Span.End)clock.Track(clock.Span.Start);
  startAt=data.T[clock.Index];clock.Locked=true;
  elapsed.Restart();timer.Start();play.Text="暂停";
 }
 void Advance(double seconds){
  double moment=startAt+seconds*new[]{.25,.5,1,2,5,10}[speed.SelectedIndex];
  if(moment>clock.Right&&clock.Right<data.T[clock.Span.End])clock.Range(moment,moment+clock.Right-clock.Left);
  clock.Track(clock.Nearest(moment));
  if(moment>=data.T[clock.Span.End])StopPlay();
 }
 void BuildWindow(){
  FormBorderStyle=FormBorderStyle.None;
  Text=SignalLabInfo.Name+"   /   时序分析工作台";
  Font=new Font("Microsoft YaHei UI",10);
  AutoScaleMode=AutoScaleMode.Dpi;StartPosition=FormStartPosition.CenterScreen;
  Size=new Size(1370,880);MinimumSize=new Size(1080,730);Padding=Padding.Empty;
  BackColor=SignalLabStyle.Tint;ForeColor=SignalLabStyle.Ink;
  var left=new Panel{Dock=DockStyle.Left,Width=298};
  ConfigureSignals(left);
  var right=new Panel{Dock=DockStyle.Fill,Padding=new Padding(9,9,9,0)};
  var formulas=new Panel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Visible=false,BackColor=Color.FromArgb(228,237,247)};
  hint.Height=34;hint.Dock=DockStyle.Top;hint.Padding=new Padding(6,4,0,0);formulas.Controls.Add(hint);
  formulas.Controls.Add(Row(TextLabel("表达式"),Wide(expr,345),Btn("函数库",Browse),Btn("计算",Compute,true),Btn("撤销计算",Undo)));
  formulas.Controls.Add(Row(TextLabel("操作"),Wide(kind,142),TextLabel("新列名称"),Wide(name,175),TextLabel("参数"),Wide(arg,102)));
  showFormula=()=>formulas.Visible=true;hideFormula=()=>formulas.Visible=false;
  InitBoard();
  speed.Items.AddRange(new[]{"0.25×","0.5×","1×","2×","5×","10×"});speed.SelectedIndex=2;
  play=SignalLabStyle.Button("播放",()=>Guard(TogglePlay));play.Width=74;play.Height=32;
  timer.Tick+=(o,e)=>Advance(elapsed.Elapsed.TotalSeconds);
  FormClosed+=(o,e)=>timer.Dispose();
  speed.SelectedIndexChanged+=(o,e)=>{if(timer.Enabled){startAt=data.T[clock.Index];elapsed.Restart();}};
  seek.Scroll+=(o,e)=>{if(data==null)return;StopPlay();clock.Locked=true;clock.Track(clock.Span.Start+(int)Math.Round(seek.Value/10000.0*(clock.Span.End-clock.Span.Start)));};
  clock.Tracked+=ReadPoint;
  reading.Click+=(o,e)=>ToggleClock();
  var timeTip=new ToolTip();FormClosed+=(o,e)=>timeTip.Dispose();
  reading.MouseEnter+=(o,e)=>timeTip.SetToolTip(reading,data!=null&&data.Mapping!=null?"单击切换横轴的"+data.ClockLabel+"与相对秒数":"当前采样点");
  var player=Row(play,Wide(speed,76),Wide(seek,260),reading);player.Dock=DockStyle.Bottom;
  player.Resize+=(o,e)=>seek.Width=Math.Max(Px(100),player.ClientSize.Width-Px(data!=null&&data.Mapping!=null?565:470));
  var top=Navigation(()=>formulas.Visible=!formulas.Visible);
  right.Controls.Add(boardHost);right.Controls.Add(player);right.Controls.Add(formulas);
  phase.SelectedIndexChanged+=(o,e)=>{if(!changing)Guard(Preview);};
  signalPane=left;playerPane=player;left.Visible=false;player.Visible=false;
  left.VisibleChanged+=(o,e)=>Invalidate();
  var footer=new Panel{Dock=DockStyle.Bottom,Height=33,BackColor=Color.White,Padding=new Padding(14,0,15,0)};
  status.Dock=DockStyle.Fill;status.ForeColor=SignalLabStyle.Grey;status.AutoEllipsis=true;status.UseMnemonic=false;status.TextAlign=ContentAlignment.MiddleLeft;
  status.MouseEnter+=(o,e)=>timeTip.SetToolTip(status,data==null?"":data.TimeDetails());
  status.Font=new Font(Font.FontFamily,9);footer.Controls.Add(status);footer.Controls.Add(footerAction);
  footerAction.Click+=(o,e)=>Guard(()=>{if(data==null)FindAction();else if(focusMode)ToggleFocus();else Statistics();});
  Controls.Add(right);Controls.Add(left);Controls.Add(footer);Controls.Add(top);
  InitSaveControls(footer);
  status.Text="Ctrl + O 打开数据或工程      Ctrl + N 添加空白视图";
  AllowDrop=true;DragEnter+=(o,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  DragDrop+=(o,e)=>Guard(()=>LoadFile(((string[])e.Data.GetData(DataFormats.FileDrop))[0]));
  KeyPreview=true;
  KeyDown+=(o,e)=>{
   WorkspaceKeys(e);if(e.Handled)return;
   if(e.Control&&e.KeyCode==Keys.O){Guard(()=>LoadFile(Open(Openable).FirstOrDefault()));e.SuppressKeyPress=true;return;}
   if(e.KeyData==(Keys.Control|Keys.S)){Guard(()=>SaveProject(false));e.SuppressKeyPress=true;return;}
   if(e.KeyCode==Keys.Escape&&(clock.Placing||clock.Marking)){TogglePins();e.SuppressKeyPress=true;return;}
   if(e.KeyCode==Keys.Escape&&enlarged!=null){ToggleView(enlarged);e.SuppressKeyPress=true;return;}
   if(e.Control&&e.KeyCode==Keys.N){AddBlank();e.SuppressKeyPress=true;return;}
   if(ActiveControl is TextBoxBase||ActiveControl is ComboBox&&((ComboBox)ActiveControl).DroppedDown)return;
   if(e.KeyData==(Keys.Control|Keys.V)&&!search.ContainsFocus&&!expr.ContainsFocus&&!name.ContainsFocus&&!arg.ContainsFocus){
    Guard(PasteTable);e.SuppressKeyPress=true;return;
   }
   if(columns.Focused&&e.KeyData==Keys.Delete){
    if(columns.SelectedItems.Count>0)Guard(()=>DeleteSignals(SelectedSignals()));
    e.SuppressKeyPress=true;return;
   }
   if(columns.Focused&&e.KeyData==(Keys.Control|Keys.Z)&&signalHistory.Count>0){UndoSignals();e.SuppressKeyPress=true;return;}
   if(e.KeyData==(Keys.Control|Keys.Z)&&removedCharts.Count>0){RestoreChart();e.SuppressKeyPress=true;return;}
   if(data==null)return;
   if(e.KeyData==Keys.M){PinHere();e.SuppressKeyPress=true;}
   else if(e.KeyData==Keys.Delete&&clock.ActivePin!=null){clock.RemovePin(clock.ActivePin);e.SuppressKeyPress=true;}
   else if(e.KeyCode==Keys.Space){TogglePlay();e.SuppressKeyPress=true;}
   else if(e.KeyCode==Keys.Home){ResetZoom();e.SuppressKeyPress=true;}
   else if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right){
    StopPlay();clock.Locked=true;clock.Track(clock.Index+(e.KeyCode==Keys.Left?-1:1));e.SuppressKeyPress=true;
   }
  };
  Preview();
 }
 Action showFormula,hideFormula;
 void Insert(){
  if(columns.SelectedItems.Count==0)return;
  showFormula();expr.SelectedText="["+columns.SelectedItems[0].Text+"]";expr.Focus();
 }
 string[] Picked(){return Signals().Where(marked.Contains).ToArray();}
 PanelSpec Current(){
  Need();if(ActiveChart==null)throw new Exception("请先选择信号出图");
  return ActiveChart;
 }
 void AddTo(PanelSpec p,string[] keys){
  if(keys.Length==0)throw new Exception("请勾选信号");
  if(keys.Any(k=>!data.Y.ContainsKey(k)))throw new Exception("找不到信号。");
  SetViewColumns(p,p.Columns.Union(keys).ToArray());
  foreach(var key in keys)p.Hidden.Remove(key);
  RefreshCharts(plan.Charts.IndexOf(p));
 }
 void SetViewColumns(PanelSpec chart,string[] keys){
  if(chart.GeneratedFor!=null&&!keys.Contains(chart.GeneratedFor))chart.GeneratedFor=null;
  if(chart.SavedOrder!=null)chart.SavedOrder=chart.SavedOrder.Where(k=>!chart.Columns.Contains(k)||keys.Contains(k)).ToArray();
  if(chart.Title==ViewTitle(chart.Columns)||chart.Columns.Length==0&&chart.Title.StartsWith("空白视图")){
   string title=ViewTitle(keys);
   if(title!=chart.Title)chart.Title=UniqueTitle(title);
  }
  chart.Columns=keys;
 }
 void RemoveFromView(PanelSpec chart,string key){
  if(!chart.Columns.Contains(key))return;
  SetViewColumns(chart,chart.Columns.Where(s=>s!=key).ToArray());
  chart.Hidden.Remove(key);
  RefreshCharts(plan.Charts.IndexOf(chart));
  status.Text="已从当前视图移除「"+key+"」。可从左侧拖回，原始数据和其他视图已保留。";
 }
 void EditCurrent(){
  var chart=Current();
  if(chart.Columns.Length==0)PickFor(chart);
  else EditChart(chart);
 }
 void EditChart(PanelSpec chart){
  using(var dialog=new SignalLabForm{Text="曲线设置",StartPosition=FormStartPosition.CenterParent,Size=new Size(570,545),Font=Font,Padding=new Padding(14)}){
   var axis=Choice();axis.Items.Add("时间轴");axis.Items.AddRange(Signals());axis.SelectedIndex=chart.X==null?0:axis.Items.IndexOf(chart.X);
   var dots=new CheckBox{AutoSize=true,Text="散点图",Checked=chart.Dots,Margin=new Padding(10,9,0,0)};
   var label=new TextBox{Text=chart.Title};
   var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true};
   foreach(var s in chart.Columns)list.Items.Add(s,!chart.Hidden.Contains(s));
   var draft=chart.ForPreview();
   var footer=Row(Btn("颜色与线型",()=>{
    if(list.SelectedItem==null)return;string key=list.SelectedItem.ToString();
    StrokeEditor.EditCurve(dialog,draft,key,dots.Checked);
   }),Btn("从此视图移除",()=>{if(list.SelectedIndex>=0)list.Items.RemoveAt(list.SelectedIndex);}),
    Btn("应用",()=>{
     if(label.Text.Trim()==""||list.Items.Count>0&&list.CheckedItems.Count==0)throw new Exception("请填写图名，有曲线时请至少勾选一条。");
     chart.Title=label.Text.Trim();SetViewColumns(chart,list.Items.Cast<string>().ToArray());chart.Hidden=chart.Columns.Except(list.CheckedItems.Cast<string>()).ToList();
     chart.Dots=dots.Checked;chart.X=axis.SelectedIndex>0?axis.Text:null;chart.CopyLines(draft);chart.CopyLegend(draft);
     dialog.DialogResult=DialogResult.OK;
    },true));
   footer.Dock=DockStyle.Bottom;dialog.Controls.Add(list);dialog.Controls.Add(footer);
   dialog.Controls.Add(Row(TextLabel("勾选可见曲线，选中一行后可调整样式或从此视图移除")));
   dialog.Controls.Add(Row(TextLabel("横轴"),Wide(axis,270),dots));
   dialog.Controls.Add(Row(TextLabel("图名"),Wide(label,360)));
   if(dialog.ShowDialog(this)==DialogResult.OK)RefreshCharts(plan.Charts.IndexOf(chart));
  }
 }
 void ShowTable(){
  Need();
  using(var f=new SignalLabForm{Text="数据表   /   "+Selected().Name,Size=new Size(980,590),StartPosition=FormStartPosition.CenterParent,Font=Font}){
   var grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,VirtualMode=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=Color.White};
   var names=new[]{data.Time}.Concat(Signals()).ToArray();
   var arrays=names.Select(data.Get).ToArray();
   foreach(string key in names)grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=key,Width=145,SortMode=DataGridViewColumnSortMode.NotSortable});
   SignalLabStyle.Table(grid);
   int first=Selected().Start;
   int extra=data.Mapping==null?0:1;
   if(extra>0)grid.Columns.Insert(0,new DataGridViewTextBoxColumn{HeaderText=data.ClockLabel,Width=245,SortMode=DataGridViewColumnSortMode.NotSortable});
   grid.CellValueNeeded+=(o,e)=>e.Value=e.ColumnIndex<extra?data.StampAt(e.RowIndex+first):Data.Num(arrays[e.ColumnIndex-extra][e.RowIndex+first]);
   grid.RowCount=Selected().End-first+1;
   grid.Columns[0].Frozen=true;f.Controls.Add(grid);StopPlay();
   f.Shown+=(o,e)=>{grid.CurrentCell=grid[0,clock.Index-first];};
   grid.CellDoubleClick+=(o,e)=>{if(e.RowIndex>=0){clock.Locked=true;clock.Track(first+e.RowIndex);clock.Reset();f.Close();}};
   f.ShowDialog(this);
  }
 }
}
