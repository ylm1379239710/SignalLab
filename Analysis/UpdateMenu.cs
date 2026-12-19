using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

partial class MainForm {
 static readonly string UpdateSetting=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
  SignalLabInfo.Name,"updates.off");
 bool AutoCheck{get{return !File.Exists(UpdateSetting);}}
 bool checking;
 string restartPath,restartProject;
 void ToggleUpdates(){
  SetUpdateChecks(UpdateSetting,!AutoCheck);
  status.Text=AutoCheck?"启动时将自动检查更新":"已关闭自动检查，仍可在帮助菜单中手动检查更新";
 }
 static void SetUpdateChecks(string file,bool enabled){
  if(enabled)File.Delete(file);
  else{
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   File.WriteAllText(file,"");
  }
 }
 void AddUpdateMenu(ToolStripItemCollection help){
  Divide(help);
  var check=Command(help,"检查更新…",()=>CheckUpdates(false),"v"+SignalLabUpdate.Current.ToString(3));
  var mode=Command(help,"启动时自动检查更新",ToggleUpdates);
  helpTool.DropDownOpening+=(o,e)=>{mode.Checked=AutoCheck;check.Enabled=!checking;};
 }
 async void CheckUpdates(bool startup){
  if(checking||startup&&!AutoCheck)return;
  checking=true;
  bool silent=startup;
  try{
   if(!startup)status.Text="正在检查 GitHub 更新…";
   var release=await SignalLabUpdate.Latest();
   if(IsDisposed||startup&&!AutoCheck)return;
   if(!Enabled){if(!startup)status.Text="请关闭对话框后重新检查更新";return;}
   string current="v"+SignalLabUpdate.Current.ToString(3);
   if(!release.NewerThan(SignalLabUpdate.Current)){
    if(!startup){
     status.Text="已完成更新检查";
     MessageBox.Show(this,"当前版本 "+current+"，没有可用的新版本。","检查更新");
    }
    return;
   }
   silent=false;
   status.Text="有新版本 "+release.tag_name;
   if(MessageBox.Show(this,"当前版本 "+current+"，发现新版本 "+release.tag_name+"。\r\n从 GitHub 下载并校验更新包？安装前会再次确认。",
    "SignalLab 更新",MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes)return;
   status.Text="正在下载并校验 "+release.tag_name+"…";
   var program=await release.Download();
   if(IsDisposed)return;
   status.Text="更新包已校验";
   if(!Enabled){status.Text="请关闭对话框后重新检查更新";return;}
   if(MessageBox.Show(this,"现在安装 "+release.tag_name+" 并重启？\r\n"+
    (Autosaving?"将保存当前工作区。":"如有未保存的数据，需要先保存为工程。")+
    "只替换主程序，旧版保留为 .bak。"+(previous==null?"":"\r\n若还需要上一份分析，请先取消并单独保存。"),
    "安装更新",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
   StopPlay();restartProject=null;
   if(Autosaving){
    if(!LeaveProject())return;
    FlushWorkspace();
   }else if(HasWorkspace){
    if(data==null){MessageBox.Show(this,"请先开启工作区自动保存，以保留空白视图。");return;}
    bool dirty=DirtyProject();
    if(dirty&&MessageBox.Show(this,"保存对当前工程的修改并继续更新？","保存工程",
     MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
    if((project==null||dirty)&&!SaveProject(false))return;
    restartProject=project.File;
   }
   string target=Application.ExecutablePath;
   release.Install(program,target);
   restartPath=target;
   Close();
  }catch(Exception ex){
   if(silent||IsDisposed)return;
   status.Text="更新未完成";
   if(MessageBox.Show(this,"更新未完成。"+ex.GetBaseException().Message+
    "\r\n\r\n是否打开 GitHub 发布页手动下载？","SignalLab 更新",MessageBoxButtons.YesNo,
    MessageBoxIcon.Warning)==DialogResult.Yes)Guard(()=>Process.Start(SignalLabUpdate.Releases+"/latest"));
  }finally{checking=false;}
 }
 void RestartIfUpdated(){
  if(restartPath==null)return;
  try{
   string args=restartProject==null?"":"\""+restartProject+"\"";
   Process.Start(new ProcessStartInfo(restartPath,args){UseShellExecute=false});
  }catch(Exception ex){
   string message="新版启动失败。"+ex.Message;
   try{File.Replace(restartPath+".bak",restartPath,null,true);message+="\r\n已恢复旧版，请重新打开程序。";}
   catch(Exception rollback){message+="\r\n自动恢复失败，请手动检查 .bak 文件。"+rollback.Message;}
   MessageBox.Show(message,"SignalLab 更新",MessageBoxButtons.OK,MessageBoxIcon.Warning);
  }
 }
}
