using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class MainForm {
 bool focusMode,batchMarking;
 int signalMode;
 readonly Button[] signalTabs=new Button[3];
 readonly Button clearSelection=SignalLabStyle.Button("清空",()=>{});
 readonly Label noMatches=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=SignalLabStyle.Grey,Visible=false};
 readonly Label footerAction=new Label{Dock=DockStyle.Right,Width=185,Cursor=Cursors.Hand,ForeColor=SignalLabStyle.Blue,TextAlign=ContentAlignment.MiddleRight};
 StartPanel startPanel;
 Control SignalHeader(){
  var head=new Panel{Height=80,Dock=DockStyle.Top};
  var field=new Panel{Dock=DockStyle.Top,Height=34,BackColor=SignalLabStyle.Tint,Padding=new Padding(7,6,4,3)};
  var icon=new PictureBox{Dock=DockStyle.Left,Width=26,SizeMode=PictureBoxSizeMode.Zoom,Image=SignalLabStyle.Glyph("search",SignalLabStyle.Grey)};
  var clear=SignalLabStyle.Button("×",()=>{search.Clear();search.Focus();});
  clear.FlatAppearance.BorderSize=0;clear.Dock=DockStyle.Right;clear.Width=27;clear.BackColor=field.BackColor;
  clear.Visible=false;clear.AccessibleName="清空搜索";
  search.BorderStyle=BorderStyle.None;search.Dock=DockStyle.Fill;search.BackColor=field.BackColor;
  search.AccessibleName="搜索信号";search.TextChanged+=(o,e)=>clear.Visible=search.Text.Length>0;
  var prompt=new Label{Text="搜索",BackColor=field.BackColor,ForeColor=SignalLabStyle.Grey,Width=43,
   Dock=DockStyle.Left,Cursor=Cursors.IBeam,TextAlign=ContentAlignment.MiddleLeft};
  var keys=new Label{Text="Ctrl + F",ForeColor=SignalLabStyle.Grey,Width=62,Font=new Font(Font.FontFamily,9),
   Dock=DockStyle.Right,TextAlign=ContentAlignment.MiddleCenter,Cursor=Cursors.IBeam};
  prompt.Click+=(o,e)=>search.Focus();icon.Click+=(o,e)=>search.Focus();keys.Click+=(o,e)=>search.Focus();
  EventHandler change=(o,e)=>keys.Visible=!search.Focused&&search.TextLength==0;
  search.TextChanged+=change;search.GotFocus+=change;search.LostFocus+=change;
  search.KeyDown+=(o,e)=>{
   if(e.KeyCode==Keys.Escape){search.Clear();columns.Focus();e.SuppressKeyPress=true;}
   if(e.KeyCode==Keys.Down&&columns.Items.Count>0){
    columns.Focus();columns.Items[0].Selected=columns.Items[0].Focused=true;e.SuppressKeyPress=true;
   }
   if(e.KeyCode==Keys.Enter&&columns.Items.Count>0){
    string key=columns.Items[0].Text;
    Guard(()=>{if(e.Shift&&ActiveChart!=null)AddTo(Current(),new[]{key});else AddView(new[]{key},null);});
    e.SuppressKeyPress=true;
   }
  };
  field.Controls.Add(search);field.Controls.Add(prompt);field.Controls.Add(keys);field.Controls.Add(clear);field.Controls.Add(icon);
  var tabs=new Panel{Dock=DockStyle.Bottom,Height=39,Padding=new Padding(0,1,0,5)};
  for(int j=2;j>=0;j--){
   int mode=j;
   var tab=signalTabs[j]=SignalLabStyle.Button(new[]{"全部","已选","计算列"}[j],()=>SetSignalMode(mode));
   tab.Dock=DockStyle.Left;tab.Width=j==1?78:65;tab.FlatAppearance.BorderSize=0;
   tabs.Controls.Add(tab);
  }
  clearSelection.Dock=DockStyle.Right;clearSelection.Width=51;clearSelection.ForeColor=SignalLabStyle.Grey;
  clearSelection.FlatAppearance.BorderSize=0;clearSelection.Click+=(o,e)=>Check(false);
  tabs.Controls.Add(clearSelection);
  head.Controls.Add(field);head.Controls.Add(tabs);StyleTabs();
  return head;
 }
 void StyleTabs(){
  for(int i=0;i<signalTabs.Length;i++){
   signalTabs[i].BackColor=i==signalMode?SignalLabStyle.Wash:Color.White;
   signalTabs[i].ForeColor=i==signalMode?SignalLabStyle.Blue:SignalLabStyle.Grey;
  }
 }
 void SetSignalMode(int mode){signalMode=mode;StyleTabs();Filter();}
 void UpdateToolbar(){
  bool connected=data!=null;
  if(layoutNavigation!=null)layoutNavigation();
  bool plot=ActiveChart!=null&&ActiveChart.Columns.Length>0;
  processTool.Visible=stageMenu.Visible=pinTool.Visible=exportTool.Visible=connected;
  addTextTool.Visible=gridTool.Visible=connected&&plot;
  footerAction.Text=connected?(focusMode?"退出专注模式    F11":"统计与对比    Ctrl + I"):"查找功能    Ctrl + K";
  UpdateSelection();
 }
 void ToggleFocus(){
  if(data==null)return;
  focusMode=!focusMode;
  signalPane.Visible=playerPane.Visible=!focusMode;
  if(focusMode){StopPlay();hideFormula();}
  UpdateToolbar();ShowHints();Arrange();
 }
 void WorkspaceKeys(KeyEventArgs e){
  if(e.KeyData==(Keys.Control|Keys.Shift|Keys.S))Guard(SaveNow);
  else if(e.KeyData==(Keys.Control|Keys.K))Guard(FindAction);
  else if(e.KeyData==(Keys.Alt|Keys.Left)&&previous!=null)Guard(SwitchBack);
  else if(e.KeyData==Keys.F12&&data!=null)Guard(()=>SaveProject(true));
  else if(e.KeyData==(Keys.Control|Keys.Alt|Keys.S)&&data!=null)Guard(SavePlan);
  else if(data==null)return;
  else if(e.KeyData==(Keys.Control|Keys.F)){
   if(focusMode)ToggleFocus();search.Focus();search.SelectAll();
  }
  else if(e.KeyData==(Keys.Control|Keys.Shift|Keys.O))Guard(ChooseReuse);
  else if(e.KeyData==(Keys.Control|Keys.E))Guard(SaveImage);
  else if(e.KeyData==(Keys.Control|Keys.I))Guard(Statistics);
  else if(e.KeyData==Keys.F11||e.KeyData==Keys.Escape&&focusMode&&!clock.Placing&&!clock.Marking&&enlarged==null)ToggleFocus();
  else if(columns.Focused&&e.KeyData==(Keys.Control|Keys.A))Check(true);
  else if(columns.Focused&&e.KeyCode==Keys.Enter&&columns.SelectedItems.Count>0){
   string[] keys=SelectedSignals();
   Guard(()=>{if(e.Shift&&ActiveChart!=null)AddTo(Current(),keys);else AddView(keys,null);});
  }else return;
  e.SuppressKeyPress=true;
 }

 // Alt+Left swaps the two live analyses. Only the active one is checkpointed for startup.
 sealed class WorkspaceState {
  public SavedWorkspace Document;
  public Data Source;
  public string File{get{return Document.Project==null?Document.File:Document.Project.File;}}
 }
 WorkspaceState previous;
 void Remember(){
  if(data==null)return;
  StopPlay();
  var document=CollectWorkspace(null,false);
  document.Index=clock.Index;
  previous=new WorkspaceState{Document=document,Source=data};
 }
 static void RestoreStack<T>(Stack<T> items,T[] history){
  items.Clear();for(int i=history.Length-1;i>=0;i--)items.Push(history[i]);
 }
 void SwitchBack(){
  if(previous==null||!LeaveProject())return;
  var saved=previous;Remember();
  InstallWorkspace(saved.Document,saved.Source,false);
  UpdateTitle(DirtyProject());
  ShowHints();
 }
 void ChooseReuse(){Need();Reuse(Open(Files).FirstOrDefault());}
 void Reuse(string file){
  if(string.IsNullOrEmpty(file))return;
  Need();
  var json=new JavaScriptSerializer();
  var copy=json.Deserialize<Template>(json.Serialize(plan));copy.Cursors=PinSnapshot();
  Data next;
  try{next=LoadingWindow.Run(this,"正在读取并复用分析",file,()=>Plot.Run(file,copy));}
  catch(Exception e){throw new Exception("未切换文件，当前分析已保留。请检查时间列、信号名和分段条件。\r\n"+e.Message,e);}
  int count=copy.Cursors.Count;
  if(!LeaveProject())return;
  Remember();project=null;path=file;data=next;plan=copy;enlarged=null;
  RefreshLists();RestorePins(copy.Cursors);
  status.Text=(data.TimeNote==""?"":data.TimeNote+"   ·   ")+"已沿用当前分析   ·   "+Path.GetFileName(file)+"   ·   恢复游标 "+clock.Pins.Count+" / "+count+
   (count==clock.Pins.Count?"":"（仅匹配相同采样时间）")+"      Alt + ← 返回上一份分析";
 }
}
