using System;
using System.Drawing;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class StageDialog:SignalLabForm {
 static readonly string[] operators={"=",">",">=","<","<=","<>"};
 static readonly Regex period=new Regex(@"^\s*t\s*>=\s*([^\s&]+)\s*&&\s*t\s*<=\s*(\S+)\s*$");
 static readonly Regex comparison=new Regex(@"^\s*\[([^\]]+)\]\s*(>=|<=|<>|==|!=|=|>|<)\s*(.+?)\s*$");
 readonly Data source;
 readonly string[] keys;
 readonly TextBox title=new TextBox{Width=255},start=new TextBox{Width=160},end=new TextBox{Width=160},
  minimum=new TextBox{Width=108},custom=new TextBox{Width=341,Height=89,Multiline=true,ScrollBars=ScrollBars.Vertical};
 readonly RadioButton[] modes=new RadioButton[3];
 readonly List<Control> timeFields=new List<Control>(),customFields=new List<Control>(),ruleFields=new List<Control>();
 Control durationLine,countLine,ruleHeader;
 int selectedMode;
 readonly ComboBox join=Choice(new[]{"同时满足","任一满足"},133);
 readonly ComboBox count=Choice(Enumerable.Range(1,10).Select(i=>i.ToString()).ToArray(),86);
 readonly FlowLayoutPanel fields=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
 readonly Label status=new Label{Dock=DockStyle.Bottom,Height=60,TextAlign=ContentAlignment.MiddleLeft};
 readonly DataGridView intervals=Grid();
 readonly Timer delay=new Timer{Interval=290};
 readonly List<ComboBox[]> tests=new List<ComboBox[]>();
 readonly string unit;
 bool building;
 public Action<Recipe> SaveRule;
 static ComboBox Choice(string[] values,int width){
  var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=width,DropDownWidth=Math.Max(width,155)};
  box.Items.AddRange(values);box.SelectedIndex=0;return box;
 }
 internal static DataGridView Grid(){
  var grid=new DataGridView{ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
   Dock=DockStyle.Fill,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
   SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false};
  SignalLabStyle.Table(grid);return grid;
 }
 static double Number(string text){
  double v;if(!double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out v)||!Data.Ok(v))
   throw new Exception("请输入有效数字，小数点用英文句点。");
  return v;
 }
 public static Recipe Timed(string name,double from,double to){
  if(from>to)throw new Exception("开始时间不能晚于结束时间。");
  return new Recipe{Name=name,Kind="时间分段",Expr="t>="+Data.Num(from)+" && t<="+Data.Num(to)};
 }
 public static string Description(Recipe r){
  var m=period.Match(r.Expr);return m.Success?m.Groups[1].Value+"  至  "+m.Groups[2].Value:r.Expr;
 }
 static FlowLayoutPanel Line(string label,params Control[] controls){
  var line=new FlowLayoutPanel{Width=363,Height=Math.Max(42,controls.Max(c=>c.Height)+10),WrapContents=false,Margin=Padding.Empty};
  if(label!="")line.Controls.Add(new Label{Text=label,Width=87,Height=28,TextAlign=ContentAlignment.MiddleLeft});
  line.Controls.AddRange(controls);return line;
 }
 static Button MakeButton(string text,Action click,bool primary=false){
  var button=SignalLabStyle.Button(text,click,primary);button.Width=99;return button;
 }
 public StageDialog(Data data,string[] signals,Span range,bool byTime,Recipe old,bool referenced,string[] consumers){
  building=true;source=data;keys=signals;unit=data.ByRow?"点":"秒";
  Text=old==null?"新增任务分段":"修改任务分段";
  Font=new Font("Microsoft YaHei UI",10);AutoScaleMode=AutoScaleMode.Dpi;
  BackColor=Color.White;ForeColor=SignalLabStyle.Ink;StartPosition=FormStartPosition.CenterParent;
  ClientSize=new Size(907,499);MinimumSize=new Size(834,440);Padding=new Padding(17);
  var left=new Panel{Dock=DockStyle.Left,Width=393};
  left.Controls.Add(fields);
  left.Controls.Add(SetupPanel());
  var right=new Panel{Dock=DockStyle.Fill,Padding=new Padding(13),BackColor=SignalLabStyle.Tint};
  right.Controls.Add(intervals);
  right.Controls.Add(new Label{Dock=DockStyle.Top,Height=34,Font=new Font(Font,FontStyle.Bold),Text="区间预览  ·  "+unit});
  foreach(string field in new[]{"编号","开始","结束","持续","样本数"})intervals.Columns.Add(field,field);
  intervals.Columns[0].FillWeight=65;
  foreach(DataGridViewColumn col in intervals.Columns)col.SortMode=DataGridViewColumnSortMode.NotSortable;
  var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};
  var save=MakeButton("保存分段",Submit,true);
  var cancel=MakeButton("取消",Close);CancelButton=cancel;
  footer.Controls.AddRange(new Control[]{save,MakeButton("刷新预览",Preview),cancel});
  Controls.Add(right);Controls.Add(left);Controls.Add(status);Controls.Add(footer);
  string name="阶段";for(int i=2;data.Y.ContainsKey(name)||data.Removed.ContainsKey(name);i++)name="阶段 "+i;
  title.Text=old==null?name:old.Name;title.ReadOnly=referenced;
  start.Text=Data.Num(data.T[range.Start]);end.Text=Data.Num(data.T[range.End]);
  minimum.Text=old==null?"0":Data.Num(old.Arg);
  selectedMode=byTime?0:1;
  if(old!=null){
   custom.Text=old.Expr;
   var m=period.Match(old.Expr);
   if(byTime&&m.Success){start.Text=m.Groups[1].Value;end.Text=m.Groups[2].Value;}
   else if(byTime||!LoadRules(old.Expr))selectedMode=2;
  }
  if(referenced)right.Controls.Add(new Label{Dock=DockStyle.Bottom,Height=53,TextAlign=ContentAlignment.MiddleLeft,
   ForeColor=Color.FromArgb(158,81,18),Text=consumers.Length>0?"保存后会同步重算引用编号的列，包括 "+string.Join("、",consumers.Take(3)):"图表正在使用编号列，名称已锁定。"});
  foreach(var c in new Control[]{title,start,end,minimum,custom,join})c.TextChanged+=(o,e)=>Queue();
  CreateFields();
  count.SelectedIndexChanged+=(o,e)=>UpdateMode();
  delay.Tick+=(o,e)=>Preview();
  Disposed+=(o,e)=>delay.Dispose();
  building=false;modes[selectedMode].Checked=true;
 }
 Control SetupPanel(){
  // Keep the mode switch above the scrolling list, even with ten rules.
  var panel=new Panel{Dock=DockStyle.Top,Height=102};
  var tabs=new FlowLayoutPanel{Location=new Point(3,44),Size=new Size(348,39),WrapContents=false,BackColor=SignalLabStyle.Tint,
   AccessibleName="划分方式",Padding=new Padding(2)};
  var names=new[]{"按时间","按条件","自定义条件"};
  for(int i=0;i<names.Length;i++){
   int index=i;
   var tab=modes[i]=new RadioButton{Appearance=Appearance.Button,Text=names[i],Width=i==2?116:114,Height=35,
    Margin=Padding.Empty,FlatStyle=FlatStyle.Flat,TextAlign=ContentAlignment.MiddleCenter,Cursor=Cursors.Hand,
    UseVisualStyleBackColor=false,BackColor=SignalLabStyle.Tint};
   tab.FlatAppearance.BorderSize=0;tab.FlatAppearance.CheckedBackColor=SignalLabStyle.Blue;
   tab.CheckedChanged+=(o,e)=>{
    if(!tab.Checked)return;
    selectedMode=index;UpdateMode();
   };
   tabs.Controls.Add(tab);
  }
  panel.Controls.Add(Line("阶段名称",title));panel.Controls.Add(tabs);
  return panel;
 }
 ComboBox[] AddRule(){
  var lhs=Choice(keys,141);lhs.DropDownWidth=300;
  lhs.SelectedIndex=Math.Min(tests.Count,keys.Length-1);
  var op=Choice(operators,64);op.SelectedIndex=1;
  var rhs=new ComboBox{Text="0",Width=125,DropDownWidth=300};rhs.Items.AddRange(keys);
  var row=new[]{lhs,op,rhs};
  foreach(var c in row)c.TextChanged+=(o,e)=>Queue();
  tests.Add(row);return row;
 }
 bool LoadRules(string expression){
  bool any=expression.Contains("||");
  var parts=expression.Split(new[]{any?"||":"&&"},StringSplitOptions.None);
  if(parts.Length>10)return false;
  foreach(var part in parts){
   var m=comparison.Match(part);
   if(!m.Success||!keys.Contains(m.Groups[1].Value))return false;
   var row=AddRule();row[0].SelectedItem=m.Groups[1].Value;
   row[1].SelectedItem=m.Groups[2].Value.Replace("==","=").Replace("!=","<>");
   string rhs=m.Groups[3].Value;
   if(rhs.StartsWith("[")&&rhs.EndsWith("]")&&keys.Contains(rhs.Substring(1,rhs.Length-2)))row[2].SelectedItem=rhs.Substring(1,rhs.Length-2);
   else{
    double n;if(!double.TryParse(rhs,NumberStyles.Float,CultureInfo.InvariantCulture,out n))return false;
    row[2].Text=rhs;
   }
  }
  join.SelectedIndex=any?1:0;count.SelectedIndex=parts.Length-1;return true;
 }
 Label UnitLabel(){return new Label{Text=unit,Height=28,Width=52,ForeColor=SignalLabStyle.Grey,TextAlign=ContentAlignment.MiddleLeft};}
 void CreateFields(){
  timeFields.Add(Line("开始时间",start,UnitLabel()));
  timeFields.Add(Line("结束时间",end,UnitLabel()));
  fields.Controls.AddRange(timeFields.ToArray());
  fields.Controls.Add(durationLine=Line("最短持续",minimum,UnitLabel()));
  fields.Controls.Add(countLine=Line("条件个数",count,join));
  fields.Controls.Add(ruleHeader=Line("",new Label{Text="信号",ForeColor=SignalLabStyle.Grey,Width=141},
   new Label{Text="比较",ForeColor=SignalLabStyle.Grey,Width=64},new Label{Text="数值或信号",ForeColor=SignalLabStyle.Grey,Width=125}));
  ruleHeader.Height=30;
  while(tests.Count<count.Items.Count)AddRule();
  foreach(var row in tests)ruleFields.Add(Line("",row));
  fields.Controls.AddRange(ruleFields.ToArray());
  customFields.Add(Line("",new Label{UseMnemonic=false,Text="示例    [速度] > 3 && [高度] >= 10",Width=350,ForeColor=SignalLabStyle.Grey}));
  customFields.Add(Line("",custom));
  fields.Controls.AddRange(customFields.ToArray());
 }
 void UpdateMode(){
  // Reparenting a live ComboBox inside a selection event can interrupt the
  // native dropdown. Only change visibility, retaining edits in every mode.
  fields.SuspendLayout();
  try{
   fields.AutoScrollPosition=Point.Empty;
   for(int i=0;i<modes.Length;i++){
    var tab=modes[i];bool active=selectedMode==i;
    tab.ForeColor=active?Color.White:SignalLabStyle.Ink;
    tab.FlatAppearance.MouseOverBackColor=tab.FlatAppearance.MouseDownBackColor=active?SignalLabStyle.Blue:SignalLabStyle.Wash;
    tab.BackColor=active?SignalLabStyle.Blue:SignalLabStyle.Tint;
   }
   foreach(var c in timeFields)c.Visible=selectedMode==0;
   durationLine.Visible=selectedMode!=0;
   countLine.Visible=ruleHeader.Visible=selectedMode==1;
   for(int i=0;i<ruleFields.Count;i++)ruleFields[i].Visible=selectedMode==1&&i<=count.SelectedIndex;
   foreach(var c in customFields)c.Visible=selectedMode==2;
  }finally{fields.ResumeLayout(true);}
  Queue();
 }
 Recipe Build(){
  string name=title.Text.Trim();
  if(name==""||name.Contains("]"))throw new Exception("请填写有效的阶段名称。");
  if(selectedMode==0)return Timed(name,Number(start.Text),Number(end.Text));
  double duration=Number(minimum.Text);if(duration<0)throw new Exception("最短持续时间不能为负。");
  string expression=custom.Text.Trim();
  if(selectedMode==1){
   var conditions=tests.Take(count.SelectedIndex+1).Select(row=>
    "["+row[0].Text+"]"+row[1].Text+(row[2].SelectedIndex>=0?"["+row[2].Text+"]":Data.Num(Number(row[2].Text))));
   expression=string.Join(join.SelectedIndex==0?" && ":" || ",conditions);
  }
  return new Recipe{Name=name,Kind="条件分段",Arg=duration,Expr=expression};
 }
 void Queue(){
  if(building)return;
  delay.Stop();intervals.Rows.Clear();status.ForeColor=Color.SlateGray;
  if(source.T.Length<=200000){status.Text="正在更新区间预览…";delay.Start();}
  else status.Text="大文件可点击「刷新预览」查看分段。";
 }
 void Fail(Exception e){status.ForeColor=Color.Firebrick;status.Text=e.Message;}
 void Preview(){
  delay.Stop();intervals.Rows.Clear();
  try{
   var rule=Build();
   var sample=new Data{T=source.T,Timing=source.Timing,Breaks=source.Breaks,Time=source.Time,Y=keys.ToDictionary(k=>k,k=>source.Original(k))};
   sample.Apply(rule);
   foreach(var s in sample.Phases.Take(300))intervals.Rows.Add(intervals.Rows.Count+1,Data.Num(source.T[s.Start]),Data.Num(source.T[s.End]),
    (source.T[s.End]-source.T[s.Start]).ToString("G8"),s.End-s.Start+1);
   status.ForeColor=SignalLabStyle.Teal;
   status.Text="共 "+sample.Phases.Count+" 个连续区间"+(sample.Phases.Count>300?"，仅预览前 300 个":"")+"。保存后可单独撤销分段。";
  }catch(Exception e){Fail(e);}
 }
 void Submit(){
  delay.Stop();
  try{var next=Build();SaveRule(next);DialogResult=DialogResult.OK;}
  catch(Exception e){Fail(e);}
 }
}
