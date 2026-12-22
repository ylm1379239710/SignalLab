using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text;

partial class MainForm:SignalLabForm {
 Data data;
 Template plan=new Template();
 string path;
 ComboBox phase=Choice(),kind=Choice();
 TextBox name=new TextBox(),expr=new TextBox(),arg=new TextBox();
 Label status=new Label{Dock=DockStyle.Bottom,Height=34,TextAlign=ContentAlignment.MiddleLeft};
 Label hint=new Label{Dock=DockStyle.Fill,ForeColor=Color.SlateGray};
 static ComboBox Choice(){return new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};}
 static string Root=AppDomain.CurrentDomain.BaseDirectory;
 static Button Btn(string text,Action action,bool primary=false){
  var b=new Button{AutoSize=true,Text=text,Padding=new Padding(6,3,6,3)};
  SignalLabStyle.StyleButton(b,primary);
  b.Click+=(o,e)=>Guard(action);return b;
 }
 static void Guard(Action a){
  try{Cursor.Current=Cursors.WaitCursor;a();}
  catch(Exception e){MessageBox.Show(e.Message,SignalLabInfo.Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  finally{Cursor.Current=Cursors.Default;}
 }
 static Label TextLabel(string s){return new Label{Text=s,AutoSize=true,Padding=new Padding(0,7,0,0)};}
 static FlowLayoutPanel Row(params Control[] controls){
  var f=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Top,WrapContents=true};
  f.Controls.AddRange(controls);return f;
 }
 static Control Wide(Control c,int w){c.Width=w;c.Margin=new Padding(3,6,3,3);return c;}
 static string SaveAs(string file,string ext){
  using(var dlg=new SaveFileDialog{Filter=ext+"|*."+ext,FileName=file+"."+ext,DefaultExt=ext,AddExtension=true}){
   dlg.FileOk+=(o,e)=>{
    var suffix=Path.GetExtension(dlg.FileName).ToLowerInvariant();
    if(suffix=="."+ext||ext=="tif"&&suffix==".tiff"||ext=="jpg"&&suffix==".jpeg")return;
    e.Cancel=true;MessageBox.Show("请使用 ."+ext+" 扩展名，或返回修改文件格式。",SignalLabInfo.Name);
   };
   return dlg.ShowDialog()==DialogResult.OK?dlg.FileName:null;
  }
 }
 static string[] Open(string filter,bool many=false){
  using(var dlg=new OpenFileDialog{Filter=filter,Multiselect=many})return dlg.ShowDialog()==DialogResult.OK?dlg.FileNames:new string[0];
 }
 const string Files="数据文件 (CSV / TSV / TXT)|*.csv;*.tsv;*.txt|全部文件|*.*";
 public MainForm(){
  kind.Items.AddRange(new[]{"公式","移动平均","低通滤波","求导","积分"});
  kind.SelectedIndexChanged+=(o,e)=>{
   int i=kind.SelectedIndex;
   hint.Text=new[]{"示例   if([状态]==1, [速度], -[速度])     双击信号可插入列名，t 表示时间",
    "参数为向后滑动的窗口点数，忽略缺失值","参数为截止频率 (Hz)，时间单位应为秒",
    "按相邻采样时间差求导，首点留空","按梯形法积分，缺失区间跳过"}[i];
   arg.Enabled=i==1||i==2;arg.Text=i==1?"5":i==2?"1":"0";
  };kind.SelectedIndex=0;
  BuildWindow();
 }
 void Demo(){
  string sample=Path.Combine(Root,"demo.csv");
  if(!OpenData(sample,Data.Load(sample)))return;
  Apply(Plot.Read(Path.Combine(Root,"demo.json")));
  SelectView(plan.Charts[0],true);
  ShowHints();
 }
 void SavePhases(){
  Need();var f=SaveAs("任务阶段","csv");if(f==null)return;
  File.WriteAllLines(f,new[]{"阶段,开始,结束,持续时间,样本数"+(data.Mapping==null?"":",开始时刻,结束时刻")}.Concat(data.Phases.Select(s=>
    "\""+s.Name.Replace("\"","\"\"")+"\","+Data.Num(data.T[s.Start])+","+Data.Num(data.T[s.End])+","+Data.Num(data.T[s.End]-data.T[s.Start])+","+(s.End-s.Start+1)+(data.Mapping==null?"":","+data.StampAt(s.Start)+","+data.StampAt(s.End)))),Encoding.UTF8);
 }
 void Need(){if(data==null)throw new Exception("请先打开数据");}
 void LoadFile(string file){
  if(file==null)return;
  if(ProjectFile.Matches(file)){OpenProject(file);return;}
  Data d;
  try{d=LoadingWindow.Run(this,"正在读取数据",file,report=>Data.Load(new TableSource(file),progress:report));}
  catch(Exception e){
   if(e is InvalidDataException||e.Message.StartsWith("时间列")||e.Message.StartsWith("缺少信号列")||e.Message.StartsWith("找不到数值列")){Import(file,e.Message);return;}
   throw;
  }
  OpenData(file,d);
 }
 bool OpenData(string file,Data d){
  if(!LeaveProject())return false;
  Remember();project=null;
  bool prepared=data==null&&plan.Charts.Count>0;
  if(!prepared&&data!=null)plan=new Template();
  path=file;data=d;plan.Table=d.Table;plan.Timing=d.Timing;plan.Calendar=d.InputCalendar;plan.Time=d.InputTime;plan.Scale=d.InputScale;plan.ByRow=d.InputByRow;
  enlarged=null;hideFormula();
  name.Clear();expr.Clear();RefreshLists();
  if(!prepared&&columns.Items.Count>0)AddView(Signals().Where(s=>s!=d.RawTimeKey&&s!=d.AuxKey).Take(2).ToArray(),null);
  if(string.Equals(Path.GetExtension(file),".txt",StringComparison.OrdinalIgnoreCase))
   status.Text=(d.TimeNote==""?"":d.TimeNote+"   ·   ")+Path.GetFileName(file)+"  ·  "+d.TableDescription+"  ·  "+d.T.Length.ToString("N0")+" 行  ·  "+(d.Y.Count-1)+" 个信号";
  else if(d.TimeNote!="")ShowHints();
  return true;
 }
 void RefreshLists(){
  ResetStageHistory();signalHistory.Clear();
  removedCharts.Clear();restoreChart.Visible=false;
  focusMode=false;signalMode=0;StyleTabs();
  signalPane.Visible=playerPane.Visible=true;
  UpdateTitle();
  reading.Cursor=data.Mapping==null?Cursors.Default:Cursors.Hand;reading.ForeColor=data.Mapping==null?Ink:SignalLabStyle.Blue;
  marked.Clear();search.Clear();Filter();
  changing=true;
  phase.Items.Clear();phase.Items.AddRange(data.Phases.ToArray());phase.SelectedIndex=0;
  phase.Parent.Visible=phase.Items.Count>1;
  changing=false;RefreshCharts(plan.Active);
  RefreshProbes();ShowHints();
 }
 void RefreshCharts(int index=-1){
  if(index<0||index>=plan.Charts.Count||plan.Charts[index].Parked)index=plan.Charts.FindIndex(c=>!c.Parked);
  plan.Active=index;Preview();
  SelectView(ActiveChart,true);
 }
 void Browse(){
  using(var dialog=new Library(Signals())){
   if(dialog.ShowDialog(this)==DialogResult.OK){expr.SelectedText=dialog.Result;expr.Focus();}
  }
 }
 void Draw(){
  Need();var cols=Picked();
  if(cols.Length==0)throw new Exception("请勾选信号");
  AddView(cols,null);
 }
 Span Selected(){Need();return (Span)phase.SelectedItem;}
 readonly Stack<Tuple<int,PanelSpec>> removedCharts=new Stack<Tuple<int,PanelSpec>>();
 readonly Button restoreChart=new Button{Text="恢复图表",AutoSize=false,Width=99,Dock=DockStyle.Right,
  FlatStyle=FlatStyle.Flat,ForeColor=Accent,Cursor=Cursors.Hand,Visible=false};
 void RemoveChart(){
  if(ActiveChart==null)return;
  int position=plan.Active;
  removedCharts.Push(Tuple.Create(position,ActiveChart));
  plan.Charts.RemoveAt(position);restoreChart.Visible=true;
  RefreshCharts(Math.Min(position,plan.Charts.Count-1));
 }
 void RestoreChart(){
  if(removedCharts.Count==0)return;
  var last=removedCharts.Pop();var chart=last.Item2;
  int position=Math.Min(last.Item1,plan.Charts.Count);
  chart.Title=UniqueTitle(chart.Title);chart.Parked=false;enlarged=null;
  plan.Charts.Insert(position,chart);restoreChart.Visible=removedCharts.Count>0;
  RefreshCharts(position);
 }
 void Compute(){
  Need();double value;
  if(!double.TryParse(arg.Text,out value)||!Data.Ok(value)||value<0)throw new Exception("请输入有效的非负参数");
  string formula=expr.Text.Trim();
  Commit(new Recipe{Name=name.Text.Trim(),Expr=formula,Arg=value,Kind=kind.Text},0,null);
  name.Clear();
 }
 void ProcessData(string start=null){
  Need();StopPlay();
  if(Signals().Length==0)throw new Exception("请先在左侧右键菜单中恢复需要的信号。");
  var preferred=SelectedSignals().Concat(Picked()).Distinct().ToArray();
  if(preferred.Length==0&&start=="SWITCH"){
   var stage=plan.Steps.LastOrDefault(s=>s.ActiveStage&&s.Kind=="条件分段"&&data.Y.ContainsKey(s.Name));
   if(stage!=null)preferred=new[]{stage.Name};
  }
  using(var dialog=new Processing(data,preferred,ViewRange(),data.ByRow,start)){
   if(dialog.ShowDialog(this)==DialogResult.OK)Commit(dialog.Result,dialog.Destination,dialog.CompareSignal);
  }
 }
 void Commit(Recipe r,int destinationIndex,string compareKey){
  if(r.IsStage){SaveStage(null,r);return;}
  data.Apply(r);plan.Steps.Add(r);
  marked.Clear();marked.Add(r.Name);search.Clear();SetSignalMode(0);
  RefreshProbes();
  if(destinationIndex==1&&plan.Active>=0){
   AddTo(Current(),new[]{r.Name});
  }else if(destinationIndex!=2){
   AddPanel(new PanelSpec{Title=UniqueTitle(r.Name),GeneratedFor=r.Name,Columns=compareKey==null?new[]{r.Name}:new[]{compareKey,r.Name}});
  }
  status.Text="已新增 "+r.Name+"     |     "+data.Y[r.Name].Count(Data.Ok)+" 个有效值";
 }
 void Apply(Template t,bool replace=false){
  Need();
  var source=data;var file=path;bool portable=project!=null;
  var d=LoadingWindow.Run(this,"正在应用分析模板",file,()=>
   portable||!Path.IsPathRooted(file)||!File.Exists(file)?source.ApplyToSnapshot(t):Plot.Run(file,t));
  if(replace)Remember();data=d;plan=t;RefreshLists();RestorePins(t.Cursors);
 }
 void SavePlan(){Need();string f=SaveAs("分析模板","json");if(f!=null){plan.Cursors=PinSnapshot();Plot.Write(f,plan);}}
 void LoadPlan(){string f=Open("分析模板|*.json").FirstOrDefault();if(f!=null)Apply(Plot.Read(f),true);}
 void SaveData(){var s=Selected();string f=SaveAs("计算数据_"+Plot.Safe(s.Name),"csv");if(f!=null)data.Save(f,s);}
 bool ChooseImage(Template t,Data source,PanelSpec chart,Span range,IEnumerable<CursorStamp> pins,bool many){
  StopPlay();
  using(var dlg=new ExportDialog(source,chart,range,pins,t.Output,many)){
   if(dlg.ShowDialog(this)!=DialogResult.OK)return false;
   t.Output=dlg.Result;return true;
  }
 }
 void SaveImage(){
  var chart=Current();
  if(chart.Columns.Length==0||chart.Columns.All(k=>chart.Hidden.Contains(k)))throw new Exception("请至少显示一条曲线");
  var range=ViewRange();
  var pins=PinSnapshot();
  if(!ChooseImage(plan,data,chart,range,pins,false))return;
  string f=SaveAs(Plot.Safe(chart.Title+"_"+phase.Text),plan.Output.Format);
  if(f==null)return;
  string png=Plot.SaveFigure(f,data,chart,range,pins,plan.Output);
  status.Text="已导出 "+f+(png==null?"":" 和 "+Path.GetFileName(png));
 }
 static string Folder(){
  using(var dlg=new FolderBrowserDialog{Description="选择输出目录，将自动新建子文件夹"}){
   if(dlg.ShowDialog()!=DialogResult.OK)return null;
   return Path.Combine(dlg.SelectedPath,"PJ_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
  }
 }
 void All(){
  Need();if(!plan.Charts.Any(c=>c.Columns.Length>0))throw new Exception("请先出图");
  var pins=PinSnapshot();
  var chart=ActiveChart!=null&&ActiveChart.Columns.Length>0?ActiveChart:plan.Charts.First(c=>c.Columns.Length>0);
  if(!ChooseImage(plan,data,chart,data.Phases[0],pins,true))return;
  string f=Folder();if(f!=null)status.Text="已导出 "+Plot.Export(f,data,plan.Charts,data.Phases,pins,plan.Output)+" 张图至 "+f;
 }
 void Batch(){
  string file=Open("分析模板|*.json").FirstOrDefault();if(file==null)return;
  var t=Plot.Read(file);var files=Open(Files,true);if(files.Length==0)return;
  Data sample=null;
  try{sample=LoadingWindow.Run(this,"正在读取首份数据",files[0],()=>Plot.Run(files[0],t));}catch(Exception){/* Keep per-file errors in the batch log. */}
  if(!ChooseImage(t,sample,t.Charts.FirstOrDefault(p=>p.Columns.Length>0),sample==null?null:sample.Phases[0],t.Cursors,true))return;
  string root=Folder();if(root==null)return;
  Directory.CreateDirectory(root);
  int n=0,errors=0,total=0;
  var log=new List<string>();
  foreach(string input in files){
   try{
    var d=input==files[0]&&sample!=null?sample:LoadingWindow.Run(this,"正在读取数据  "+(n+1)+" / "+files.Length,input,()=>Plot.Run(input,t));
    string f=Path.Combine(root,(++n)+"_"+Plot.Safe(Path.GetFileNameWithoutExtension(input)));
    total+=Plot.Export(f,d,t.Charts,d.Phases,t.Cursors,t.Output);d.Save(Path.Combine(f,"数据.csv"),d.Phases[0]);
    log.Add("完成 "+input+(d.TimeNote==""?"":"  ·  "+d.TimeNote));
   }catch(Exception e){errors++;log.Add("失败 "+input+"  "+e.Message);}
  }
  File.WriteAllLines(Path.Combine(root,"批处理记录.txt"),log,Encoding.UTF8);
  status.Text="共 "+total+" 张图，失败 "+errors+" 个文件。记录见 "+root;
 }
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==1&&args[0]=="--associate")return ProjectAssociation.Register(false)?0:2;
  using(var splash=new LoadingWindow("正在启动工作台")){
   splash.Show();splash.Update();
   ProjectAssociation.OnLaunch();
   var form=new MainForm{Opacity=0};
   var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   form.Shown+=(o,e)=>{
    try{
     form.StartWorkspace(SignalLabInfo.Workspace(local),args.Length>0?args[0]:null,SignalLabInfo.LegacyWorkspace(local));
     form.Refresh();
    }finally{
     form.Opacity=1;splash.Close();
    }
    form.CheckUpdates(true);
   };
   Application.Run(form);form.RestartIfUpdated();return 0;
  }
 }
}
