using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

partial class MainForm {
 const string Projects=SignalLabInfo.Name+" 工程 (*.csvproj)|*.csvproj";
 const string Openable="工程和数据|*.csvproj;*.csv;*.tsv;*.txt|"+Projects+"|"+Files;
 readonly ConditionalWeakTable<double[],string> standaloneIds=new ConditionalWeakTable<double[],string>();
 ProjectLink project;
 string recentFile;
 bool DirtyProject(){
  return project!=null&&data!=null&&project.Revision!=ProjectFile.Revision(CollectWorkspace(null,true));
 }
 void UpdateTitle(bool changed=false){
  if(data!=null){
   Text=(changed?"* ":"")+Path.GetFileName(project==null?path:project.File)+"    ·    "+SignalLabInfo.Name;
   brandLabel.Text=SignalLabInfo.Name+(changed?" *":"");
   brandLabel.ToolTipText=Text;
  }
 }
 void AddProjectMenu(ToolStripDropDownItem open){
  var file=open.DropDownItems;
  Command(file,"打开工程…",ChooseProject);
  var recent=new ToolStripMenuItem("最近工程");file.Add(recent);
  var save=Command(file,"保存工程",()=>SaveProject(false),"Ctrl+S");
  var copy=Command(file,"工程另存为…",()=>SaveProject(true),"F12");
  save.ToolTipText="将数据、计算结果、图表、游标和任务分段打包为一个文件";
  copy.ToolTipText="另建一个独立工作区，之后的修改只保存到新文件";
  open.DropDownOpening+=(o,e)=>{
   save.Enabled=copy.Enabled=data!=null;
   save.Text=project==null?"保存工程…":"保存工程";
   var m=recent.DropDownItems;ClearMenu(m);
   foreach(string item in ReadRecent()){
    string target=item;
    var entry=Command(m,Path.GetFileName(target).Replace("&","&&"),()=>OpenProject(target));
    entry.ToolTipText=target;
   }
   recent.Enabled=m.Count!=0;
   if(recent.Enabled){Divide(m);Command(m,"清空最近记录",()=>File.Delete(recentFile));}
  };
  Divide(file);
 }
 string[] ReadRecent(){
  try{
   if(Autosaving&&File.Exists(recentFile))return File.ReadLines(recentFile).Where(ProjectFile.Matches).Take(8).ToArray();
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return new string[0];
 }
 void RememberProject(){
  if(!Autosaving||project==null)return;
  try{
   var files=new[]{project.File}.Concat(ReadRecent()).Distinct(StringComparer.OrdinalIgnoreCase).Take(8);
   File.WriteAllLines(recentFile,files);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void ChooseProject(){
  var file=Open(Projects).FirstOrDefault();
  if(file!=null)OpenProject(file);
 }
 void OpenProject(string file){
  Data restored=null;
  Func<SavedWorkspace> read=()=>ProjectFile.Read(file,out restored);
  var state=LoadingWindow.Run(this,"正在打开工程",file,read);
  var old=project;
  if(!LeaveProject())return;
  // Saving the open document at the prompt may have superseded the bytes just read.
  if(project!=null&&project!=old&&SamePath(project.File,file))state=LoadingWindow.Run(this,"正在重新读取工程",file,read);
  Remember();
  InstallWorkspace(state,restored);
  project.Revision=ProjectFile.Revision(CollectWorkspace(null,true));
  RememberProject();UpdateTitle();
  status.Text=(data.TimeNote==""?"":data.TimeNote+"   ·   ")+"已打开工程    ·    "+Path.GetFileName(file)+"    ·    "+data.T.Length.ToString("N0")+" 行    ·    "+plan.Charts.Count+" 张图";
 }
 static bool SamePath(string a,string b){
  return string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
 }
 void WriteProject(string file){
  Need();
  var packet=new WorkspacePacket();
  var state=CollectWorkspace(packet,true);
  bool current=project!=null&&SamePath(project.File,file);
  project=ProjectFile.Save(file,state,packet,current?project.Checksum:null);
  UpdateTitle();RememberProject();
  status.Text="工程已保存    ·    "+project.File;
 }
 bool SaveProject(bool copy){
  Need();StopPlay();
  string file=project==null?null:project.File;
  if(file==null||copy){
   using(var dialog=new SaveFileDialog{Filter=Projects,DefaultExt="csvproj",AddExtension=true,OverwritePrompt=true,
     Title=copy?"工程另存为":"保存工程",FileName=Path.GetFileNameWithoutExtension(file??path)+(file==null?"":" - 副本")+".csvproj"}){
    if(file!=null&&Directory.Exists(Path.GetDirectoryName(file)))dialog.InitialDirectory=Path.GetDirectoryName(file);
    if(dialog.ShowDialog(this)!=DialogResult.OK)return false;
    file=dialog.FileName;
   }
  }
  WriteProject(file);
  return true;
 }
 bool LeaveProject(){
  if(!DirtyProject())return true;
  StopPlay();
  var choice=MessageBox.Show(this,"是否将修改保存到「"+Path.GetFileName(project.File)+"」？\r\n选择“否”会保留原工程文件。", 
   "工程尚未保存",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
  if(choice==DialogResult.Cancel)return false;
  if(choice==DialogResult.Yes)return SaveProject(false);
  // Declined edits can still be recovered locally, without targeting the original on a later Ctrl+S.
  project=null;UpdateTitle();return true;
 }
 void EnableDoubleClick(){
  bool ok=ProjectAssociation.Register(true);
  MessageBox.Show(this,ok?"已为当前用户启用。现在可以双击 .csvproj 工程文件。":
   "Windows 已有其他默认程序。请右键工程文件，选择“打开方式”，选中 "+SignalLabInfo.Name+".exe 并设为始终使用。",
   "工程双击打开",MessageBoxButtons.OK,MessageBoxIcon.Information);
 }
}

// Keep the loaded timeline and raw numeric columns when reapplying a template to a portable project.
partial class Data {
 internal Data ApplyToSnapshot(Template t){
  var serializer=SavedWorkspace.Serializer();
  if(t.Timing!=null&&serializer.Serialize(t.Timing)!=serializer.Serialize(Timing)||t.ByRow!=InputByRow||t.Calendar==null&&InputCalendar==null&&
     ((!string.IsNullOrEmpty(t.Time)&&t.Time!=InputTime)||t.Scale!=InputScale)||
     (t.Calendar==null)!=(InputCalendar==null)||InputCalendar!=null&&!InputCalendar.Fields().SequenceEqual(t.Calendar.Fields()))
   throw new InvalidDataException("模板与工程的时间轴不同。若要重新指定时间列，请重新导入源文件。");
  var copy=new Data{Timing=Timing,AuxPeriod=AuxPeriod,NoCalendar=NoCalendar,Calibrated=Calibrated,Time=Time,T=T,ByRow=ByRow,Origin=Origin,Utc=Utc,InputScale=InputScale,InputCalendar=InputCalendar,Table=Table,
   EstimatedTimes=EstimatedTimes,FirstBackstep=FirstBackstep,RestartRows=RestartRows,Breaks=Breaks,GapCount=GapCount,LargestGap=LargestGap,LargestGapAt=LargestGapAt,FallbackTime=FallbackTime,SamplePeriod=SamplePeriod};
  if(InputCalendar!=null){
   var json=SavedWorkspace.Serializer();
   copy.InputCalendar=json.Deserialize<CalendarMapping>(json.Serialize(InputCalendar));copy.InputCalendar.ShowClock=t.Calendar.ShowClock;
  }
  t.Timing=Timing;t.Table=Table;t.Calendar=copy.InputCalendar;t.Time=InputTime;t.Scale=InputScale;
  foreach(string key in originalOrder.Union(Y.Keys).Union(Removed.Keys))
   if(!Inputs.ContainsKey(key)&&(Y.ContainsKey(key)||Removed.ContainsKey(key)))copy.Y.Add(key,Original(key));
  copy.Phases.AddRange(Phases.Where(p=>p.Rule==null));
  foreach(var step in t.Steps)copy.Apply(step);
  if(t.DeletedSignals!=null)copy.RemoveSignals(t.DeletedSignals);
  Plot.ValidateCharts(copy,t);return copy;
 }
}

static class ProjectAssociation {
 const string Type=SignalLabInfo.Name+".Project.1";
 const string PriorType=SignalLabInfo.LegacyId+".Project.1";
 const string Classes=@"Software\Classes\";
 [DllImport("shell32.dll")]
 static extern void SHChangeNotify(int change,uint flags,IntPtr first,IntPtr second);
 internal static string Command(string exe){return "\""+exe+"\" \"%1\"";}
 static string Value(RegistryKey root,string key,string name=null){
  using(var k=root.OpenSubKey(key))return k==null?null:k.GetValue(name) as string;
 }
 static void Set(string key,string value){
  using(var k=Registry.CurrentUser.CreateSubKey(Classes+key))k.SetValue("",value,RegistryValueKind.String);
 }
 internal static bool CanRegister(string value){
  return string.IsNullOrEmpty(value)||value==Type||value==PriorType;
 }
 static void WriteHandler(string type,string exe){
  Set(type,SignalLabInfo.Name+" 工程");
  Set(type+@"\DefaultIcon","\""+exe+"\",0");
  Set(type+@"\shell\open\command",Command(exe));
 }
 public static bool Register(bool explicitRequest){
  const string ext=ProjectFile.Extension,action=Type+@"\shell\open\command";
  var chosen=Value(Registry.CurrentUser,@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\"+ext+@"\UserChoice","ProgId");
  var owner=Value(Registry.ClassesRoot,ext);
  if(!CanRegister(chosen)||!CanRegister(owner))return false;
  string exe=Application.ExecutablePath,cmd=Command(exe);
  string old=Value(Registry.ClassesRoot,action);
  bool priorChoice=chosen==PriorType;
  if(old==cmd&&owner==Type&&(!priorChoice||Value(Registry.ClassesRoot,PriorType+@"\shell\open\command")==cmd))return true;
  if(!explicitRequest&&!string.IsNullOrEmpty(old)&&old!=cmd)return false;
  WriteHandler(Type,exe);
  // A previous explicit Windows choice still uses its original ProgID.
  if(priorChoice||owner==PriorType)WriteHandler(PriorType,exe);
  Set(ext,Type);
  SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
  return true;
 }
 internal static void OnLaunch(){
  // Never override a user's existing choice. Portable or locked-down PCs can use Open With.
  try{Register(false);}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(IOException){}
 }
}
