using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
 ToolStripDropDownButton stageMenu;
 void AddStageMenu(ToolStrip bar){
  stageMenu=MenuGroup(bar,"任务分段");
  var items=stageMenu.DropDownItems;
  var time=Command(items,"按时间划分…",()=>EditStage(null,true));
  var condition=Command(items,"按条件划分…",()=>EditStage(null,false));
  var pins=Command(items,"用两条游标划分…",()=>EditStage(null,true,PinRange()));
  Divide(items);
  var manage=Command(items,"管理分段…",ManageStages);
  var undo=Command(items,"撤销分段",UndoStage);
  var redo=Command(items,"重做分段",RedoStage);
  stageMenu.DropDownOpening+=(o,e)=>{
   time.Enabled=condition.Enabled=data!=null;
   pins.Enabled=clock.Pins.Count>1;
   manage.Enabled=plan.Steps.Any(r=>r.ActiveStage);
   undo.Enabled=stageUndo.Count>0;redo.Enabled=stageRedo.Count>0;
   undo.Text=UndoRuleText(stageUndo.Count>0?stageUndo.Peek():null,true);
   redo.Text=UndoRuleText(stageRedo.Count>0?stageRedo.Peek():null,false);
  };
 }
 static string UndoRuleText(RuleChange change,bool undo){
  string label=undo?"撤销":"重做";
  if(change==null)return label+"分段";
  string operation=change.Before==null?"新增":change.After==null?"删除":"修改";
  return label+operation+"分段「"+(change.After??change.Before).Name+"」";
 }
 Span PinRange(){
  if(clock.Pins.Count<2)throw new Exception("请先放置两条游标。");
  var first=clock.Reference;
  var second=clock.ActivePin!=first?clock.ActivePin:clock.Pins.Last(p=>p!=first);
  return new Span{Start=Math.Min(first.Index,second.Index),End=Math.Max(first.Index,second.Index)};
 }
 void EditStage(Recipe rule,bool time,Span range=null,Form owner=null){
  Need();StopPlay();
  var preferred=columns.SelectedItems.Cast<ListViewItem>().Select(item=>item.Text).Concat(Picked());
  var available=data.Y.Keys.AsEnumerable();
  if(rule!=null){
   var later=plan.Steps.SkipWhile(r=>r!=rule).Select(r=>r.Name).ToArray();
   available=available.Union(data.Inputs[rule.Name]).Except(later);
  }
  var keys=preferred.Concat(Signals()).Concat(new[]{data.Time}).Concat(available).Distinct().Intersect(available).ToArray();
  string[] consumers=rule==null?new string[0]:DependentSteps(rule.Name);
  bool referenced=rule!=null&&StageReferenced(rule.Name);
  var initial=range??(time&&rule==null?ViewRange():data.Phases[0]);
  using(var dlg=new StageDialog(data,keys,initial,time,rule,referenced,consumers)){
   dlg.SaveRule=next=>SaveStage(rule,next);
   dlg.ShowDialog(owner??this);
  }
 }
 void ManageStages(){
  Need();StopPlay();
  using(var dialog=new SignalLabForm{Text="管理任务分段",Font=Font,BackColor=Color.White,ForeColor=Ink,
   Size=new Size(865,465),MinimumSize=new Size(730,380),StartPosition=FormStartPosition.CenterParent,Padding=new Padding(15)}){
   var grid=StageDialog.Grid();
   foreach(string field in new[]{"规则名称","方式","划分依据","区间数","最短持续"})grid.Columns.Add(field,field);
   grid.Columns[0].FillWeight=120;grid.Columns[1].FillWeight=78;grid.Columns[2].FillWeight=215;
   grid.Columns[3].FillWeight=60;grid.Columns[4].FillWeight=85;
   var info=new Label{Dock=DockStyle.Top,Height=37,Text="每行是一条分段规则。修改或删除规则会影响它划出的所有区间。"};
   var note=new Label{Dock=DockStyle.Bottom,Height=47,ForeColor=Color.SlateGray,TextAlign=ContentAlignment.MiddleLeft};
   Func<Recipe> current=()=>grid.CurrentRow==null?null:grid.CurrentRow.Tag as Recipe;
   Action describe=()=>{
    var r=current();if(r==null)return;
    note.Text=StageReferenced(r.Name)?"「"+r.Name+"」编号列已被计算或图表使用。删除分段时会保留这列和计算结果。":
     "删除此分段会同时移除未被引用的编号列，其他计算不变。";
   };
   Action reload=()=>{
    var position=grid.CurrentRow==null?0:grid.CurrentRow.Index;
    grid.Rows.Clear();
    foreach(var r in plan.Steps.Where(s=>s.ActiveStage)){
     string expression=StageDialog.Description(r);
     int i=grid.Rows.Add(r.Name,r.Kind,expression,data.Phases.Count(s=>s.Rule==r.Name),r.Arg==0?"—":Data.Num(r.Arg)+(data.ByRow?" 点":" 秒"));
     grid.Rows[i].Tag=r;
     grid.Rows[i].Cells[2].ToolTipText=expression;
    }
    if(grid.Rows.Count>0){grid.CurrentCell=grid[0,Math.Min(position,grid.Rows.Count-1)];describe();}
    else note.Text="所有分段已移除。可在「任务分段」菜单中撤销。";
   };
   grid.SelectionChanged+=(o,e)=>describe();
   Action edit=()=>{var r=current();if(r!=null){EditStage(r,r.Kind=="时间分段",null,dialog);reload();}};
   grid.CellDoubleClick+=(o,e)=>{if(e.RowIndex>=0)Guard(edit);};
   var footer=Row(Btn("修改规则",edit,true),Btn("删除分段",()=>{
    var r=current();if(r!=null){SaveStage(r,null);reload();}
   }),Btn("撤销分段",()=>{UndoStage();reload();}),Btn("关闭",dialog.Close));
   footer.Dock=DockStyle.Bottom;
   dialog.Controls.Add(grid);dialog.Controls.Add(note);dialog.Controls.Add(info);dialog.Controls.Add(footer);
   reload();dialog.ShowDialog(this);
  }
 }
}
