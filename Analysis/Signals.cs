using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

partial class Data {
 // Removed columns stay available for replaying existing dependencies and restoring.
 // All new formulas, views, statistics and CSV exports use Y, the active columns.
 List<string> originalOrder=new List<string>();
 public Dictionary<string,double[]> Removed=new Dictionary<string,double[]>();
 public double[] Original(string name){return Removed.ContainsKey(name)?Removed[name]:Get(name);}
 public void RemoveSignals(IEnumerable<string> keys){
  originalOrder=Removed.Count==0?Y.Keys.ToList():originalOrder.Union(Y.Keys).ToList();
  foreach(var key in keys){
   if(key==Time||!Y.ContainsKey(key))continue;
   Removed.Add(key,Y[key]);Y.Remove(key);
  }
 }
 public void RestoreSignals(IEnumerable<string> keys){
  foreach(var key in keys){
   if(!Removed.ContainsKey(key))continue;
   Y.Add(key,Removed[key]);Removed.Remove(key);
  }
  Y=originalOrder.Where(Y.ContainsKey).Union(Y.Keys).ToDictionary(k=>k,k=>Y[k]);
 }
}

partial class MainForm {
 readonly Stack<string[]> signalHistory=new Stack<string[]>();
 string[] SelectedSignals(){return columns.SelectedItems.Cast<ListViewItem>().Select(item=>item.Text).ToArray();}
 void AddSignalCommands(ToolStripItemCollection items,Action<Action> onOpen){
  Divide(items);
  var single=Command(items,"删除选中信号",()=>DeleteSignals(SelectedSignals()),"Del");
  var multiple=Command(items,"删除勾选信号",()=>DeleteSignals(Picked()));
  var undo=Command(items,"撤销删除信号",UndoSignals);
  var restore=Command(items,"恢复已删信号…",ChooseRemoved);
  onOpen(()=>{
   single.Enabled=columns.SelectedItems.Count>0;
   multiple.Enabled=marked.Count>0;
   multiple.Text="删除勾选信号"+(marked.Count>0?"  ("+marked.Count+")":"");
   undo.Enabled=signalHistory.Count>0;
   restore.Enabled=data!=null&&data.Removed.Count>0;
  });
 }
 void ChooseRemoved(){
  Need();
  var deleted=data.Removed.Keys.ToArray();
  if(deleted.Length==0)return;
  ChooseItems("恢复信号    /    勾选要恢复的信号",deleted,new bool[deleted.Length],
   chosen=>RestoreSignals(deleted.Where((key,i)=>chosen[i]).ToArray()));
 }
 void UndoSignals(){
  while(signalHistory.Count>0){
   var keys=signalHistory.Pop().Where(data.Removed.ContainsKey).ToArray();
   if(keys.Length>0){RestoreSignals(keys);return;}
  }
 }
 void DeleteSignals(string[] keys){
  Need();
  keys=keys.Where(k=>k!=data.Time&&data.Y.ContainsKey(k)).Distinct().ToArray();
  if(keys.Length==0)return;
  data.RemoveSignals(keys);signalHistory.Push(keys);
  foreach(string key in keys)marked.Remove(key);
  RefreshSignals(keys,false);
  status.Text="已删除 "+keys.Length+" 个信号，原始文件未修改。右键信号区可撤销删除或选择恢复。";
 }
 void RestoreSignals(string[] keys){
  if(keys.Length==0)return;
  data.RestoreSignals(keys);
  var history=signalHistory.Reverse().Select(group=>group.Where(data.Removed.ContainsKey).ToArray()).Where(group=>group.Length>0).ToArray();
  signalHistory.Clear();foreach(var group in history)signalHistory.Push(group);
  RefreshSignals(keys,true);
  status.Text="已恢复 "+keys.Length+" 个信号。";
 }
 void RefreshSignals(string[] changed,bool restoring){
  StopPlay();
  plan.DeletedSignals=data.Removed.Keys.ToList();
  var names=new HashSet<string>(changed);
  foreach(var chart in plan.Charts.Concat(removedCharts.Select(entry=>entry.Item2))){
   if(restoring){
    if(chart.SavedOrder!=null){
     chart.Columns=chart.SavedOrder.Where(k=>chart.Columns.Contains(k)||names.Contains(k)).Union(chart.Columns).ToArray();
     if(!chart.SavedOrder.Any(data.Removed.ContainsKey))chart.SavedOrder=null;
    }
    if(chart.SavedX!=null&&names.Contains(chart.SavedX)){
     if(chart.X==null)chart.X=chart.SavedX;
     chart.SavedX=null;
    }
   }else{
    if(chart.Columns.Any(names.Contains)){
     chart.SavedOrder=(chart.SavedOrder??chart.Columns).Union(chart.Columns).ToArray();
     chart.Columns=chart.Columns.Where(k=>!names.Contains(k)).ToArray();
    }
    if(chart.X!=null&&names.Contains(chart.X)){chart.SavedX=chart.X;chart.X=null;}
   }
  }
  if(restoring)search.Clear();
  Filter();RefreshCharts(plan.Active);RefreshProbes();
 }
}
