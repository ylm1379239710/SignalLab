using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Windows.Forms;

sealed class SignalSummary {
 public int Count,Missing,MinAt=-1,MaxAt=-1;
 public double Min=double.NaN,Max=double.NaN,Mean=double.NaN,Rms=double.NaN,
  Deviation=double.NaN,Area=double.NaN,Delta=double.NaN;
 public SignalSummary(double[] t,double[] y,Span range){
  double mean=0,m2=0,sum=0,scale=0,integral=0;int pairs=0;
  for(int i=range.Start;i<=range.End;i++){
   double x=y[i];if(!Data.Ok(x)){Missing++;continue;}
   if(MinAt<0||x<Min){Min=x;MinAt=i;}
   if(MaxAt<0||x>Max){Max=x;MaxAt=i;}
   double d=x-mean;mean+=d/++Count;m2+=d*(x-mean);
   double a=Math.Abs(x);
   if(a>scale){sum=1+sum*(scale/a)*(scale/a);scale=a;}
   else if(scale>0)sum+=(a/scale)*(a/scale);
   if(i>range.Start&&Data.Ok(y[i-1])){
    integral+=(.5*y[i-1]+.5*x)*(t[i]-t[i-1]);pairs++;
   }
  }
  if(Count==0)return;
  Mean=mean;Deviation=Math.Sqrt(Math.Max(0,m2/Count));Rms=scale*Math.Sqrt(sum/Count);
  Delta=y[range.End]-y[range.Start];
  if(pairs>0)Area=integral;
 }
}

partial class MainForm {
 void InspectRange(bool fromPins){
  Need();StopPlay();
  if(Signals().Length==0)throw new Exception("请先恢复需要分析的信号。");
  using(var dlg=new ReportWindow(this,fromPins)){
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   var r=dlg.Target;
   if(dlg.CreateStage){EditStage(null,true,r);return;}
   if(r.Start<Selected().Start||r.End>Selected().End)phase.SelectedIndex=0;
   if(r.Start==r.End)clock.Reset();else clock.Range(data.T[r.Start],data.T[r.End]);
   clock.Locked=true;clock.Track(dlg.CursorIndex);
  }
 }
 sealed class ReportWindow:SignalLabForm {
  readonly MainForm owner;
  readonly Data source;
  readonly ComboBox basis=Choice(),group=Choice(),first=Choice(),last=Choice();
  readonly Label detail=new Label{Dock=DockStyle.Top,Height=40,ForeColor=SignalLabStyle.Grey,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
  readonly DataGridView grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToDeleteRows=false,AllowUserToAddRows=false,
   SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false};
  readonly Button zoom,stage,export,copy,raw;
  readonly string[] shown,chosen,all;
  readonly MeasurePin[] pins;
  public Span Target;
  public bool CreateStage;
  public int CursorIndex;
  readonly Span visibleRange;
  public ReportWindow(MainForm main,bool fromPins){
   owner=main;source=owner.data;
   Text="区间统计与阶段对比";Font=new Font("Microsoft YaHei UI",10);BackColor=Color.White;ForeColor=SignalLabStyle.Ink;
   ClientSize=new Size(Math.Min(Screen.PrimaryScreen.WorkingArea.Width-55,1240),540);
   MinimumSize=new Size(970,445);StartPosition=FormStartPosition.CenterParent;Padding=new Padding(18);
   var chart=owner.ActiveChart;
   shown=chart==null?new string[0]:chart.Columns.Except(chart.Hidden).ToArray();
   chosen=owner.Picked();all=owner.Signals();
   group.Items.Add("全部信号");if(shown.Length>0)group.Items.Add("当前图表");if(chosen.Length>0)group.Items.Add("已勾选");
   group.SelectedIndex=0;
   if(chosen.Length>0)group.SelectedItem="已勾选";else if(shown.Length>0)group.SelectedItem="当前图表";
   pins=owner.clock.Pins.ToArray();
   visibleRange=owner.VisibleSamples();
   if(visibleRange!=null)basis.Items.Add("当前显示范围");basis.Items.Add("全程");
   if(source.Phases.Count>1){basis.Items.Add("当前阶段");basis.Items.Add("分阶段对比");}
   if(pins.Length>1){
    basis.Items.Add("两游标之间");
    foreach(var pin in pins){
     string text=pin.Name+"  ·  "+ShortNumber(source.T[pin.Index]);
     first.Items.Add(text);last.Items.Add(text);
    }
    first.SelectedIndex=Array.IndexOf(pins,owner.clock.Reference);
    last.SelectedIndex=Array.IndexOf(pins,owner.clock.ActivePin);
    if(first.SelectedIndex==last.SelectedIndex)last.SelectedIndex=first.SelectedIndex==0?1:0;
   }
   basis.SelectedIndex=0;if(fromPins&&pins.Length>=2)basis.SelectedItem="两游标之间";
   var settings=Row(TextLabel("范围"),Wide(basis,155),TextLabel("信号"),Wide(group,123),Wide(first,155),Wide(last,155));
   settings.Padding=new Padding(0,0,0,5);
   string unit=source.ByRow?"序号":"秒";
   var headers=new[]{"信号","范围","有效点","缺失","平均值","均方根","标准差","最小值","最大值","峰峰值","首尾差","积分","最小值位置","最大值位置","起点 ("+unit+")","终点 ("+unit+")"};
   for(int i=0;i<headers.Length;i++){
    int w=i==0?150:i==1?130:i==2||i==3?73:i>=12?128:97;
    grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=headers[i],Width=w,Frozen=i<2,SortMode=DataGridViewColumnSortMode.NotSortable});
   }
   SignalLabStyle.Table(grid);
   grid.DefaultCellStyle.Format="G7";grid.DefaultCellStyle.NullValue="—";
   grid.CellDoubleClick+=(o,e)=>{if(e.RowIndex>=0){grid.Rows[e.RowIndex].Selected=true;Pick(false,e.ColumnIndex);}};
   zoom=SignalLabStyle.Button("定位区间",()=>Pick(false,-1),true);
   stage=SignalLabStyle.Button("设为阶段",()=>Pick(true,-1));
   export=SignalLabStyle.Button("导出统计",()=>Guard(()=>{var f=SaveAs("区间统计","csv");if(f!=null)SaveCsv(f);}));
   raw=SignalLabStyle.Button("导出原数据",()=>Guard(()=>{var r=SelectedRange();if(r==null)return;var f=SaveAs("选中区间","csv");if(f!=null)source.Save(f,r);}));
   copy=SignalLabStyle.Button("复制全部",()=>Guard(()=>Clipboard.SetText(string.Join(Environment.NewLine,Rows("\t")))));
   var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=49,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,7,0,0)};
   bar.Controls.AddRange(new Control[]{zoom,stage,export,copy,raw});
   var help=new Label{Dock=DockStyle.Bottom,Height=36,TextAlign=ContentAlignment.MiddleLeft,ForeColor=SignalLabStyle.Grey,
    Text="双击极值定位到对应采样点。统计使用原始列值，标准差按总体计算。积分按"+(source.ByRow?"样本序号":"时间")+"作梯形求和，跳过缺失区间。"};
   Controls.Add(grid);Controls.Add(detail);Controls.Add(settings);Controls.Add(help);Controls.Add(bar);
   foreach(var b in new[]{basis,group,first,last})b.SelectedIndexChanged+=(o,e)=>Rebuild();
   KeyPreview=true;KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Escape)Close();};
   Rebuild();
  }
  Span SelectedRange(){return grid.SelectedRows.Count==0?null:((Tuple<Span,SignalSummary>)grid.SelectedRows[0].Tag).Item1;}
  void Pick(bool create,int col){
   Target=SelectedRange();if(Target==null)return;
   var stats=((Tuple<Span,SignalSummary>)grid.SelectedRows[0].Tag).Item2;
   int i=col==7||col==12?stats.MinAt:col==8||col==13?stats.MaxAt:-1;
   CursorIndex=i>=0?i:Target.Start;
   CreateStage=create;DialogResult=DialogResult.OK;
  }
  IEnumerable<string> Rows(string sep){
   Func<string,string> escape=s=>sep==","?"\""+s.Replace("\"","\"\"")+"\"":s.Replace("\t"," ").Replace("\r"," ").Replace("\n"," ");
   yield return string.Join(sep,grid.Columns.Cast<DataGridViewColumn>().Select(c=>escape(c.HeaderText)));
   foreach(DataGridViewRow r in grid.Rows)
    yield return string.Join(sep,r.Cells.Cast<DataGridViewCell>().Select(c=>c.Value is string?escape((string)c.Value):
     c.Value is double?Data.Num((double)c.Value):Convert.ToString(c.Value)));
  }
  void SaveCsv(string file){File.WriteAllLines(file,Rows(","),new UTF8Encoding(true));}
  static object V(double x){return Data.Ok(x)?(object)x:null;}
  void Rebuild(){
   grid.Rows.Clear();var ranges=new List<Span>();bool between=basis.Text=="两游标之间";
   first.Visible=last.Visible=between;
   if(between){
    if(first.SelectedIndex!=last.SelectedIndex){
     var a=pins[first.SelectedIndex];var b=pins[last.SelectedIndex];
     ranges.Add(new Span{Start=Math.Min(a.Index,b.Index),End=Math.Max(a.Index,b.Index),Name=a.Name+" ↔ "+b.Name});
    }
   }else if(basis.Text=="分阶段对比")ranges.AddRange(source.Phases.Skip(1));
   else ranges.Add(basis.Text=="当前显示范围"?visibleRange:basis.Text=="全程"?source.Phases[0]:owner.Selected());
   var signals=group.Text=="当前图表"?shown:group.Text=="已勾选"?chosen:all;
   var t=source.T;
   var rows=new List<DataGridViewRow>();
   foreach(string key in signals)foreach(var r in ranges){
    var m=new SignalSummary(t,source.Get(key),r);
    var row=new DataGridViewRow();
    row.CreateCells(grid,key,r.Name,m.Count,m.Missing,V(m.Mean),V(m.Rms),V(m.Deviation),V(m.Min),V(m.Max),V(m.Max-m.Min),
     V(m.Delta),V(m.Area),m.MinAt<0?null:V(t[m.MinAt]),m.MaxAt<0?null:V(t[m.MaxAt]),t[r.Start],t[r.End]);
    row.Height=34;row.Tag=Tuple.Create(r,m);if(m.Missing>0)row.Cells[3].Style.ForeColor=Color.DarkOrange;
    rows.Add(row);
   }
   if(rows.Count>0)grid.Rows.AddRange(rows.ToArray());
   zoom.Enabled=stage.Enabled=export.Enabled=copy.Enabled=raw.Enabled=rows.Count>0;
   var span=ranges.FirstOrDefault();
   detail.Text=span==null?"请选择两条不同的游标。":ranges.Count>1?
    signals.Length+" 个信号    ·    "+ranges.Count+" 个阶段    ·    选中某行可定位到对应阶段":
    span.Name+"    ·    "+Data.Num(t[span.Start])+"  —  "+Data.Num(t[span.End])+"    ·    跨度 "+ShortNumber(t[span.End]-t[span.Start])+
    (source.ByRow?" 点":" s")+"    ·    "+(span.End-span.Start+1)+" 个采样点";
  }
  internal void CheckReport(string dir){
   if(grid.Rows.Count!=shown.Length||basis.Text!="两游标之间")throw new Exception("游标统计");
   first.SelectedIndex=last.SelectedIndex;if(export.Enabled)throw new Exception("重复游标");
   first.SelectedIndex=last.SelectedIndex==0?1:0;
   basis.SelectedItem="分阶段对比";
   if(grid.Rows.Count!=shown.Length*(source.Phases.Count-1))throw new Exception("阶段对比");
   SaveCsv(Path.Combine(dir,"summary.csv"));
   CaptureDialog(this,dir,"comparison");
  }
 }
}
