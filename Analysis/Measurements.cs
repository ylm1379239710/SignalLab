using System;
using System.IO;
using System.Drawing;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class MainForm {
 readonly Panel measurements=new Panel{Dock=DockStyle.Bottom,Height=247,Visible=false};
 readonly ComboBox probeSignal=Choice();
 readonly ListView pinList=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,
  MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.None,ShowItemToolTips=true,HeaderStyle=ColumnHeaderStyle.Nonclickable};
 readonly Label difference=new Label{Dock=DockStyle.Bottom,Height=50,TextAlign=ContentAlignment.MiddleLeft,
  ForeColor=Ink,Padding=new Padding(7,0,0,0),BackColor=Color.FromArgb(239,246,255)};
 readonly ContextMenuStrip pinMenu=new ContextMenuStrip();
 Control Measurements(){
  var heading=new Panel{Dock=DockStyle.Top,Height=36};
  var more=new Button{Text="…",FlatStyle=FlatStyle.Flat,Dock=DockStyle.Right,Width=38,Cursor=Cursors.Hand};
  more.FlatAppearance.BorderSize=0;
  more.Click+=(o,e)=>clock.ShowPinMenu(more,new Point(0,more.Height),clock.ActivePin);
  heading.Controls.Add(new Label{Text="游标对比",ForeColor=Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=new Font(Font,FontStyle.Bold)});
  var analyze=new Button{Text="区间分析",ForeColor=Accent,Width=84,Dock=DockStyle.Right,Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat};
  analyze.FlatAppearance.BorderSize=0;analyze.Click+=(o,e)=>Guard(()=>InspectRange(true));
  heading.Controls.Add(analyze);heading.Controls.Add(more);
  clock.PinsChanged+=()=>analyze.Visible=clock.Pins.Count>=2;
  probeSignal.Dock=DockStyle.Top;probeSignal.DropDownWidth=320;
  pinList.Columns.Add("游标",72);pinList.Columns.Add("时间",85,HorizontalAlignment.Right);pinList.Columns.Add("数值",96,HorizontalAlignment.Right);
  measurements.Controls.Add(pinList);measurements.Controls.Add(difference);
  measurements.Controls.Add(probeSignal);measurements.Controls.Add(heading);
  pinList.MouseClick+=(o,e)=>{
   var row=pinList.GetItemAt(e.X,e.Y);if(row==null)return;
   var pin=(MeasurePin)row.Tag;
   clock.SelectPin(pin);
   if(e.Button==MouseButtons.Right)clock.ShowPinMenu(pinList,e.Location,pin);
  };
  pinList.MouseDoubleClick+=(o,e)=>{
   var row=pinList.GetItemAt(e.X,e.Y);
   if(row!=null&&e.Button==MouseButtons.Left)LocatePin((MeasurePin)row.Tag);
  };
  pinList.KeyUp+=(o,e)=>{
   if(pinList.SelectedItems.Count==0)return;
   var pin=(MeasurePin)pinList.SelectedItems[0].Tag;
   if(e.KeyCode==Keys.Enter)LocatePin(pin);
   else if(pin!=clock.ActivePin)clock.SelectPin(pin);
  };
  clock.PinRemoved=pin=>{
   foreach(var panel in plan.Charts.Concat(removedCharts.Select(t=>t.Item2))){
    panel.PinLabels.Remove(pin.Name);panel.Fonts.PinFonts.Remove(pin.Name);
   }
  };
  clock.InitializePin=pin=>{if(plan.Shared!=null)plan.Shared.Apply(pin);};
  clock.EditPin=EditPinCaption;clock.StopForNote=StopPlay;
  clock.ShowPinMenu=(owner,point,pin)=>{
   FillPinMenu(pinMenu.Items,pin);
   pinMenu.Show(owner,point);
  };
  FormClosed+=(o,e)=>pinMenu.Dispose();
  clock.PinsChanged+=RenderPins;
  probeSignal.SelectedIndexChanged+=(o,e)=>RenderPins();
  return measurements;
 }
 void ShowHints(){
  if(data==null)return;
  status.Text=clock.Marking?"单击曲线标注 X/Y 值，拖动标签调整位置。按 Esc 结束标点。":clock.Placing?"在图中单击可连续添加游标，拖动调整位置。按 Esc 结束放置，保留已添加的游标。":
   (data.TimeNote==""?"":data.TimeNote+"   ·   ")+Path.GetFileName(project==null?path:project.File)+"   ·   "+data.T.Length.ToString("N0")+" 行   ·   "+(data.Y.Count-1)+" 个信号"+
    (data.ByRow||data.SamplePeriod>0||data.T.Length<2?"":"   ·   平均 "+((data.T.Length-1)/(data.T.Last()-data.T[0])).ToString("G5")+" Hz")+
    (data.GapCount>0||data.EstimatedTimes>0||data.Restarts>0||data.FallbackTime!=null?"":focusMode?"       F11 或 Esc 退出专注模式":data.Mapping!=null?"       单击播放栏时间切换横轴显示":"       Ctrl + 单击标点     Shift + 单击放游标     双击 Y 轴改样式");
 }
 void TogglePins(){
  Need();StopPlay();clock.Placing=!clock.Placing&&!clock.Marking;clock.Marking=false;clock.NotifyPins();ShowHints();
 }
 void ToggleMarks(){
  Need();StopPlay();clock.Marking=!clock.Marking;clock.Placing=false;clock.NotifyPins();ShowHints();
 }
 void PinHere(){
  Need();StopPlay();clock.AddPin(clock.Index);
 }
 void LocatePin(MeasurePin pin){
  StopPlay();
  if(pin.Index<clock.Span.Start||pin.Index>clock.Span.End)phase.SelectedIndex=0;
  if(data.T[pin.Index]<clock.Left||data.T[pin.Index]>clock.Right)clock.Reset();
  clock.Locked=true;clock.Track(pin.Index);clock.SelectPin(pin);
 }
 internal static void ClearMenu(ToolStripItemCollection items){
  while(items.Count>0){var item=items[0];items.RemoveAt(0);item.Dispose();}
 }
 void FillPinMenu(ToolStripItemCollection items,MeasurePin pin){
  ClearMenu(items);
  Command(items,clock.Placing?"结束放置":"连续添加游标",TogglePins,clock.Placing?"Esc":null,data!=null);
  Command(items,"固定当前读数",PinHere,"M",data!=null);
  Command(items,clock.Marking?"结束标点":"连续标注 X/Y 值",ToggleMarks,clock.Marking?"Esc":null,data!=null);
  if(pin==null)return;
  Divide(items);
  Command(items,"游标样式与标注…",()=>EditPinCaption(pin));
  Command(items,"将当前样式应用到全部游标",()=>ApplyPinEverywhere(pin,ActiveChart==null?null:ActiveChart.Fonts.ForPin(pin.Name)));
  var chart=ActiveChart;
  if(chart!=null&&chart.PinLabels.ContainsKey(pin.Name))
   Command(items,"恢复标注自动位置",()=>{chart.PinLabels.Remove(pin.Name);clock.NotifyPins();});
  Command(items,"将 "+pin.Name+" 设为基准",()=>clock.SetReference(pin),null,clock.Reference!=pin);
  Command(items,"定位到 "+pin.Name,()=>LocatePin(pin));
  Command(items,"删除 "+pin.Name,()=>clock.RemovePin(pin),"Del");
  Divide(items);
  if(clock.Pins.Count>=2)Command(items,"两游标之间的统计…",()=>InspectRange(true));
  Command(items,"导出游标读数…",ExportPins);
  Command(items,"清空所有游标",()=>{clock.ClearPins();ShowHints();});
 }
 void RefreshProbes(){
  var selected=probeSignal.SelectedItem as string;
  probeSignal.BeginUpdate();probeSignal.Items.Clear();probeSignal.Items.AddRange(Signals());
  var chart=ActiveChart;
  if(selected==null||!probeSignal.Items.Contains(selected))
   selected=chart==null?null:chart.Columns.FirstOrDefault(k=>probeSignal.Items.Contains(k)&&!chart.Hidden.Contains(k));
  if(selected!=null)probeSignal.SelectedItem=selected;
  else if(probeSignal.Items.Count>0)probeSignal.SelectedIndex=0;
  probeSignal.EndUpdate();RenderPins();
 }
 static string ShortNumber(double value){return Data.Ok(value)?value.ToString("G7"):"—";}
 void RenderPins(){
  if(pinTool!=null){
   bool activeMode=clock.Placing||clock.Marking;
   pinTool.Text=clock.Marking?"结束标点":clock.Placing?"结束放置":"＋ 游标";
   pinTool.ForeColor=activeMode?SignalLabStyle.Navy:Color.White;
   pinTool.BackColor=activeMode?SignalLabStyle.Mint:SignalLabStyle.Navy;
  }
  var signal=probeSignal.SelectedItem as string;
  var active=clock.ActivePin;var origin=clock.Reference;
  measurements.Visible=active!=null&&signal!=null;
  if(active==null||signal==null||data!=clock.Data||!data.Y.ContainsKey(signal)){
   pinList.Items.Clear();return;
  }
  var y=data.Get(signal);
  bool relative=!data.ByRow&&Math.Abs(data.T[0])>1000000;
  string axis=data.ByRow?"序号":relative?"距起点 (秒)":"时间 (秒)";
  if(pinList.Columns[1].Text!=axis)pinList.Columns[1].Text=axis;
  double offset=relative?data.T[0]:0;
  pinList.BeginUpdate();
  try{
   while(pinList.Items.Count>clock.Pins.Count)pinList.Items.RemoveAt(pinList.Items.Count-1);
   for(int i=0;i<clock.Pins.Count;i++){
    var pin=clock.Pins[i];int index=pin.Index;
    var item=i<pinList.Items.Count?pinList.Items[i]:pinList.Items.Add(new ListViewItem(new[]{"","",""}){UseItemStyleForSubItems=false});
    bool outside=index<clock.Span.Start||index>clock.Span.End;
    item.Tag=pin;item.ForeColor=pin.ReadableInk;
    item.Text=pin.Name+(pin==origin?" 基准":"")+(outside?" *":"");
    item.SubItems[1].Text=ShortNumber(data.T[index]-offset);
    item.SubItems[2].Text=ShortNumber(y[index]);
    item.ToolTipText=pin.TagText+(data.Mapping==null?"":"    "+data.StampAt(index))+"    时间 "+Data.Num(data.T[index])+"   "+signal+" "+(Data.Ok(y[index])?Data.Num(y[index]):"—")+
     (outside?"   * 当前阶段外":"")+"   双击定位，右键操作";
    item.Selected=pin==active;
   }
   pinList.EnsureVisible(clock.Pins.IndexOf(active));
  }finally{pinList.EndUpdate();}
  if(clock.Pins.Count==1)difference.Text=clock.Placing?"继续单击图表，添加第二条游标":"Shift + 单击图表，添加第二条游标";
  else if(origin==active)difference.Text=origin.Name+" 为基准，点选另一条游标看差值";
  else difference.Text=active.Name+" − "+origin.Name+"     时间差   "+ShortNumber(clock.Delta(data.T))+
    (data.ByRow?" 点":" 秒")+"\r\n             数值差   "+ShortNumber(clock.Delta(y));
 }
 void ExportPins(){
  if(clock.Pins.Count==0)throw new Exception("先在图中放置游标。");
  var file=SaveAs("游标读数","csv");if(file!=null)File.WriteAllLines(file,PinRows(),Encoding.UTF8);
 }
 IEnumerable<string> PinRows(){
  string[] keys=Signals();
  var labels=new List<string>{"游标","基准游标",data.ByRow?"样本序号":"时间(秒)",data.ByRow?"点数差":"时间差(秒)"};
  if(data.Mapping!=null)labels.Add(data.ClockLabel);
  foreach(var key in keys){labels.Add(key);labels.Add("差值("+key+")");}
  yield return string.Join(",",labels.Select(s=>"\""+s.Replace("\"","\"\"")+"\""));
  int baseline=clock.Reference.Index;
  foreach(var pin in clock.Pins){
   int n=pin.Index;
   var cells=new List<string>{pin.Name,clock.Reference.Name,Data.Num(data.T[n]),Data.Num(data.T[n]-data.T[baseline])};
   if(data.Mapping!=null)cells.Add(data.StampAt(n));
   foreach(var key in keys){
    var y=data.Get(key);cells.Add(Data.Num(y[n]));cells.Add(Data.Num(y[n]-y[baseline]));
   }
   yield return string.Join(",",cells);
  }
 }
 List<CursorStamp> PinSnapshot(){
  return clock.Pins.Select(p=>new CursorStamp{Id=p.Id,Time=data.T[p.Index],Caption=p.Caption,HideTime=p.HideTime,
   HideName=p.HideName,Style=p.Style.Copy(),Reference=clock.Reference==p,Active=clock.ActivePin==p}).ToList();
 }
 void RestorePins(List<CursorStamp> stamps){
  clock.Pins.AddRange(MeasurePin.Resolve(data,stamps,(pin,stamp)=>{
   if(stamp.Reference)clock.Reference=pin;
   if(stamp.Active)clock.ActivePin=pin;
  }));
  // An unmatched template cursor must not donate its position to a new cursor with the same letter.
  var restored=new HashSet<string>(clock.Pins.Select(p=>p.Name));
  foreach(var chart in plan.Charts){
   foreach(var key in chart.PinLabels.Keys.Where(k=>!restored.Contains(k)).ToArray())chart.PinLabels.Remove(key);
   foreach(var key in chart.Fonts.PinFonts.Keys.Where(k=>!restored.Contains(k)).ToArray())chart.Fonts.PinFonts.Remove(key);
  }
  clock.Reference=clock.Reference??clock.Pins.FirstOrDefault();
  clock.ActivePin=clock.ActivePin??clock.Pins.LastOrDefault();
  clock.NotifyPins();
 }
}
