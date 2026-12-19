using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Diagnostics;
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
  using(var dlg=new SaveFileDialog{Filter=ext+"|*."+ext,FileName=file,DefaultExt=ext})return dlg.ShowDialog()==DialogResult.OK?dlg.FileName:null;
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
  if(!OpenData(sample,Data.Load(sample),1,false))return;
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
  try{d=Data.Load(file);}
  catch(Exception e){
   if(e is InvalidDataException||e.Message.StartsWith("时间列")||e.Message.StartsWith("缺少信号列")||e.Message.StartsWith("找不到数值列")){Import(file,e.Message);return;}
   throw;
  }
  OpenData(file,d,d.InputScale,false);
 }
 bool OpenData(string file,Data d,double scale,bool byRow){
  if(!LeaveProject())return false;
  Remember();project=null;
  bool prepared=data==null&&plan.Charts.Count>0;
  if(!prepared)plan=new Template();
  path=file;data=d;plan.Table=d.Table;plan.Calendar=d.Mapping;plan.Time=d.Time;plan.Scale=scale;plan.ByRow=byRow;
  enlarged=null;hideFormula();
  name.Clear();expr.Clear();RefreshLists();
  if(!prepared&&columns.Items.Count>0)AddView(Signals().Take(2).ToArray(),null);
  if(string.Equals(Path.GetExtension(file),".txt",StringComparison.OrdinalIgnoreCase))
   status.Text=Path.GetFileName(file)+"  ·  "+d.TableDescription+"  ·  "+d.T.Length.ToString("N0")+" 行  ·  "+(d.Y.Count-1)+" 个信号";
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
  using(var dialog=new Processing(data,preferred,ViewRange(),plan.ByRow,start)){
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
 void Apply(Template t,bool replace=false){Need();var d=project!=null||!Path.IsPathRooted(path)||!File.Exists(path)?data.ApplyToSnapshot(t):Plot.Run(path,t);if(replace)Remember();data=d;plan=t;RefreshLists();RestorePins(t.Cursors);}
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
  Plot.SaveFigure(f,data,chart,range,pins,plan.Output);
  status.Text="已导出 "+f;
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
  try{sample=Plot.Run(files[0],t);}catch(Exception){/* Keep per-file errors in the batch log. */}
  if(!ChooseImage(t,sample,t.Charts.FirstOrDefault(p=>p.Columns.Length>0),sample==null?null:sample.Phases[0],t.Cursors,true))return;
  string root=Folder();if(root==null)return;
  Directory.CreateDirectory(root);
  int n=0,errors=0,total=0;
  var log=new List<string>();
  foreach(string input in files){
   try{
    var d=input==files[0]&&sample!=null?sample:Plot.Run(input,t);
    string f=Path.Combine(root,(++n)+"_"+Plot.Safe(Path.GetFileNameWithoutExtension(input)));
    total+=Plot.Export(f,d,t.Charts,d.Phases,t.Cursors,t.Output);d.Save(Path.Combine(f,"数据.csv"),d.Phases[0]);
    log.Add("完成 "+input);
   }catch(Exception e){errors++;log.Add("失败 "+input+"  "+e.Message);}
  }
  File.WriteAllLines(Path.Combine(root,"批处理记录.txt"),log,Encoding.UTF8);
  status.Text="共 "+total+" 张图，失败 "+errors+" 个文件。记录见 "+root;
 }
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==1&&args[0]=="--associate")return ProjectAssociation.Register(false)?0:2;
  if(args.Length==2&&(args[0]=="--test-dialogs"||args[0]=="--test-screen"||args[0]=="--test-tables"||args[0]=="--test-standalone"||args[0]=="--test"||args[0]=="--test-session"||args[0]=="--test-reopen"||args[0]=="--test-project")){
   // Run popups, capture and form teardown on the same WinForms message loop as a regular session.
   Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
   Exception failure=null;
   EventHandler start=null;
   start=(o,e)=>{
    Application.Idle-=start;
    try{
     if(args[0]=="--test-session")SessionTests(args[1]);
     else if(args[0]=="--test-reopen")ReopenSessionTest(args[1]);
     else if(args[0]=="--test-project")ProjectTests(args[1]);
     else if(args[0]=="--test-standalone")StandaloneProjectTest(args[1]);
     else if(args[0]=="--test-tables")TableTests(args[1]);
     else if(args[0]=="--test-screen")ScreenTests(args[1]);
     else if(args[0]=="--test-dialogs")DialogTests(args[1]);
     else Tests.Run(args[1]);
    }catch(Exception ex){failure=ex;}
    finally{Application.ExitThread();}
   };
   Application.Idle+=start;
   try{Application.Run();}catch(Exception ex){failure=ex;}
   if(failure!=null){File.WriteAllText(Path.Combine(args[1],"error.txt"),failure.ToString());return 1;}
   File.WriteAllText(Path.Combine(args[1],"PASS.txt"),"PASS");
   return 0;
  }
  ProjectAssociation.OnLaunch();
  var form=new MainForm();
  var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  form.Shown+=(o,e)=>form.StartWorkspace(SignalLabInfo.Workspace(local),args.Length>0?args[0]:null,
   SignalLabInfo.LegacyWorkspace(local));
  form.Shown+=(o,e)=>form.CheckUpdates(true);
  Application.Run(form);form.RestartIfUpdated();return 0;
 }
 internal void Smoke(string file){
  Size=new Size(1040,730);Show();ScreenImage(Path.GetDirectoryName(file),"start");LoadFile(file);Application.DoEvents();
  expr.Text="[A]-[B]";name.Text="差值";Compute();
  if(plan.Charts.Count!=2||cards.Count!=2||view.Width<300||view.Height<150)throw new Exception("预览失败 "+view.Size);
  Undo();if(data.Y.ContainsKey("差值"))throw new Exception("撤销失败");
  for(int mode=0;mode<3;mode++){
   var chartCount=plan.Charts.Count;
   var original=Current().Columns.ToArray();
   Exception failure=null;
   using(var auto=new Timer{Interval=220}){
    auto.Tick+=(o,e)=>{
     var dlg=Application.OpenForms.OfType<Processing>().FirstOrDefault();
     if(dlg==null)return;
     auto.Stop();
     try{dlg.ClickApply(mode);}catch(Exception ex){failure=ex;dlg.Close();}
    };
    auto.Start();
    ProcessData("低通滤波");
   }
   if(failure!=null)throw failure;
   if(!data.Y.ContainsKey("低通滤波")||plan.Charts.Count!=chartCount+(mode==0?1:0)
      ||Current().Columns.Contains("低通滤波")!=(mode!=2))throw new Exception("应用模式 "+mode);
   Undo();
   if(data.Y.ContainsKey("低通滤波")||!Current().Columns.SequenceEqual(original))throw new Exception("撤销图表失败");
  }
  Demo();Application.DoEvents();if(view.Height<160||view.Width<450||plan.Active!=0||phase.Items.Count!=3)throw new Exception("小窗口测试失败");
  if(cards.Count!=3)throw new Exception("联动布局失败");
  var scope=cards[Current()].Plot;
  scope.TestGestures();
  phase.SelectedIndex=1;Application.DoEvents();
  if(clock.Span.Start!=76)throw new Exception("阶段定位失败");
  // A real pointer over the window can change the live tracker during DoEvents.
  clock.Track(clock.Span.Start);TogglePlay();Advance(1);StopPlay();
  if(clock.Index!=86)throw new Exception("回放定位失败");
  search.Text="速度";if(columns.Items.Count!=5)throw new Exception("筛选失败");search.Clear();
  phase.SelectedIndex=0;clock.Track(142);Size=new Size(1330,870);Application.DoEvents();
  using(var image=new Bitmap(Width,Height)){
   DrawToBitmap(image,new Rectangle(0,0,Width,Height));
   image.Save(Path.Combine(Path.GetDirectoryName(file),"ui.png"),ImageFormat.Png);
  }
  clock.Range(10,12);var region=ViewRange();
  if(region.Start!=100||region.End!=120)throw new Exception("区间转换失败");
  SaveStage(null,StageDialog.Timed("已选区间",data.T[region.Start],data.T[region.End]));Application.DoEvents();
  if(Selected().Start!=100||Selected().End!=120)throw new Exception("阶段保存失败");
  var current=Current();current.X="目标速度";current.Dots=true;Preview();Application.DoEvents();
  using(var image=new Bitmap(Width,Height)){
   DrawToBitmap(image,new Rectangle(0,0,Width,Height));
   image.Save(Path.Combine(Path.GetDirectoryName(file),"xy-ui.png"),ImageFormat.Png);
  }
  TestDashboard(Path.GetDirectoryName(file));
  TestCursors(Path.GetDirectoryName(file));
  TestChartTools(Path.GetDirectoryName(file));
  TestStages(Path.GetDirectoryName(file));
  TestSignalRemoval(Path.GetDirectoryName(file));
  TestPaper(Path.GetDirectoryName(file));
  TestAnnotations(Path.GetDirectoryName(file));
  TestStrokeStyles(Path.GetDirectoryName(file));
  TestLegendStyles(Path.GetDirectoryName(file));
  TestAllFonts(Path.GetDirectoryName(file));
  TestImageOutput(Path.GetDirectoryName(file));
  TestWorkflow(Path.GetDirectoryName(file));
  TestTimeImport(Path.GetDirectoryName(file));
  Close();
 }
}




