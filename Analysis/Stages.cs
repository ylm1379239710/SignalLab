using System;
using System.Collections.Generic;
using System.Linq;

// Steps stay in dependency order for old templates and batch replay. Stage history
// contains only rule changes, so intervening calculations are never rolled back.
partial class Data {
 public Data PreviewChanges(List<Recipe> previous,List<Recipe> next){
  var result=new Data{ByRow=ByRow,T=T,Breaks=Breaks,Time=Time,Timing=Timing};
  result.Phases.AddRange(Phases.Where(p=>p.Rule==null));
  foreach(var pair in Y.Concat(Removed))if(!Inputs.ContainsKey(pair.Key))result.Y.Add(pair.Key,pair.Value);
  var old=previous.ToDictionary(r=>r.Name);
  var spans=Phases.Skip(1).ToLookup(s=>s.Rule);
  foreach(var step in next){
   Recipe original;
   bool reusable=old.TryGetValue(step.Name,out original)&&
    (original==step||step.NumbersOnly&&original.IsStage&&original.Expr==step.Expr&&original.Arg==step.Arg)&&
    Inputs[step.Name].All(k=>result.Y.ContainsKey(k)&&result.Y[k]==Original(k));
   if(!reusable){
    try{result.Apply(step);}
    catch(Exception e){throw new Exception("无法应用「"+step.Name+"」  "+e.Message,e);}
    continue;
   }
   result.Y.Add(step.Name,Original(step.Name));result.Inputs.Add(step.Name,Inputs[step.Name]);
   if(step.ActiveStage)result.Phases.AddRange(spans[step.Name]);
  }
  result.RemoveSignals(Removed.Keys);
  return result;
 }
}

partial class MainForm {
 sealed class RuleChange {
  public Recipe Before,After;
  public int Index;
  public RuleChange(Recipe before,Recipe after,int index){Before=before;After=after;Index=index;}
 }
 readonly Stack<RuleChange> stageUndo=new Stack<RuleChange>(),stageRedo=new Stack<RuleChange>();
 void ResetStageHistory(){
  stageUndo.Clear();stageRedo.Clear();
  for(int i=0;i<plan.Steps.Count;i++)if(plan.Steps[i].ActiveStage)
   stageUndo.Push(new RuleChange(null,plan.Steps[i],i));
 }
 string[] DependentSteps(string name){
  return plan.Steps.Where(r=>data.Inputs[r.Name].Contains(name)).Select(r=>r.Name).ToArray();
 }
 bool StageReferenced(string name){
  return data.Removed.ContainsKey(name)||DependentSteps(name).Length>0||plan.Charts.Concat(removedCharts.Select(x=>x.Item2))
   .Any(c=>c.Columns.Contains(name)||c.X==name);
 }
 void SaveStage(Recipe old,Recipe rule){
  Need();
  if(rule==null&&old==null)return;
  var change=new RuleChange(old,rule,old==null?plan.Steps.Count:plan.Steps.IndexOf(old));
  ChangeStage(change,false);
  stageUndo.Push(change);stageRedo.Clear();
 }
 void UndoStage(){MoveStageHistory(stageUndo,stageRedo,true);}
 void RedoStage(){MoveStageHistory(stageRedo,stageUndo,false);}
 void MoveStageHistory(Stack<RuleChange> from,Stack<RuleChange> to,bool backwards){
  if(from.Count==0)return;
  var change=from.Peek();
  ChangeStage(change,backwards);
  to.Push(from.Pop());
 }
 void ChangeStage(RuleChange change,bool backwards){
  var old=backwards?change.After:change.Before;
  var rule=backwards?change.Before:change.After;
  var next=plan.Steps.ToList();
  int slot=old==null?Math.Min(change.Index,next.Count):next.IndexOf(old);
  if(slot<0)throw new Exception("该分段已变更，请重新选择。");
  bool keep=old!=null&&StageReferenced(old.Name);
  if(old!=null)next.RemoveAt(slot);
  if(rule!=null){
   if(old!=null&&old.Name!=rule.Name&&keep)throw new Exception("此编号列已被计算或图表引用，请保留原名称。");
   int saved=next.FindIndex(r=>r.NumbersOnly&&r.Name==rule.Name&&r.Expr==rule.Expr&&r.Arg==rule.Arg&&r.Kind==rule.Kind);
   if(saved>=0){slot=saved;next.RemoveAt(saved);}
   if(next.Any(r=>r.Name==rule.Name))throw new Exception("名称已被使用，请换一个名称。");
   next.Insert(slot,rule);
  }else if(keep){
   next.Insert(slot,new Recipe{Kind=old.Kind,Name=old.Name,Expr=old.Expr,Arg=old.Arg,NumbersOnly=true});
  }
  var result=data.PreviewChanges(plan.Steps,next);
  var selected=Selected();
  if(rule!=null)selected=result.Phases.First(s=>s.Rule==rule.Name);
  InstallChanges(next,result,selected);
  string message=rule==null?"已移除分段「"+old.Name+"」":"已保存「"+rule.Name+"」   ·   "+result.Phases.Count(s=>s.Rule==rule.Name)+" 个区间";
  if(rule==null)message+=keep?"   ·   计算或图表仍在使用编号列，已保留该列":"   ·   其他计算和图表已保留";
  status.Text=message;
 }
 void InstallChanges(List<Recipe> next,Data result,Span selected){
  StopPlay();
  plan.Steps=next;
  data.Y=result.Y;data.Removed=result.Removed;plan.DeletedSignals=data.Removed.Keys.ToList();data.Inputs=result.Inputs;data.Phases=result.Phases;
  marked.RemoveWhere(n=>!data.Y.ContainsKey(n));
  changing=true;
  phase.BeginUpdate();
  try{
   phase.Items.Clear();phase.Items.AddRange(data.Phases.ToArray());
   phase.SelectedIndex=Math.Max(0,data.Phases.FindIndex(s=>s.Name==selected.Name&&s.Rule==selected.Rule));
   phase.Parent.Visible=phase.Items.Count>1;
  }finally{phase.EndUpdate();changing=false;}
  Filter();RefreshCharts(plan.Active);RefreshProbes();
 }
 void Undo(){
  Need();
  var step=plan.Steps.LastOrDefault(r=>!r.IsStage&&!data.Removed.ContainsKey(r.Name));
  if(step==null){status.Text="没有可撤销的计算。分段可从「任务分段」单独撤销。";return;}
  string removed=step.Name;
  var dependents=DependentSteps(removed);
  if(dependents.Length>0)throw new Exception("「"+string.Join("、",dependents)+"」仍引用「"+removed+"」。如需移除这条信号，请右键选择「删除选中信号」，保留已有结果。");
  var next=plan.Steps.Where(r=>r!=step).ToList();
  var result=data.PreviewChanges(plan.Steps,next);
  var current=ActiveChart;
  for(int i=plan.Charts.Count-1;i>=0;i--){
   var chart=plan.Charts[i];
   if(chart.X==removed)chart.X=null;
   if(chart.GeneratedFor==removed){plan.Charts.RemoveAt(i);continue;}
   if(!chart.Columns.Contains(removed))continue;
   chart.Columns=chart.Columns.Where(k=>k!=removed).ToArray();
   if(chart.Columns.Length==0){plan.Charts.RemoveAt(i);continue;}
   chart.Hidden.Remove(removed);chart.Colors.Remove(removed);chart.CurveStrokes.Remove(removed);chart.Legend.Names.Remove(removed);
  }
  plan.Active=plan.Charts.IndexOf(current);
  removedCharts.Clear();restoreChart.Visible=false;
  InstallChanges(next,result,Selected());
  status.Text="已撤销计算「"+removed+"」   ·   任务分段已保留";
 }
}
