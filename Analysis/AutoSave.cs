using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class MainForm {
 WorkspaceStore storage;
 readonly Label savedLabel=new Label{Dock=DockStyle.Right,Width=163,Visible=false,TextAlign=ContentAlignment.MiddleRight,
  Font=new Font("Microsoft YaHei UI",9),AutoEllipsis=true,UseMnemonic=false};
 readonly Timer saveTimer=new Timer{Interval=1000};
 readonly ToolTip saveTip=new ToolTip();
 Task pendingSave;
 string lastSaved,pendingJson;
 int ticksToSave;
 bool savingFailed,restoring;
 const int SaveInterval=5;
 bool HasWorkspace{get{return data!=null||plan.Charts.Count!=0;}}
 bool Autosaving{get{return storage!=null&&storage.Enabled;}}
 void SaveStatus(string title,string detail,bool error=false){
  savedLabel.Text=title;savedLabel.ForeColor=error?Color.Firebrick:SignalLabStyle.Teal;
  saveTip.SetToolTip(savedLabel,detail);
  savedLabel.Visible=true;savedLabel.Cursor=Autosaving?Cursors.Hand:Cursors.Default;
 }
 void SaveProblem(Exception ex){
  savingFailed=true;
  SaveStatus("自动保存失败 · 点击重试",ex.Message,true);
  status.Text="工作区未保存。"+ex.Message;
 }
 void AddWorkspaceMenu(ToolStripDropDownItem open){
  var entry=new ToolStripMenuItem("工作区");
  open.DropDownItems.Add(entry);
  Command(entry.DropDownItems,"启用工程双击打开",EnableDoubleClick);
  Divide(entry.DropDownItems);
  var mode=Command(entry.DropDownItems,"自动保存并在启动时恢复",()=>SetAutoSave(!Autosaving));
  var now=Command(entry.DropDownItems,"立即保存工作区",SaveNow,"Ctrl+Shift+S");
  Divide(entry.DropDownItems);
  var clear=Command(entry.DropDownItems,"清除本地工作区并关闭自动保存…",()=>{
   if(MessageBox.Show(this,"清除本机保存的工作区及备份，并关闭自动保存？\r\n当前窗口和原始文件会保留。","清除本地工作区",
    MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   WaitBeforeChange();storage.Clear();File.Delete(recentFile);lastSaved=null;savingFailed=false;ShowMode();
  });
  mode.ToolTipText="每 5 秒检查变化，退出时保存到本机。包含信号数据和计算结果。";
  entry.DropDownOpening+=(o,e)=>{
   mode.Checked=Autosaving;mode.Enabled=clear.Enabled=storage!=null;
   now.Enabled=Autosaving&&HasWorkspace;
  };
 }
 void ShowMode(){
  if(Autosaving)SaveStatus("自动保存已开启","每 5 秒检查工作区，关闭窗口前再次保存。单击可立即保存。");
  else SaveStatus("自动保存已关闭","可在“打开数据 → 工作区”中启用。");
 }
 void InitSaveControls(Panel footer){
  footer.Controls.Add(savedLabel);savedLabel.BringToFront();
  // Dock the status text last so that it leaves room for both right-hand labels.
  status.BringToFront();
  savedLabel.Click+=(o,e)=>{if(Autosaving)Guard(SaveNow);};
  saveTimer.Tick+=(o,e)=>SaveTick();
  FormClosing+=(o,e)=>{
   if(restoring||e.Cancel||restartPath!=null)return;
   if(e.CloseReason==CloseReason.UserClosing){
    try{if(!LeaveProject()){e.Cancel=true;return;}}
    catch(Exception ex){e.Cancel=true;MessageBox.Show(this,ex.Message,"工程未保存",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
   }
   if(!Autosaving)return;
   try{FlushWorkspace();}
   catch(Exception ex){
    SaveProblem(ex);
    if(e.CloseReason==CloseReason.UserClosing&&MessageBox.Show(this,"保存工作区失败。"+ex.Message+
     "\r\n\r\n仍要退出吗？选择“否”可返回窗口处理后重试。","工作区未保存",MessageBoxButtons.YesNo,
     MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)e.Cancel=true;
   }
  };
  FormClosed+=(o,e)=>{
   saveTimer.Stop();
   if(storage!=null){WaitBeforeChange();storage.Dispose();storage=null;}
   saveTimer.Dispose();saveTip.Dispose();
  };
 }
 void StartWorkspace(string folder,string requestedFile,string priorFolder=null){
  restoring=true;recentFile=Path.Combine(folder,"recent-projects.txt");
  try{
   try{
    storage=LoadingWindow.Run(this,"正在准备本地工作区",null,()=>{
     if(priorFolder!=null)SignalLabInfo.ImportWorkspace(priorFolder,folder);
     return new WorkspaceStore(folder);
    });
   }
   catch(Exception ex){
    SaveStatus("此窗口未开启自动保存","请检查其他运行中的 "+SignalLabInfo.Name+" 窗口和目录写入权限。"+ex.Message,true);
   }
   if(storage!=null)ShowMode();
   // An explicitly opened file takes priority over startup recovery.
   if(requestedFile!=null)Guard(()=>LoadFile(requestedFile));
   if(!Autosaving||data!=null)return;
   UseWaitCursor=true;
   Data source=null;
   var s=LoadingWindow.Run(this,"正在恢复上次工作区",null,()=>storage.Load(out source));
   if(s==null)return;
   InstallWorkspace(s,source);
   if(!storage.UsedBackup)lastSaved=CaptureWorkspace().Json;
   string title=storage.UsedBackup?"已从备份恢复":"已恢复上次工作区";
   SaveStatus(title,"已从本机快照恢复。单击立即保存。");
   if(source!=null)ShowHints();else status.Text="空白视图    ·    "+plan.Charts.Count+" 张图";
  }catch(Exception ex){
   SaveStatus("工作区恢复失败",ex.Message,true);status.Text=ex.Message;
  }finally{
   UseWaitCursor=false;restoring=false;
   ticksToSave=SaveInterval;saveTimer.Start();
  }
 }
 void WaitBeforeChange(){
  try{FinishWrite();}catch(Exception ex){SaveProblem(ex);}
 }
 void SetAutoSave(bool enable){
  if(storage==null)return;
  WaitBeforeChange();
  storage.Enable(enable);lastSaved=null;savingFailed=false;ShowMode();
  if(enable&&HasWorkspace)SaveNow();
 }
 void FinishWrite(){
  var task=pendingSave;
  if(task==null)return;
  pendingSave=null;
  task.GetAwaiter().GetResult();
  lastSaved=pendingJson;pendingJson=null;savingFailed=false;
  ShowSaved();
 }
 void ShowSaved(){
  SaveStatus("本机已保存  "+DateTime.Now.ToString("HH:mm:ss"),"工作区已保存在本机，单击可立即保存。");
 }
 void BeginWrite(WorkspacePacket packet){
  pendingJson=packet.Json;
  SaveStatus("正在保存…","正在后台保存本地工作区。");
  var sink=storage;
  pendingSave=Task.Run(()=>sink.Write(packet));
 }
 void SaveTick(){
  if(restoring||IsDisposed||Disposing)return;
  try{
   if(project!=null&&!changing)UpdateTitle(DirtyProject());
   if(!Autosaving)return;
   if(pendingSave!=null){
    if(!pendingSave.IsCompleted)return;
    FinishWrite();
   }
   if(!HasWorkspace||changing||--ticksToSave>0)return;
   ticksToSave=SaveInterval;
   var packet=CaptureWorkspace();
   if(savingFailed||!ProjectFile.SameManifest(packet.Json,lastSaved))BeginWrite(packet);
   else lastSaved=packet.Json;
  }catch(Exception ex){ticksToSave=SaveInterval;SaveProblem(ex);}
 }
 void FlushWorkspace(){
  if(!Autosaving)return;
  // Finish an older background write first, then capture the newest changes on the UI thread.
  WaitBeforeChange();
  if(!HasWorkspace)return;
  var packet=CaptureWorkspace();
  if(!savingFailed&&ProjectFile.SameManifest(packet.Json,lastSaved))return;
  BeginWrite(packet);FinishWrite();
 }
 void SaveNow(){
  if(!Autosaving){status.Text="此窗口未启用自动保存。可在“打开数据 → 工作区”中查看。";return;}
  if(!HasWorkspace){status.Text="请先打开数据或添加视图。";return;}
  try{FlushWorkspace();ShowSaved();ticksToSave=SaveInterval;}
  catch(Exception ex){SaveProblem(ex);throw;}
 }
}
