using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;

partial class MainForm {
 void ToggleClock(){
  if(data==null||data.Mapping==null)return;
  data.Mapping.ShowClock=!data.Mapping.ShowClock;
  foreach(var card in cards.Values)if(card.Plot!=null)card.Plot.RefreshLayer();
  status.Text=(data.ClockLabels?"横轴显示"+data.ClockLabel:"横轴显示相对秒数")+"    ·    单击播放栏的时间可以切换。计算与分段仍使用相对秒数。";
 }
 void TimeExample(){Import(Path.Combine(Root,"时间分列示例.csv"));}
 void Reimport(){Need();Import(Path.IsPathRooted(path)&&File.Exists(path)?path:Open(Files).FirstOrDefault(),null,data);}
 void Import(string file,string warning=null,Data current=null){
  if(file==null)return;
  ImportSource(new TableSource(file),warning,current);
 }
 void PasteTable(){
  var text=Clipboard.GetText(TextDataFormat.UnicodeText);
  ImportSource(TableSource.Pasted(text));
 }
 void ImportSource(TableSource source,string warning=null,Data current=null){
  StopPlay();
  using(var dialog=new TimeImport(source,warning,current)){
   if(dialog.ShowDialog(this)==DialogResult.OK){
    var d=dialog.Result;if(!OpenData(source.Name,d))return;
    if(previous!=null)status.Text+="     Alt + ← 返回上一份分析";
   }
  }
 }
}

sealed partial class TimeImport:SignalLabForm {
 readonly TableSource source;
 string[] fields;
 readonly ComboBox separator=Choice();
 readonly NumericUpDown headerRow=new NumericUpDown{Minimum=0,Maximum=1000000};
 readonly Label detected=new Label{Dock=DockStyle.Top,Height=38,ForeColor=SignalLabStyle.Ink,AutoEllipsis=true,UseMnemonic=false};
 readonly DataGridView sourcePreview=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false};
 readonly List<long> lineNumbers=new List<long>();
 TableOptions table;
 bool ready,sampleComplete;
 readonly List<string[]> rows=new List<string[]>();
 readonly ComboBox type=Choice("单列数值时间","年月日时分秒 · 六列","日期时间 · 单列","日期 + 时刻 · 两列",
  "日期 + 时分秒 · 四列","年月日 + 时刻 · 四列","时分秒 · 三列","时刻 · 单列","使用样本序号");
 readonly ComboBox number=Choice(),stamp=Choice(),date=Choice(),clock=Choice(),year=Choice(),month=Choice(),day=Choice(),
  hour=Choice(),minute=Choice(),second=Choice(),fraction=Choice();
 readonly ComboBox unit=Choice("秒","毫秒","微秒","纳秒","分钟","小时","天");
 readonly ComboBox order=Choice("年 / 月 / 日","日 / 月 / 年","月 / 日 / 年");
 readonly ComboBox subUnit=Choice("毫秒","微秒","纳秒");
 readonly double[] scales={1,.001,1e-6,1e-9,60,3600,86400};
 readonly CheckBox actual=new CheckBox{Text="横轴显示采集时刻",AutoSize=true,Margin=new Padding(3,6,0,0)};
 readonly CheckBox keep=new CheckBox{Text="将数值时间分量也保留为信号",AutoSize=true,Margin=new Padding(3,9,0,0)};
 readonly Label hint=new Label{Width=400,Height=60,ForeColor=SignalLabStyle.Grey,Margin=new Padding(4,11,0,0)};
 readonly Label message=new Label{Height=60,Dock=DockStyle.Bottom,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
 readonly DataGridView preview=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false};
 readonly Button apply,useSamples;
 readonly ComboBox fastUnit=Choice("秒","毫秒","微秒","纳秒","分钟","小时","天"),fastColumn=Choice(),auxColumn=Choice(),auxUnit=Choice("秒","毫秒","微秒","纳秒","分钟","小时","天");
 readonly ComboBox resets=Choice("自动拼接","独立分段","手动指定间隔");
 readonly TextBox period=new TextBox(),intervals=new TextBox();
 readonly CheckBox expand=Toggle("自动展开重复时间戳"),gaps=Toggle("自动识别时间缺口（10 个采样周期）"),
  lines=Toggle("缺口处断开曲线"),rawTimes=Toggle("保留原始时间列");
 readonly Label resetHelp=new Label{Width=400,Height=88,ForeColor=SignalLabStyle.Grey};
 Control fastRow,auxRow,manualRow;
 static CheckBox Toggle(string text){return new CheckBox{Text=text,Checked=true,AutoSize=true,Margin=new Padding(3,6,0,6)};}
 readonly FlowLayoutPanel inputs=new FlowLayoutPanel{Dock=DockStyle.Left,Width=420,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
 Control numeric,combined,calendar,ymd,hms,tod,precision,orderRow;
 bool loading=true;
 public Data Result;
 static ComboBox Choice(params string[] options){
  var b=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=220,IntegralHeight=false,DropDownHeight=280};
  if(options.Length>0){b.Items.AddRange(options);b.SelectedIndex=0;}return b;
 }
 static Control Line(params object[] args){
  int count=args.Length/2,w=396/count;
  var row=new FlowLayoutPanel{Width=400,Height=63,Margin=Padding.Empty,WrapContents=false};
  for(int i=0;i<count;i++){
   var p=new Panel{Width=w-6,Height=58};
   var b=(Control)args[i*2+1];b.Dock=DockStyle.Top;
   p.Controls.Add(b);p.Controls.Add(new Label{Text=(string)args[i*2],Height=24,Dock=DockStyle.Top,ForeColor=SignalLabStyle.Grey});
   row.Controls.Add(p);
  }
  return row;
 }
 public TimeImport(string path,string warning=null,Data current=null):this(new TableSource(path),warning,current){}
 public TimeImport(TableSource input,string warning=null,Data current=null){
  source=input;
  Text="数据导入    /    "+Path.GetFileName(source.Name);Font=new Font("Microsoft YaHei UI",10);BackColor=Color.White;
  ForeColor=SignalLabStyle.Ink;AutoScaleMode=AutoScaleMode.Dpi;StartPosition=FormStartPosition.CenterParent;
  ClientSize=new Size(Math.Min(1130,Screen.PrimaryScreen.WorkingArea.Width-50),Math.Min(690,Screen.PrimaryScreen.WorkingArea.Height-68));
  MinimumSize=new Size(950,565);Padding=new Padding(20);
  separator.Items.Add("自动识别");
  foreach(string sep in TableReader.Separators)separator.Items.Add(TableReader.Label(sep));
  separator.DropDownStyle=ComboBoxStyle.DropDown;
  var existing=current==null?null:current.Table;
  if(source.HasTabs)separator.SelectedIndex=1+Array.IndexOf(TableReader.Separators,"\t");
  else if(existing==null||existing.Separator==null)separator.SelectedIndex=0;
  else separator.Text=TableReader.Label(existing.Separator);
  if(source.IsPaste)headerRow.Value=1;
  if(existing!=null)headerRow.Value=Math.Min(headerRow.Maximum,Math.Max(0,existing.HeaderRow));
  inputs.Controls.Add(Line("分隔符（可输入单个字符）",separator,"表头行（0 自动）",headerRow));
  inputs.Controls.Add(Line("时间格式",type));
  numeric=Line("主时间列",number,"单位",unit);
  fastRow=Line("高频主时间列（可选）",fastColumn,"单位",fastUnit);
  auxRow=Line("辅助时间列（可选）",auxColumn,"单位",auxUnit);
  manualRow=Line("重置前后两条记录的间隔（秒）",intervals);
  combined=Line("日期时间列",stamp);calendar=Line("日期列",date);tod=Line("时刻列",clock);
  ymd=Line("年",year,"月",month,"日",day);hms=Line("时",hour,"分",minute,"秒（可含小数）",second);
  precision=Line("额外小数秒列（可选）",fraction,"分量单位",subUnit);
  orderRow=Line("日期顺序",order);
  inputs.Controls.AddRange(new[]{numeric,fastRow,combined,calendar,ymd,hms,tod,precision,orderRow,keep,actual,hint});
  var right=new Panel{Dock=DockStyle.Fill,BackColor=SignalLabStyle.Tint,Padding=new Padding(14)};
  var split=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=Padding.Empty};
  split.RowStyles.Add(new RowStyle(SizeType.Percent,50));split.RowStyles.Add(new RowStyle(SizeType.Percent,50));
  var top=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
  var bottom=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
  var title=new Label{Text="时间预览",Height=38,TextAlign=ContentAlignment.MiddleLeft,Font=new Font(Font,FontStyle.Bold),Dock=DockStyle.Top};
  detected.Font=title.Font;detected.TextAlign=ContentAlignment.MiddleLeft;
  SignalLabStyle.Table(sourcePreview);sourcePreview.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None;
  SignalLabStyle.Table(preview);preview.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
  preview.SelectionMode=sourcePreview.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
  preview.MultiSelect=sourcePreview.MultiSelect=false;
  top.Controls.Add(sourcePreview);top.Controls.Add(detected);
  bottom.Controls.Add(preview);bottom.Controls.Add(title);
  split.Controls.Add(top,0,0);split.Controls.Add(bottom,0,1);right.Controls.Add(split);
  var advanced=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Visible=false};
  var more=SignalLabStyle.Button("高级时间设置",()=>{
   advanced.Visible=!advanced.Visible;split.Visible=!advanced.Visible;
  });
  advanced.VisibleChanged+=(o,e)=>more.Text=advanced.Visible?"返回时间预览":"高级时间设置";
  advanced.Controls.AddRange(new Control[]{
   new Label{Text="时间处理",Font=title.Font,Width=400,Height=37},auxRow,
   Line("采样周期（秒，留空自动识别）",period),Line("时间重置处理",resets),manualRow,resetHelp,expand,gaps,lines,rawTimes
  });
  right.Controls.Add(advanced);
  apply=SignalLabStyle.Button(current==null?"导入数据":"重新导入",Import,true);
  var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=46,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(0,6,0,0)};
  useSamples=SignalLabStyle.Button("改用样本序号",()=>type.SelectedIndex=8);
  useSamples.Width=150;useSamples.Visible=false;
  var cancel=SignalLabStyle.Button("取消",Close);bar.Controls.AddRange(new Control[]{apply,cancel,useSamples,more});
  Controls.Add(right);Controls.Add(inputs);Controls.Add(message);Controls.Add(bar);AcceptButton=apply;CancelButton=cancel;
  fastColumn.SelectedIndexChanged+=(o,e)=>{if(!loading)fastUnit.SelectedIndex=Array.IndexOf(scales,ClockGuess.UnitScale(fastColumn.Text));};
  auxColumn.SelectedIndexChanged+=(o,e)=>{if(!loading)auxUnit.SelectedIndex=Array.IndexOf(scales,ClockGuess.UnitScale(auxColumn.Text));};
  number.SelectedIndexChanged+=(o,e)=>{if(!loading)unit.SelectedIndex=Array.IndexOf(scales,ClockGuess.UnitScale(number.Text));};
  period.TextChanged+=(o,e)=>RefreshSample();intervals.TextChanged+=(o,e)=>RefreshSample();
  foreach(var toggle in new[]{expand,gaps,lines,rawTimes})toggle.CheckedChanged+=(o,e)=>RefreshSample();
  type.SelectedIndexChanged+=(o,e)=>{more.Enabled=type.SelectedIndex!=8;if(!more.Enabled){advanced.Visible=false;split.Visible=true;}};
  foreach(var b in new[]{number,type,stamp,date,clock,year,month,day,hour,minute,second,fraction,unit,subUnit,order,fastColumn,fastUnit,auxColumn,auxUnit,resets})
   b.SelectedIndexChanged+=(o,e)=>RefreshSample();
  separator.TextChanged+=(o,e)=>{if(!loading)ReadSample(null);};
  headerRow.ValueChanged+=(o,e)=>{if(!loading)ReadSample(null);};
  ReadSample(current);
  if(ready&&!string.IsNullOrEmpty(warning))Problem(warning,warning.StartsWith("时间列")||warning.StartsWith("找不到数值列"));
 }
 TableOptions Options(){
  int i=separator.Items.IndexOf(separator.Text);
  string sep=i==0?null:i>0?TableReader.Separators[i-1]:separator.Text;
  int row=(int)headerRow.Value;
  return row==0&&sep==null?null:new TableOptions{HeaderRow=row,Separator=sep};
 }
 void ReadSample(Data current){
  loading=true;ready=false;apply.Enabled=false;useSamples.Visible=false;
  sourcePreview.Rows.Clear();sourcePreview.Columns.Clear();rows.Clear();lineNumbers.Clear();
  preview.Rows.Clear();preview.Columns.Clear();
  try{
   table=Options();
   using(var p=new TableReader(source,table)){
    fields=Data.Header(p);
    while(rows.Count<8&&!p.EndOfData){
     long line=p.LineNumber;
     var r=p.ReadFields();if(r==null)break;
     rows.Add(r);lineNumbers.Add(line);
    }
    sampleComplete=p.EndOfData;
    if(rows.Count==0)throw new InvalidDataException("表头后没有数据行。");
    if(fields.Length==1&&!rows.Any(row=>{
     double x;return double.TryParse(row[0],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out x);
    }))throw new InvalidDataException("只识别到一列，未读到数值。请指定分隔符或调整表头行。");
    detected.Text="分列预览  ·  "+p.Description+"  ·  "+fields.Length+" 列";
   }
   int count=Math.Min(fields.Length,80);
   if(count<fields.Length)detected.Text+="（预览前 80 列）";
   sourcePreview.AutoSizeColumnsMode=count<=4?DataGridViewAutoSizeColumnsMode.Fill:DataGridViewAutoSizeColumnsMode.None;
   for(int i=0;i<count;i++)sourcePreview.Columns.Add(new DataGridViewTextBoxColumn{
    HeaderText=fields[i],Width=140,MinimumWidth=92,SortMode=DataGridViewColumnSortMode.NotSortable});
   foreach(var row in rows)sourcePreview.Rows.Add(row.Take(count).Cast<object>().ToArray());
   SelectTime(current);ready=true;
  }catch(Exception ex){
   detected.Text="文件原文  ·  请调整分隔符或表头行";
   sourcePreview.Rows.Clear();sourcePreview.Columns.Clear();
   sourcePreview.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None;
   sourcePreview.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="行号",Width=65});
   sourcePreview.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="原始内容（⇥ 代表 Tab）",Width=1200});
   using(var reader=source.Open()){
    int start=Math.Max(1,(int)headerRow.Value-2);
    for(int i=1;i<start+12;i++){
     var line=reader.ReadLine();if(line==null)break;
     if(i>=start)sourcePreview.Rows.Add(i,line.Replace("\t"," ⇥ "));
    }
   }
   Problem(ex.Message,false);
  }finally{loading=false;}
  if(ready)RefreshSample();
 }
 void SelectTime(Data current){
  var guess=ClockGuess.Detect(fields,rows[0],()=>rows);
  var c=current==null?guess.Calendar:current.InputCalendar;
  type.SelectedIndex=fields.Length==1||current!=null&&current.InputByRow?8:c==null?0:c.Stamp!=null?2:c.Year!=null?(c.Clock==null?1:5):
    c.Date!=null?(c.Clock==null?4:3):c.Clock==null?6:7;
  c=c??new CalendarMapping();
  Action<ComboBox,string,int> select=(b,name,fallback)=>{
   b.Items.Clear();if(b==fraction||b==auxColumn||b==fastColumn)b.Items.Add("无");
   b.Items.AddRange(fields);
   b.SelectedIndex=name!=null&&b.Items.Contains(name)?b.Items.IndexOf(name):Math.Min(fallback,b.Items.Count-1);
  };
  var timing=(current==null?guess.Timing:current.Timing)??new TimelineOptions();
  select(number,current==null?guess.Number:current.InputTime,0);
  select(fastColumn,timing.Primary,0);select(auxColumn,timing.Auxiliary,0);
  fastUnit.SelectedIndex=Math.Max(0,Array.IndexOf(scales,current==null?guess.Scale:current.InputScale));
  auxUnit.SelectedIndex=Math.Max(0,Array.IndexOf(scales,timing.AuxScale));
  resets.SelectedIndex=timing.Reset;
  period.Text=timing.Period>0?Data.Num(timing.Period):"";
  intervals.Text=timing.Intervals==null?"":string.Join(", ",timing.Intervals.Select(Data.Num));
  expand.Checked=timing.Expand;gaps.Checked=timing.DetectGaps;lines.Checked=timing.BreakLines;rawTimes.Checked=timing.KeepRaw;
  select(stamp,c.Stamp,0);select(date,c.Date,0);select(clock,c.Clock,1);
  select(year,c.Year,0);select(month,c.Month,1);select(day,c.Day,2);
  int h=type.SelectedIndex==6?0:type.SelectedIndex==4?1:3;
  select(hour,c.Hour,h);select(minute,c.Minute,h+1);select(second,c.Second,h+2);
  select(fraction,c.Fraction,0);
  unit.SelectedIndex=Math.Max(0,Array.IndexOf(scales,current==null?guess.Scale:current.InputScale));
  order.SelectedIndex=c.Order=="dmy"?1:c.Order=="mdy"?2:0;
  subUnit.SelectedIndex=c.FractionUnit=="us"?1:c.FractionUnit=="ns"?2:0;
  keep.Checked=c.KeepComponents;actual.Checked=c.ShowClock;
 }
 CalendarMapping Mapping(){
  int i=type.SelectedIndex;if(i==0||i==8)return null;
  var m=new CalendarMapping{KeepComponents=keep.Checked,ShowClock=actual.Checked,Order=new[]{"ymd","dmy","mdy"}[order.SelectedIndex]};
  if(i==2)m.Stamp=stamp.Text;
  if(i==3||i==4)m.Date=date.Text;
  if(i==1||i==5){m.Year=year.Text;m.Month=month.Text;m.Day=day.Text;}
  if(i==1||i==4||i==6){m.Hour=hour.Text;m.Minute=minute.Text;m.Second=second.Text;}
  if(i==3||i==5||i==7)m.Clock=clock.Text;
  if(fraction.SelectedIndex>0){
   m.Fraction=fraction.Text;m.FractionUnit=new[]{"ms","us","ns"}[subUnit.SelectedIndex];
  }
  return m;
 }
 static double SecondsValue(string text){
  double value;
  if(!double.TryParse(text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out value)||!Data.Ok(value)||value<=0)
   throw new Exception("时间参数请填写大于 0 的秒数，如 0.02 或 180。");
  return value;
 }
 TimelineOptions Settings(CalendarMapping mapping){
  if(type.SelectedIndex==8)return null;
  var t=new TimelineOptions{
   Primary=mapping!=null&&fastColumn.SelectedIndex>0?fastColumn.Text:null,
   Auxiliary=mapping==null&&auxColumn.SelectedIndex>0?auxColumn.Text:null,
   AuxScale=mapping==null?scales[auxUnit.SelectedIndex]:1,
   Period=string.IsNullOrWhiteSpace(period.Text)?0:SecondsValue(period.Text),
   Reset=resets.SelectedIndex,Expand=expand.Checked,DetectGaps=gaps.Checked,BreakLines=lines.Checked,KeepRaw=rawTimes.Checked
  };
  if(t.Reset==2)t.Intervals=intervals.Text.Split(',', '，',';','；').Select(SecondsValue).ToArray();
  t.Validate(mapping,number.Text,fields);
  return t;
 }
 void Problem(string detail,bool timeIssue){
  message.ForeColor=Color.Firebrick;
  useSamples.Visible=timeIssue&&ready&&type.SelectedIndex!=8;
  if(timeIssue&&ready){
   message.Text="已分为 "+fields.Length+" 列。时间轴需要调整。"+detail;
  }else if(!ready)message.Text="分列未完成。"+detail;
  else message.Text=detail;
 }
 void RefreshSample(){
  if(loading||!ready)return;
  useSamples.Visible=false;
  int mode=type.SelectedIndex;
  inputs.SuspendLayout();
  fastRow.Visible=mode>0&&mode!=8;fastUnit.Enabled=fastColumn.SelectedIndex>0;
  auxRow.Visible=mode==0;auxUnit.Enabled=auxColumn.SelectedIndex>0;
  manualRow.Visible=resets.SelectedIndex==2;
  resetHelp.Text=resets.SelectedIndex==2?"填一个值用于所有重置，或按先后顺序用逗号分开，如 180, 90。手动间隔优先于辅助时间。":
   (resets.SelectedIndex==1?"可在阶段列表分别查看采集段，各段独立计算。":"保留行序，按时间先后拼接。")+"有辅助时钟时估算重置间隔，否则按一个采样周期显示并提示。";
  numeric.Visible=mode==0;combined.Visible=mode==2;calendar.Visible=mode==3||mode==4;
  ymd.Visible=mode==1||mode==5;hms.Visible=mode==1||mode==4||mode==6;tod.Visible=mode==3||mode==5||mode==7;
  precision.Visible=keep.Visible=actual.Visible=mode!=0&&mode!=8;subUnit.Enabled=fraction.SelectedIndex>0;
  orderRow.Visible=mode==2||mode==3||mode==4;
  hint.Text=mode==8?"首行编号为 0。导数、积分与播放将按样本序号计算。":
   mode==0?"可在高级时间设置中选辅助数值列。搭配日期或时刻时，请先选择相应时间格式。":
   fastColumn.SelectedIndex>0?"高频数值列决定段内间隔，下方日期或时刻用于估算重置间隔。":
   mode==6||mode==7?"无日期时，18 点后跳到次日 6 点前视为跨午夜。":
   "日期如 2026-12-19，时刻如 14:30:01.125。已在秒里包含小数时，无需再选毫秒列。";
  inputs.ResumeLayout(true);
  preview.Rows.Clear();preview.Columns.Clear();
  foreach(string name in new[]{"源文件中的时间",mode==8?"样本序号":mode==0?"换算结果 (s)":"采集时刻",mode==8?"距起点 (点)":"距起点 (s)"})
   preview.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=name,SortMode=DataGridViewColumnSortMode.NotSortable});
  preview.Columns[1].FillWeight=142;preview.Columns[2].FillWeight=75;
  try{
   var m=Mapping();var timing=Settings(m);
   bool dual=timing!=null&&timing.Primary!=null;
   var aux=dual||mode==0&&timing.Auxiliary!=null?new double[rows.Count]:null;
   if(aux!=null){
    preview.Columns[0].HeaderText="主时间原值";
    preview.Columns[1].HeaderText=dual?"辅助时刻":"辅助时间原值";
    preview.Columns[2].HeaderText="原始相对秒数";
   }
   var reader=m==null?null:new CalendarReader(m,fields);
   int[] selected=m==null?new[]{number.SelectedIndex}:m.Fields().Select(key=>Array.IndexOf(fields,key)).ToArray();
   var times=new double[rows.Count];var issues=new Dictionary<int,long>();bool repeats=false;
   for(int i=0;i<rows.Count;i++){
    var r=rows[i];double value=i;
    if(dual)aux[i]=reader.ReadOptional(r,lineNumbers[i]);
    else if(m!=null)value=reader.Read(r,lineNumbers[i]);
    else if(aux!=null&&!double.TryParse(r[auxColumn.SelectedIndex-1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out aux[i]))aux[i]=double.NaN;
    if(dual||mode==0){
     if(!double.TryParse(r[dual?fastColumn.SelectedIndex-1:number.SelectedIndex],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out value)||
        !Data.Ok(value*=scales[dual?fastUnit.SelectedIndex:unit.SelectedIndex]))value=double.NaN;
    }
    if(i==0&&!Data.Ok(value))throw new Exception("第 "+lineNumbers[i]+" 行不是有效的时间。");
    times[i]=value;
    if(!Data.Ok(value)||i>0&&value<times[i-1])issues.Add(i,lineNumbers[i]);
    else if(i>0&&value==times[i-1])repeats=true;
    string raw=mode==8?"—":string.Join(" ",selected.Select(j=>r[j]));
    string parsed=dual||!Data.Ok(value)?"—":m==null?Data.Num(value):CalendarReader.Display(reader.Origin+(decimal)value,m.HasDate,reader.Utc);
    if(dual){raw=r[fastColumn.SelectedIndex-1];parsed=Data.Ok(aux[i])?CalendarReader.Display(reader.Origin+(decimal)aux[i],m.HasDate,reader.Utc):"—";}
    if(!dual&&aux!=null)parsed=r[auxColumn.SelectedIndex-1];
    preview.Rows.Add(raw,parsed,Data.Ok(value)?(value-times[0]).ToString("G12"):"—");
   }
   var sample=new Data{T=times,Time="时间",Timing=timing};
   if(mode!=8){
    if(sampleComplete)sample.PrepareTimeline(issues,aux);
    else sample.SamplePeriod=timing.Period>0?timing.Period:Data.DetectPeriod(times);
   }
   if(sampleComplete&&mode!=8&&(sample.Restarts>0||sample.EstimatedTimes>0||sample.ByRow)){
    int column=preview.Columns.Add("adjusted",sample.ByRow?"样本序号":"处理后相对秒数");
    preview.Columns[column].SortMode=DataGridViewColumnSortMode.NotSortable;
    for(int i=0;i<times.Length;i++)preview.Rows[i].Cells[column].Value=sample.ByRow?i.ToString():(times[i]-times[0]).ToString("G10");
   }
   message.ForeColor=SignalLabStyle.Teal;
   message.Text=m==null?"导入时将检查所有行。":(reader.Utc?"时区已统一为 UTC。":"")+"首个采样点为 0 秒，按真实时间差计算。采集时刻保留在数据表与 CSV 中。";
   if(mode==8)message.Text="将按行号排列数据，原数值列会保留。时间间隔按 1 个样本计算。";
   else if(issues.Count>0||repeats)message.Text="预览保留原始时间。导入时按所选设置处理重复和回退。";
   else if(sample.SamplePeriod>0)message.Text="导入时会根据完整数据重新识别采样周期。";
   else if(source.IsPaste)message.Text="请核对 Excel 复制出的数值和时间精度。导入时会检查所有行。";
   if(aux!=null)message.Text="双时间轴。主列决定段内采样，辅助时间仅供估算重置间隔。";
   if(sample.Restarts>0||sample.GapCount>0)message.Text=sample.TimeNote+"。";
   else if(sample.SamplePeriod>0)message.Text=(timing.Period>0?"指定周期 "+Data.Num(timing.Period)+" s":"预览"+Data.PeriodLabel(sample.SamplePeriod))+"。"+message.Text;
   else if(sample.ByRow)message.Text=sample.TimeNote+"。";
   apply.Enabled=true;
  }catch(Exception e){Problem(e.Message,true);apply.Enabled=false;}
 }
 void Import(){
  try{
   if(!ready)return;
   int i=type.SelectedIndex;
   string time=i==0?number.Text:null;
   double scale=i==0?scales[unit.SelectedIndex]:1;
   var calendar=Mapping();var options=table;var timing=Settings(calendar);
   if(timing!=null&&timing.Primary!=null)scale=scales[fastUnit.SelectedIndex];
   Result=LoadingWindow.Run(this,"正在导入数据",source.Name,report=>Data.Load(source,time,scale,i==8,calendar,options,report,timing));
   DialogResult=DialogResult.OK;
  }catch(Exception e){Problem(e.Message,e.Message.StartsWith("时间列")||e.Message.StartsWith("找不到数值列"));}
 }
}
