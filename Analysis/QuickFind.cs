using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

partial class MainForm {
 sealed class Shortcut {
  public string Title,Group,Hint,Keys;
  public Action Run;
  public override string ToString(){return Title;}
  public bool Matches(string[] terms){
   string haystack=Title+" "+Group+" "+Hint+" "+Keys;
   return terms.All(term=>haystack.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
  }
 }
 List<Shortcut> Actions(){
  var items=new List<Shortcut>();
  Action<string,string,Action,string,string> add=(group,title,task,key,hint)=>
   items.Add(new Shortcut{Title=title,Group=group,Hint=hint,Keys=key,Run=task});
  add("文件","打开数据",()=>LoadFile(Open(Openable).FirstOrDefault()),"Ctrl + O","读取 CSV TSV TXT 空格分隔 数据或工程");
  add("文件","打开工程",ChooseProject,"","工作区 csvproj");
  add("工作区","启用工程双击打开",EnableDoubleClick,"","Windows 文件关联 csvproj");
  add("文件","打开示例",Demo,"","体验曲线联动与任务分段");
  add("文件","粘贴 Excel 表格",PasteTable,"Ctrl + V","从剪贴板导入已分列的表格，含表头");
  add("文件","指定分隔符和时间列",()=>Import(Open(Files).FirstOrDefault()),"","年月日时分秒 日期 时间戳 样本序号 毫秒 微秒 纳秒 双时间轴 辅助时间 重置 采样周期");
  if(Autosaving&&HasWorkspace)add("工作区","立即保存工作区",SaveNow,"Ctrl + Shift + S","保存数据、计算、布局、游标和分段");
  if(storage!=null)add("工作区",Autosaving?"关闭自动保存与恢复":"开启自动保存与恢复",()=>SetAutoSave(!Autosaving),"","下次启动自动恢复工作区");
  if(previous!=null)add("文件","返回上一份分析",SwitchBack,"Alt + ←",Path.GetFileName(previous.File));
  if(data!=null){
   if(data.Mapping!=null)add("视图","切换横轴时间显示",ToggleClock,"","采集时刻 相对秒 时间格式");
   add("文件","重新设置分隔符和时间轴",Reimport,"","日期时间 年月日时分秒 毫秒 列映射 双时间轴 辅助时间 重置 采样周期");
   add("分析","区间统计与阶段对比",Statistics,"Ctrl + I","均方根 标准差 峰值 缺失 样本 积分 CSV");
   add("文件","换数据并沿用当前分析",ChooseReuse,"Ctrl + Shift + O","复用图表、计算、分段和出图样式");
   add("文件","保存工程",()=>SaveProject(false),"Ctrl + S","打包数据、图表、计算结果、游标和分段 工作区");
   add("文件","工程另存为",()=>SaveProject(true),"F12","复制工作区 换电脑 副本");
   add("文件","保存分析模板",SavePlan,"Ctrl + Alt + S","保存公式、游标、布局和导出设置");
   add("文件","应用分析模板",LoadPlan,"","加载 JSON 模板");
   add("视图",focusMode?"退出专注模式":"专注看图",ToggleFocus,"F11","收起或显示侧栏和播放条");
   add("视图","数据表",ShowTable,"","逐行查看原始数据和计算结果");
   add("视图","自动平铺",()=>ArrangeAll("tile"),"","排列所有可见图表");
   add("视图","自定义行列",ChooseGrid,"","布局 排版 行数 列数 末行或末列铺满");
   add("视图","纵向排列",()=>ArrangeAll("vertical"),"","每行一张图");
   add("视图","自由布局",FreeLayout,"","拖动标题移动视图，靠近边缘自动对齐");
   add("视图","复位坐标轴",ResetZoom,"Home","恢复缩放范围");
   if(ActiveChart!=null&&ActiveChart.Columns.Length>0){
    add("出图","导出当前图表",SaveImage,"Ctrl + E","PNG JPEG TIFF SVG EMF 矢量图 分辨率 DPI 尺寸");
    add("出图","坐标轴与出图样式",()=>EditFigure(Current()),"","单位 字体 字号 图例 网格 颜色 线型 标注");
    add("出图","添加文本",()=>addTextTool.PerformClick(),"","在图上写字或添加注释");
    add("视图","修改曲线与横轴",EditCurrent,"","XY 散点图 图名 信号");
    add("视图","图例复位",()=>cards[Current()].Plot.RestoreLegend(),"","保留图例名称和样式");
    add("视图","复制当前视图",()=>Duplicate(Current()),"","保留样式与信号");
    add("出图","导出全部图表与阶段",All,"","批量导出图片");
    add("出图","展示区截图",Snapshot,"","多图、游标读数和当前缩放");
   }
   if(marked.Count>0){
    add("信号","每列单独出图",Separate,"","将勾选的每个信号各画一张图");
    add("信号","合并为一张图",Draw,"","勾选信号共同出图");
   }
   add("游标","固定当前读数",PinHere,"M","添加游标 xline");
   add("游标","连续标注 X/Y 值",ToggleMarks,"","数据标点 曲线 坐标 采样点 Ctrl 单击");
   add("游标","连续放置游标",TogglePins,"","再次点击或按 Esc 结束");
   if(clock.Pins.Count>0)add("游标","导出游标读数",ExportPins,"","全部信号的读数和差值 CSV");
   if(clock.Pins.Count>=2){
    add("游标","两游标之间的统计",()=>InspectRange(true),"","分析任意两条游标之间的数据");
    add("分段","用两条游标划分",()=>EditStage(null,true,PinRange()),"","标记两个游标之间的任务阶段");
   }
   add("分段","按时间划分",()=>EditStage(null,true),"","手动指定起止时间");
   add("分段","按条件划分",()=>EditStage(null,false),"","按信号条件生成多个阶段");
   if(plan.Steps.Any(r=>r.ActiveStage))add("分段","管理分段",ManageStages,"","修改或删除任务阶段");
   if(stageUndo.Count>0)add("分段","撤销分段",UndoStage,"","只撤销任务分段");
   if(stageRedo.Count>0)add("分段","重做分段",RedoStage,"","恢复撤销的任务分段");
   if(plan.Steps.Any(r=>!r.IsStage))add("计算","撤销上次计算",Undo,"","独立于任务分段");
   if(data.Removed.Count>0)add("信号","恢复已删信号",ChooseRemoved,"","选择恢复一列或多列信号");
   if(removedCharts.Count>0)add("视图","恢复图表",RestoreChart,"Ctrl + Z","撤销删除视图");
   add("出图","导出当前阶段数据",SaveData,"","CSV 信号含计算结果");
   foreach(var panel in plan.Charts)add("切换视图",panel.Title,()=>JumpTo(panel),"",panel.Parked?"恢复已收起的图表":"跳到图表");
   foreach(var op in Processing.Operations())add(op.Group,op.Title,()=>ProcessData(op.Id),"",op.Description);
  }
  add("视图","添加空白视图",AddBlank,"Ctrl + N","可拖入信号");
  add("文件","模板批处理",Batch,"","多个文件使用同一模板批量出图");
  add("帮助","检查更新",()=>CheckUpdates(false),"","GitHub 下载新版");
  add("帮助",AutoCheck?"关闭启动时自动检查更新":"开启启动时自动检查更新",ToggleUpdates,"","GitHub");
  add("帮助","使用说明",()=>System.Diagnostics.Process.Start(Path.Combine(Root,"使用说明.txt")),"","操作和快捷键");
  return items;
 }
 void FindAction(){
  StopPlay();Shortcut picked=null;
  using(var dlg=new FindDialog(Actions())){
   if(dlg.ShowDialog(this)==DialogResult.OK)picked=dlg.Result;
  }
  if(picked!=null)picked.Run();
 }
 sealed class FindDialog:SignalLabForm {
  internal Shortcut Result;
  internal readonly TextBox input=new TextBox{Dock=DockStyle.Top,BorderStyle=BorderStyle.FixedSingle};
  internal readonly ListBox list=new ListBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=39,IntegralHeight=false};
  public FindDialog(List<Shortcut> actions){
   Font=new Font("Microsoft YaHei UI",10);BackColor=Color.White;ForeColor=SignalLabStyle.Ink;StartPosition=FormStartPosition.CenterParent;
   Text="查找功能    ·    Ctrl + K";ClientSize=new Size(690,492);Padding=new Padding(18);FixedSize=true;
   MaximizeBox=MinimizeBox=false;KeyPreview=true;
   var prompt=new Label{Text="输入操作、图表、工具或函数名称",Height=32,Dock=DockStyle.Top,ForeColor=SignalLabStyle.Grey};
   input.Font=new Font(Font.FontFamily,12);
   var status=new Label{Height=36,Dock=DockStyle.Bottom,TextAlign=ContentAlignment.BottomLeft,ForeColor=SignalLabStyle.Grey,AutoEllipsis=true,UseMnemonic=false};
   Controls.Add(list);Controls.Add(new Panel{Height=10,Dock=DockStyle.Top});Controls.Add(input);Controls.Add(prompt);Controls.Add(status);
   list.DrawItem+=(o,e)=>{
    if(e.Index<0||e.Index>=list.Items.Count)return;
    var a=(Shortcut)list.Items[e.Index];var r=e.Bounds;
    e.Graphics.FillRectangle((e.State&DrawItemState.Selected)!=0?Brushes.AliceBlue:Brushes.White,r);
    var flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
    TextRenderer.DrawText(e.Graphics,a.Group,Font,new Rectangle(7,r.Y,135,r.Height),SignalLabStyle.Teal,flags);
    TextRenderer.DrawText(e.Graphics,a.Title,Font,new Rectangle(147,r.Y,r.Width-291,r.Height),SignalLabStyle.Ink,flags);
    TextRenderer.DrawText(e.Graphics,a.Keys,Font,new Rectangle(r.Width-143,r.Y,136,r.Height),SignalLabStyle.Grey,flags|TextFormatFlags.Right);
   };
   list.SelectedIndexChanged+=(o,e)=>{if(list.SelectedItem!=null)status.Text=((Shortcut)list.SelectedItem).Hint+"     ·     Enter 打开";};
   Action filter=()=>{
    string q=input.Text.Trim();var terms=q.Split(new[]{' ','　'},StringSplitOptions.RemoveEmptyEntries);
    var matches=actions.Where(a=>a.Matches(terms)).OrderBy(a=>a.Title.StartsWith(q,StringComparison.OrdinalIgnoreCase)?0:1);
    list.BeginUpdate();list.Items.Clear();list.Items.AddRange(matches.ToArray());list.EndUpdate();
    if(list.Items.Count>0)list.SelectedIndex=0;else status.Text="没有匹配项。可以换一个关键词。";
   };
   input.TextChanged+=(o,e)=>filter();filter();Shown+=(o,e)=>input.Focus();
   Action accept=()=>{Result=list.SelectedItem as Shortcut;if(Result!=null)DialogResult=DialogResult.OK;};
   list.MouseClick+=(o,e)=>{if(e.Button==MouseButtons.Left&&list.IndexFromPoint(e.Location)>=0)accept();};
   KeyDown+=(o,e)=>{
    if(e.KeyCode==Keys.Escape)Close();
    else if(e.KeyCode==Keys.Enter)accept();
    else if((e.KeyCode==Keys.Down||e.KeyCode==Keys.Up)&&list.Items.Count>0)
     list.SelectedIndex=Math.Max(0,Math.Min(list.Items.Count-1,list.SelectedIndex+(e.KeyCode==Keys.Down?1:-1)));
    else return;
    e.SuppressKeyPress=true;
   };
  }
 }
}
