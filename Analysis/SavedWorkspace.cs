using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// The manifest contains only editor state and references to immutable numeric columns.
// No file or formula named in it is opened or executed during recovery.
sealed class SavedWorkspace {
 public const int CurrentVersion=1;
 public int Version=CurrentVersion;
 public string File,Origin,Time,FallbackTime;
 public ProjectLink Project; // Only the local recovery snapshot may point to a file.
 public int Rows,EstimatedTimes;
 public int Calibrated;
 public bool NoCalendar;
 public long FirstBackstep;
 public List<int> RestartRows=new List<int>();
 public bool Utc,ByRow;
 public double Scale,SamplePeriod,AuxPeriod;
 public Template Plan;
 public List<Span> Phases;
 public string[] Order;
 public List<SavedColumn> Columns=new List<SavedColumn>();
 public int Phase,Index,Filter,Speed,Enlarged=-1;
 public int WindowWidth,WindowHeight;
 public bool Maximized,Locked,Focus;
 public double Left,Right,Scroll,ScrollX;
 public string Search,Probe,Signal;
 public string[] Marks;
 public int[] Pinned;
 public ViewLimits[] Limits;
 public string[][] Deleted;
 public PanelSpec[] Removed;
 public int[] Positions;
 public List<Recipe> OtherRules=new List<Recipe>();
 public int[][] Undo,Redo;
 public static JavaScriptSerializer Serializer(){
  return new JavaScriptSerializer{MaxJsonLength=32*1024*1024};
 }
 public void Validate(){
  if(Version!=CurrentVersion)throw new InvalidDataException("工作区版本与当前程序不兼容。");
  if(Plan==null||Plan.Charts==null||Plan.Steps==null||Plan.Cursors==null||Limits==null||
     Limits.Length!=Plan.Charts.Count||Enlarged>=Plan.Charts.Count||Rows<0||Columns==null||
     Columns.Select(c=>c.Name).Distinct().Count()!=Columns.Count)
   throw new InvalidDataException("工作区结构不完整。");
  if(Rows==0){
   if(Columns.Count!=0||Plan.Charts.Any(p=>p.Columns.Length!=0))throw new InvalidDataException("工作区没有数据。");
   return;
  }
  if(string.IsNullOrEmpty(File)||string.IsNullOrEmpty(Time)||Phases==null||Phase<0||Phase>=Phases.Count||
     Phases.Any(s=>s.Start<0||s.Start>s.End||s.End>=Rows)||Phases[0].Start!=0||Phases[0].End!=Rows-1||
     Pinned==null||Pinned.Length!=Plan.Cursors.Count||Pinned.Any(i=>i<0||i>=Rows)||
     !Data.Ok(Left)||!Data.Ok(Right)||Left>=Right||Marks==null||Filter<0||Filter>2||
     Removed==null||Positions==null||Positions.Length!=Removed.Length)
   throw new InvalidDataException("工作区范围或选区无效。");
  var names=new HashSet<string>(Columns.Select(c=>c.Name));
  var calculated=new HashSet<string>(Columns.Where(c=>c.Inputs!=null).Select(c=>c.Name));
  if(!names.Contains(Time)||Columns.Any(c=>c.Inputs!=null&&c.Inputs.Any(k=>!names.Contains(k)))||
     Plan.Steps.Any(r=>!calculated.Contains(r.Name)))
   throw new InvalidDataException("工作区缺少信号或计算依赖。");
  int count=Plan.Steps.Count+OtherRules.Count;
  if(Undo.Concat(Redo).Any(r=>r.Length!=3||r[0]<-1||r[0]>=count||r[1]<-1||r[1]>=count||r[2]<0))
   throw new InvalidDataException("分段记录不完整。");
 }
}
sealed class SavedColumn {
 public string Name,Id;
 public bool Removed;
 public string[] Inputs;
}
sealed class ViewLimits {
 public bool X,Y;
 public double Left,Right,Low,High;
}
partial class Scope {
 internal ViewLimits SaveLimits(){
  bool x=XY&&manualX&&Data.Ok(x0)&&Data.Ok(x1)&&x0<x1;
  bool y=manualY&&Data.Ok(y0)&&Data.Ok(y1)&&y0<y1;
  if(!x&&!y)return null;
  return new ViewLimits{X=x,Y=y,Left=x?x0:0,Right=x?x1:0,Low=y?y0:0,High=y?y1:0};
 }
 internal void LoadLimits(ViewLimits v){
  if(v==null)return;
  if(XY&&v.X&&v.Left<v.Right){x0=v.Left;x1=v.Right;manualX=true;}
  if(v.Y&&v.Low<v.High){y0=v.Low;y1=v.High;manualY=true;}
  RefreshLayer();
 }
}
partial class Data {
 internal string[] SignalOrder(){return originalOrder.ToArray();}
 internal static Data FromWorkspace(SavedWorkspace s,Func<string,int,double[]> read){
  var d=new Data{Timing=s.Plan.Timing??new TimelineOptions{Reset=0},NoCalendar=s.NoCalendar,Calibrated=s.Calibrated,AuxPeriod=s.AuxPeriod,Time=s.Time,ByRow=s.ByRow,Table=s.Plan.Table,InputCalendar=s.Plan.Calendar,InputScale=s.Scale,Phases=s.Phases,
   EstimatedTimes=s.EstimatedTimes,FirstBackstep=s.FirstBackstep,RestartRows=s.RestartRows??new List<int>(),FallbackTime=s.FallbackTime,SamplePeriod=s.SamplePeriod,
   Utc=s.Utc,Origin=decimal.Parse(s.Origin,CultureInfo.InvariantCulture),originalOrder=s.Order.ToList()};
  foreach(var col in s.Columns){
   var values=read(col.Id,s.Rows);
   (col.Removed?d.Removed:d.Y).Add(col.Name,values);
   if(col.Inputs!=null)d.Inputs.Add(col.Name,new HashSet<string>(col.Inputs));
  }
  d.T=d.Get(s.Time);
  for(int i=0;i<d.T.Length;i++)if(!Ok(d.T[i])||i>0&&d.T[i]<=d.T[i-1])
   throw new InvalidDataException("工作区时间轴无效。");
  if(d.ByRow)d.SamplePeriod=0;
  else if(!Ok(d.SamplePeriod)||d.SamplePeriod<=0||!Ok(1/d.SamplePeriod))d.SamplePeriod=DetectPeriod(d.T);
  if(d.RestartRows.Any(i=>i<=0||i>=d.T.Length))throw new InvalidDataException("工作区时间拼接位置无效。");
  d.MeasureGaps();
  if(d.Mapping!=null){d.StampAt(0);d.StampAt(d.T.Length-1);}
  for(int i=0;i<s.Pinned.Length;i++)s.Plan.Cursors[i].Time=d.T[s.Pinned[i]];
  Plot.ValidateCharts(d,s.Plan);
  return d;
 }
}

partial class MainForm {
 WorkspacePacket CaptureWorkspace(){
  var packet=new WorkspacePacket();
  packet.Json=SavedWorkspace.Serializer().Serialize(CollectWorkspace(packet,false));
  return packet;
 }
 SavedWorkspace CollectWorkspace(WorkspacePacket packet,bool portable){
  var bounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
  var s=new SavedWorkspace{File=portable?Path.GetFileName(path):path,Project=portable?null:project,Plan=plan,Enlarged=plan.Charts.IndexOf(enlarged),
   WindowWidth=bounds.Width,WindowHeight=bounds.Height,Maximized=WindowState==FormWindowState.Maximized,
   ScrollX=(double)boardAcross.Value/PageWidth,Scroll=(double)boardScroll.Value/PageHeight,Limits=plan.Charts.Select(p=>
    cards.ContainsKey(p)&&cards[p].Plot!=null?cards[p].Plot.SaveLimits():null).ToArray()};
  if(data!=null){
   plan.Cursors=PinSnapshot();plan.Calendar=data.InputCalendar;plan.Timing=data.Timing;
   s.Calibrated=data.Calibrated;s.AuxPeriod=data.AuxPeriod;s.NoCalendar=data.NoCalendar;
   s.Pinned=clock.Pins.Select(p=>p.Index).ToArray();
   s.Time=data.Time;s.ByRow=data.ByRow;s.EstimatedTimes=data.EstimatedTimes;s.FallbackTime=data.FallbackTime;s.Scale=data.InputScale;s.Rows=data.T.Length;s.Phases=data.Phases;
   s.SamplePeriod=data.SamplePeriod;s.FirstBackstep=data.FirstBackstep;s.RestartRows=data.RestartRows;
   s.Order=data.SignalOrder();s.Origin=data.Origin.ToString(CultureInfo.InvariantCulture);s.Utc=data.Utc;
   foreach(var c in data.Y.Concat(data.Removed)){
    string id=storage==null?standaloneIds.GetValue(c.Value,_=>Guid.NewGuid().ToString("N")):storage.ColumnId(c.Value);
    if(packet!=null)packet.Columns[id]=c.Value;
    s.Columns.Add(new SavedColumn{Name=c.Key,Id=id,Removed=data.Removed.ContainsKey(c.Key),
     Inputs=data.Inputs.ContainsKey(c.Key)?data.Inputs[c.Key].ToArray():null});
   }
   s.Phase=phase.SelectedIndex;s.Index=clock.Locked?clock.Index:clock.Span.Start;
   s.Left=clock.Left;s.Right=clock.Right;s.Locked=clock.Locked;s.Speed=speed.SelectedIndex;
   s.Focus=focusMode;s.Filter=signalMode;s.Search=search.Text;s.Probe=probeSignal.Text;
   s.Signal=SelectedSignals().FirstOrDefault();s.Marks=marked.ToArray();
   s.Deleted=signalHistory.ToArray();s.Removed=removedCharts.Select(r=>r.Item2).ToArray();
   s.Positions=removedCharts.Select(r=>r.Item1).ToArray();
   // Stage editing uses object identity, including old versions no longer in the plan.
   var ids=plan.Steps.Select((r,i)=>new{r,i}).ToDictionary(v=>v.r,v=>v.i);
   Func<Recipe,int> idOf=r=>{
    if(r==null)return -1;
    int index;
    if(!ids.TryGetValue(r,out index)){
     index=ids.Count;ids.Add(r,index);s.OtherRules.Add(r);
    }
    return index;
   };
   Func<RuleChange,int[]> change=c=>new[]{idOf(c.Before),idOf(c.After),c.Index};
   s.Undo=stageUndo.Select(change).ToArray();s.Redo=stageRedo.Select(change).ToArray();
  }
  // Serialize while controls and the plan are on the UI thread. Only completed numeric
  // arrays, which are never modified in place, go to the background writer.
  return s;
 }
 void InstallWorkspace(SavedWorkspace s,Data restored,bool restoreWindow=true){
  var work=Screen.FromControl(this).WorkingArea;
  if(restoreWindow&&s.WindowWidth>=MinimumSize.Width&&s.WindowHeight>=MinimumSize.Height){
   int w=Math.Min(s.WindowWidth,work.Width),h=Math.Min(s.WindowHeight,work.Height);
   Bounds=new Rectangle(work.Left+(work.Width-w)/2,work.Top+(work.Height-h)/2,w,h);
  }
  if(restoreWindow&&s.Maximized)WindowState=FormWindowState.Maximized;
  StopPlay();hideFormula();name.Clear();expr.Clear();project=s.Project;path=s.File;data=restored;plan=s.Plan;enlarged=null;
  if(data==null)RefreshCharts(plan.Active);
  else{
   RefreshLists();RestorePins(plan.Cursors);
   phase.SelectedIndex=s.Phase;
   clock.Range(s.Left,s.Right);clock.Locked=s.Locked;clock.Track(s.Index);
   speed.SelectedIndex=Math.Max(0,Math.Min(speed.Items.Count-1,s.Speed));
   marked.UnionWith(s.Marks.Where(data.Y.ContainsKey));search.Text=s.Search;SetSignalMode(s.Filter);
   var item=columns.Items.Cast<ListViewItem>().FirstOrDefault(row=>row.Text==s.Signal);
   if(item!=null){item.Selected=true;item.EnsureVisible();}
   if(s.Probe!=null&&probeSignal.Items.Contains(s.Probe))probeSignal.SelectedItem=s.Probe;
   var rules=plan.Steps.Concat(s.OtherRules).ToArray();
   Func<int[],RuleChange> resolve=v=>new RuleChange(v[0]<0?null:rules[v[0]],v[1]<0?null:rules[v[1]],v[2]);
   RestoreStack(stageUndo,s.Undo.Select(resolve).ToArray());RestoreStack(stageRedo,s.Redo.Select(resolve).ToArray());
   RestoreStack(signalHistory,s.Deleted);
   RestoreStack(removedCharts,s.Removed.Select((p,i)=>Tuple.Create(s.Positions[i],p)).ToArray());
   restoreChart.Visible=removedCharts.Count>0;
   if(s.Focus)ToggleFocus();
  }
  for(int i=0;i<plan.Charts.Count;i++){
   ViewCard card;
   if(cards.TryGetValue(plan.Charts[i],out card)&&card.Plot!=null)card.Plot.LoadLimits(s.Limits[i]);
  }
  if(s.Enlarged>=0&&cards.ContainsKey(plan.Charts[s.Enlarged]))ToggleView(plan.Charts[s.Enlarged]);
  if(boardAcross.Visible)boardAcross.Value=Math.Max(0,Math.Min(boardAcross.Maximum-boardAcross.LargeChange+1,(int)Math.Round(s.ScrollX*PageWidth)));
  if(boardScroll.Visible)boardScroll.Value=Math.Max(0,Math.Min(boardScroll.Maximum-boardScroll.LargeChange+1,(int)Math.Round(s.Scroll*PageHeight)));
 }
}
