using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

partial class Processing : SignalLabForm {
 internal class Operation {
  public string Id,Group,Description,Title;
  public bool Excel;
  public override string ToString(){return Title;}
 }
 readonly List<Operation> catalog;
 readonly Data source;
 readonly string[] signals;
 readonly string unit;
 readonly Span range;
 readonly ComboBox group=Drop();
 readonly TextBox search=new TextBox(),output=new TextBox();
 readonly ListBox menu=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None,HorizontalScrollbar=true};
 readonly Label heading=new Label(),detail=new Label(),summary=new Label(),feedback=new Label(),count=new Label();
 readonly Panel fields=new Panel{AutoScroll=true,Dock=DockStyle.Fill};
 readonly Panel preview=new Panel{Dock=DockStyle.Fill};
 readonly DataGridView table=new DataGridView();
 readonly Timer delay=new Timer{Interval=300};
 readonly CheckBox compare=new CheckBox{Text="对照原始信号",AutoSize=true};
 readonly ComboBox destination=Drop();
 readonly Button apply;
 readonly Control outputRow;
 readonly List<ComboBox> inputs=new List<ComboBox>();
 Operation current;
 Func<Recipe> build;
 Func<Dictionary<string,double>> report;
 Recipe ready;
 Dictionary<string,double> metrics;
 Data scratch;
 bool loading;
 public Recipe Result;
 public int Destination;
 public string CompareSignal;
 static readonly Color Ink=SignalLabStyle.Ink,Blue=SignalLabStyle.Blue,Pale=SignalLabStyle.Tint,Sub=SignalLabStyle.Grey;
 static ComboBox Drop(){return new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,IntegralHeight=false,DropDownHeight=300};}
 static Button ButtonFor(string caption,Action action,bool primary=false){
  var button=new Button{AutoSize=true,Text=caption,Padding=new Padding(8,4,8,4)};
  SignalLabStyle.StyleButton(button,primary);
  button.Click+=(o,e)=>action();return button;
 }
 static Label Caption(string s,int w){return new Label{Text=s,Width=w,Height=30,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};}
 static FlowLayoutPanel Line(params Control[] controls){
  var line=new FlowLayoutPanel{Height=43,Dock=DockStyle.Top,WrapContents=false};
  foreach(var c in controls){
   if(!(c is Button))c.Margin=new Padding(3,6,3,2);
   line.Controls.Add(c);
  }
  return line;
 }
 static void AddTop(Control host,Control child,int height){
  child.Height=height;child.Dock=DockStyle.Top;host.Controls.Add(child);
 }
 internal static List<Operation> Operations(){
  var catalog=new List<Operation>();
  RegisterControls((category,name,hint)=>catalog.Add(new Operation{Id=name,Title=name,Group=category,Description=hint}));
  foreach(var row in Library.Entries()){
   string id=row[2].Split('(')[0];
   string description=id=="INDEX"?"按行号取值，首行为 1":id=="ROUND"?"四舍五入到指定小数位":row[1];
   string title=id=="SWITCH"?"状态映射":id=="IF"?"条件选择":id=="IFS"?"多条件选择":description.Split('，')[0];
   catalog.Add(new Operation{Id=id,Group="Excel · "+row[0],Excel=true,Title=id+"    "+title,Description=description});
  }
  return catalog;
 }
 public Processing(Data data,string[] preferred,Span selection,bool byRow,string start=null){
  source=data;range=selection;unit=byRow?"点":"秒";
  signals=preferred.Concat(data.Y.Keys.Where(k=>k!=data.Time)).Concat(new[]{data.Time}).Distinct().ToArray();
  catalog=Operations();
  Text="数据处理    /    "+SignalLabInfo.Name;
  Font=new Font("Microsoft YaHei UI",10);AutoScaleMode=AutoScaleMode.Dpi;StartPosition=FormStartPosition.CenterParent;
  ForeColor=Ink;BackColor=Color.White;MinimumSize=new Size(1030,600);
  ClientSize=new Size(Math.Min(1210,Screen.PrimaryScreen.WorkingArea.Width-42),Math.Min(700,Screen.PrimaryScreen.WorkingArea.Height-72));

  var side=new Panel{Dock=DockStyle.Left,Width=246,Padding=new Padding(14,16,14,8),BackColor=Pale};
  menu.ItemHeight=36;menu.DrawMode=DrawMode.OwnerDrawFixed;
  menu.DrawItem+=(o,e)=>{
   if(e.Index<0||e.Index>=menu.Items.Count)return;
   bool active=(e.State&DrawItemState.Selected)!=0;
   using(var brush=new SolidBrush(active?Color.FromArgb(218,235,253):Color.White))e.Graphics.FillRectangle(brush,e.Bounds);
   if(active)using(var brush=new SolidBrush(Blue))e.Graphics.FillRectangle(brush,0,e.Bounds.Y,3,e.Bounds.Height);
   var rect=Rectangle.Inflate(e.Bounds,-9,0);
   TextRenderer.DrawText(e.Graphics,menu.Items[e.Index].ToString(),Font,rect,active?Blue:Ink,
    TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
  };
  group.Items.AddRange(new[]{"全部工具","控制与信号","Excel 函数"});
  group.Items.AddRange(catalog.Select(x=>x.Group).Distinct().ToArray());
  group.SelectedIndex=start=="SWITCH"?2:0;
  side.Controls.Add(menu);
  count.ForeColor=Sub;count.TextAlign=ContentAlignment.MiddleLeft;
  AddTop(side,count,34);AddTop(side,group,32);
  var searchBox=new Panel{Padding=new Padding(0,0,0,6)};search.Dock=DockStyle.Fill;searchBox.Controls.Add(search);
  AddTop(side,searchBox,36);
  AddTop(side,Caption("搜索名称、用途或 Excel 函数",220),35);

  var center=new Panel{Dock=DockStyle.Left,Width=451,Padding=new Padding(19,15,12,10)};
  center.Controls.Add(fields);
  heading.Font=new Font(Font.FontFamily,15,FontStyle.Bold);heading.TextAlign=ContentAlignment.MiddleLeft;
  detail.ForeColor=Sub;detail.Padding=new Padding(0,5,0,0);
  AddTop(center,detail,62);AddTop(center,heading,41);
  var right=new Panel{Dock=DockStyle.Fill,BackColor=Pale,Padding=new Padding(15,17,15,10)};
  var previewHead=new FlowLayoutPanel{Height=40,Dock=DockStyle.Top};
  previewHead.Controls.Add(Caption("结果预览",100));previewHead.Controls.Add(compare);
  compare.Margin=new Padding(8,7,0,0);
  compare.CheckedChanged+=(o,e)=>Queue();
  summary.ForeColor=Sub;summary.Dock=DockStyle.Bottom;summary.Height=66;summary.TextAlign=ContentAlignment.MiddleLeft;
  table.Dock=DockStyle.Bottom;table.Height=190;table.BackgroundColor=Color.White;table.BorderStyle=BorderStyle.None;
  table.AllowUserToAddRows=table.AllowUserToDeleteRows=table.RowHeadersVisible=false;table.ReadOnly=true;
  SignalLabStyle.Table(table);
  table.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;table.RowTemplate.Height=26;table.ColumnHeadersHeight=30;
  table.ClipboardCopyMode=DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText;
  right.Controls.Add(preview);right.Controls.Add(table);right.Controls.Add(summary);right.Controls.Add(previewHead);

  var footer=new Panel{Dock=DockStyle.Bottom,Height=99,BackColor=Color.White,Padding=new Padding(15,5,15,9)};
  feedback.Dock=DockStyle.Top;feedback.Height=33;feedback.TextAlign=ContentAlignment.MiddleLeft;
  output.Width=199;output.TextChanged+=(o,e)=>Queue();
  destination.Items.AddRange(new[]{"新建图表","叠加到当前图","仅添加数据列"});destination.Width=147;destination.SelectedIndex=0;
  outputRow=Line(Caption("新列名",59),output,Caption("应用后",58),destination);
  outputRow.Dock=DockStyle.Fill;
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Right,Width=395,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
  apply=ButtonFor("应用计算",Confirm,true);buttons.Controls.Add(apply);
  buttons.Controls.Add(ButtonFor("刷新预览",Evaluate));
  buttons.Controls.Add(ButtonFor("关闭",Close));
  footer.Controls.Add(outputRow);footer.Controls.Add(buttons);footer.Controls.Add(feedback);
  Controls.Add(right);Controls.Add(center);Controls.Add(side);Controls.Add(footer);
  menu.SelectedIndexChanged+=(o,e)=>{if(menu.SelectedItem!=null)Choose((Operation)menu.SelectedItem);};
  group.SelectedIndexChanged+=(o,e)=>Filter(null);search.TextChanged+=(o,e)=>Filter(null);
  delay.Tick+=(o,e)=>Evaluate();FormClosed+=(o,e)=>delay.Dispose();
  Filter(start);
 }
 void Filter(string id){
  string text=search.Text.Trim();
  menu.BeginUpdate();menu.Items.Clear();
  foreach(var op in catalog){
   if(group.SelectedIndex==1&&op.Excel||group.SelectedIndex==2&&!op.Excel||group.SelectedIndex>2&&op.Group!=group.Text)continue;
   if((op.Group+" "+op.Title+" "+op.Description).IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0)menu.Items.Add(op);
  }
  menu.EndUpdate();count.Text=menu.Items.Count+" 项可用";
  if(menu.Items.Count>0)menu.SelectedIndex=Math.Max(0,menu.Items.IndexOf(catalog.FirstOrDefault(x=>x.Id==id)??catalog[0]));
  else{
   delay.Stop();current=null;ready=null;apply.Enabled=false;ClearPanel(fields);ClearPreview();
   heading.Text="没有匹配的工具";detail.Text="请更换关键词或选择全部工具。";feedback.Text="";
   outputRow.Visible=false;compare.Visible=false;
  }
 }
 static void ClearPanel(Control panel){while(panel.Controls.Count>0)panel.Controls[0].Dispose();}
 void ClearPreview(){
  ClearPanel(preview);table.Columns.Clear();summary.Text="";scratch=null;metrics=null;
 }
 void Choose(Operation item){
  loading=true;delay.Stop();current=item;build=null;report=null;ready=null;
  fields.SuspendLayout();ClearPanel(fields);inputs.Clear();ClearPreview();
  heading.Text=item.Title;detail.Text=item.Description;
  destination.SelectedIndex=0;compare.Checked=false;
  try{
   if(item.Excel)SetupExcel(item.Id);else SetupControl(item.Id);
   var baseName=item.Excel?item.Id:item.Title;
   string label=baseName;
   for(int i=2;source.Y.ContainsKey(label)||source.Removed.ContainsKey(label);i++)label=baseName+" "+i;
   output.Text=label;
   outputRow.Visible=report==null;
   apply.Text=report==null?"应用计算":"导出指标";
   compare.Visible=inputs.Count>0&&report==null;
   fields.AutoScrollPosition=Point.Empty;
  }finally{fields.ResumeLayout(true);loading=false;}
  Queue();
 }
 void Queue(){
  if(loading||current==null)return;
  ready=null;apply.Enabled=false;delay.Stop();
  feedback.ForeColor=Sub;feedback.Text="正在更新预览…";
  if(source.T.Length<=200000)delay.Start();
  else{ClearPreview();feedback.Text="大文件请点击「刷新预览」，确认后可应用。";}
 }
 static string ShowValue(double v){return Data.Ok(v)?v.ToString("G8"):"—";}
 void DrawPlot(Data d,string[] keys,Span span){
  var clock=new TimeView();clock.Set(d,span);
  var spec=new PanelSpec{Title=span.Name,Columns=keys};
  spec.Colors[keys.Last()]=Color.FromArgb(0,128,119).ToArgb();
  preview.Controls.Add(new Scope(clock,spec));
 }
 void Evaluate(){
  delay.Stop();if(loading||current==null)return;
  ready=null;apply.Enabled=false;
  ClearPreview();
  try{
   if(report!=null){
    metrics=report();
    table.Columns.Add("name","性能指标");table.Columns.Add("value","结果");
    foreach(var pair in metrics)table.Rows.Add(pair.Key,Data.Ok(pair.Value)?ShowValue(pair.Value):"未达到");
    table.Columns[0].FillWeight=160;
    summary.Text="所选时间范围    "+Data.Num(source.T[range.Start])+" – "+Data.Num(source.T[range.End])+" "+unit+
      "\r\n以区间起点为阶跃时刻，末点误差为目标减末值。";
    DrawPlot(source,new[]{inputs[0].Text},range);
    feedback.Text="请确认区间内只有一次阶跃，且记录覆盖稳定段。指标可导出为 CSV。";
   }else{
    var step=build();step.Name=output.Text.Trim();
    var copy=new Data{ByRow=source.ByRow,Removed=source.Removed,Y=new Dictionary<string,double[]>(source.Y),Time=source.Time,T=source.T,Timing=source.Timing,Breaks=source.Breaks,Phases=new List<Span>(source.Phases)};
    copy.Apply(step);
    var y=copy.Get(step.Name);
    int valid=0;double low=double.PositiveInfinity,high=double.NegativeInfinity;
    foreach(double v in y)if(Data.Ok(v)){valid++;low=Math.Min(low,v);high=Math.Max(high,v);}
    CompareSignal=inputs.Count==0?null:inputs[0].Text;
    bool overlay=compare.Checked&&CompareSignal!=null;
    DrawPlot(copy,overlay?new[]{CompareSignal,step.Name}:new[]{step.Name},copy.Phases[0]);
    table.Columns.Add("time",source.Time);
    if(CompareSignal!=null)table.Columns.Add("signal",CompareSignal);
    table.Columns.Add("value",step.Name);
    // Even spacing shows the full file, without creating a second full data grid.
    int samples=Math.Min(y.Length,16);
    for(int k=0;k<samples;k++){
     int i=(int)Math.Round((double)k*(y.Length-1)/Math.Max(1,samples-1));
     if(CompareSignal==null)table.Rows.Add(ShowValue(copy.T[i]),ShowValue(y[i]));
     else table.Rows.Add(ShowValue(copy.T[i]),ShowValue(copy.Get(CompareSignal)[i]),ShowValue(y[i]));
    }
    summary.Text="全程有效值   "+valid+" / "+y.Length+"     ·     下表抽样 "+samples+" 行\r\n"+
      (low==high?"固定结果   "+ShowValue(low):"最小值   "+ShowValue(low)+"       最大值   "+ShowValue(high));
    feedback.Text="结果将应用于整份数据，原始列保持不变。"+(unit=="点"?" 当前时间单位为样本点。":"");
    ready=step;scratch=copy;
   }
   feedback.ForeColor=Color.Teal;apply.Enabled=true;
  }catch(Exception e){ClearPreview();feedback.Text=e.Message;feedback.ForeColor=Color.Firebrick;}
 }
 void Confirm(){
  if(report!=null){
   if(metrics==null)return;
   using(var f=new SaveFileDialog{Filter="CSV|*.csv",FileName="阶跃响应.csv"}){
    if(f.ShowDialog(this)!=DialogResult.OK)return;
    try{
     File.WriteAllLines(f.FileName,new[]{"指标,结果"}.Concat(metrics.Select(pair=>pair.Key+","+(Data.Ok(pair.Value)?Data.Num(pair.Value):"未达到"))),Encoding.UTF8);
     feedback.Text="已保存至 "+f.FileName;
    }catch(Exception e){feedback.Text=e.Message;feedback.ForeColor=Color.Firebrick;}
   }
   return;
  }
  if(ready==null||scratch==null)return;
  Result=ready;Destination=destination.SelectedIndex;
  if(!compare.Checked)CompareSignal=null;
  DialogResult=DialogResult.OK;
 }
}

